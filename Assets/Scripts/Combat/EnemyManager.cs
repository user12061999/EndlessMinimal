using System;
using System.Collections.Generic;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Centralized manager for all active mobs.
    /// Drives single-loop centralized updates, spatial targeting queries, and pool-based mob spawning.
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        private static EnemyManager _instance;
        public static EnemyManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<EnemyManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("[EnemyManager]");
                        _instance = go.AddComponent<EnemyManager>();
                    }
                }
                return _instance;
            }
        }

        [Header("Mob Config")]
        [SerializeField] private GameObject _enemyPrefab;
        [SerializeField] private GameObject[] _enemyPrefabs;
        [SerializeField] private int _maxAliveEnemies = 60;
        [SerializeField] private float _spawnInterval = 0.4f;
        [SerializeField] private float _spawnDistanceMin = 6.0f;
        [SerializeField] private float _spawnDistanceMax = 10.0f;
        [SerializeField] private bool _autoSpawn = true;

        [Header("Target")]
        [SerializeField] private Transform _heroTransform;

        private readonly List<EnemyController> _activeEnemies = new List<EnemyController>(128);
        private readonly List<EnemyController> _laneOrder = new List<EnemyController>(16);
        private static readonly Comparison<EnemyController> CompareLanePosition = (left, right) => left.Position.x.CompareTo(right.Position.x);
        private float _spawnTimer = 0f;

        public IReadOnlyList<EnemyController> ActiveEnemies => _activeEnemies;
        public int AliveEnemyCount => _activeEnemies.Count;
        public HeroController Hero { get; private set; }

        public event Action<EnemyController> OnEnemyKilled;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);
            _maxAliveEnemies = Mathf.Min(12, _maxAliveEnemies);
            _spawnInterval = Mathf.Max(0.85f, _spawnInterval);
        }

        public void SetHeroTransform(Transform hero)
        {
            _heroTransform = hero;
            Hero = hero != null ? hero.GetComponent<HeroController>() : null;
        }

        public void SetEnemyPrefab(GameObject prefab)
        {
            _enemyPrefab = prefab;
            if (prefab != null)
            {
                PoolManager.Instance.Prewarm(prefab, 30);
            }
        }

        public void SetEnemyPrefabs(GameObject[] prefabs)
        {
            _enemyPrefabs = prefabs;
            if (prefabs != null)
            {
                foreach (var p in prefabs)
                {
                    if (p != null) PoolManager.Instance.Prewarm(p, 20);
                }
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            dt = Mathf.Max(0f, dt);
            Vector2 heroPos = _heroTransform != null ? (Vector2)_heroTransform.position : Vector2.zero;

            // Centralized update loop for all 100+ active mobs
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                if (i >= _activeEnemies.Count) continue;
                var enemy = _activeEnemies[i];
                if (enemy == null || !enemy.gameObject.activeInHierarchy)
                {
                    _activeEnemies.RemoveAt(i);
                    continue;
                }

                enemy.CentralizedUpdate(dt, heroPos);
            }
            ResolveLaneSpacing(heroPos.x);

            // Continuous spawning
            bool hasPrefab = _enemyPrefab != null || (_enemyPrefabs != null && _enemyPrefabs.Length > 0);
            bool farming = StageManager.Instance == null || StageManager.Instance.State == StageState.FarmingMobs;
            if (_autoSpawn && hasPrefab && farming && (Hero == null || !Hero.IsDead) && _activeEnemies.Count < _maxAliveEnemies)
            {
                _spawnTimer += dt;
                if (_spawnTimer >= _spawnInterval)
                {
                    _spawnTimer = 0f;
                    SpawnEnemyAhead(heroPos);
                }
            }
        }

        public EnemyController SpawnEnemy(Vector2 position)
        {
            position.y = BattleLane.GroundY;
            int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
            GameObject prefabToSpawn = _enemyPrefab;
            var defaultEnemy = prefabToSpawn != null ? prefabToSpawn.GetComponent<EnemyController>() : null;
            if (defaultEnemy != null && defaultEnemy.UnlockStage > stage) prefabToSpawn = null;
            if (_enemyPrefabs != null && _enemyPrefabs.Length > 0)
            {
                int eligible = 0;
                foreach (var prefab in _enemyPrefabs)
                {
                    if (prefab == null) continue;
                    var enemy = prefab.GetComponent<EnemyController>();
                    if (enemy != null && enemy.UnlockStage > stage) continue;
                    eligible++;
                    if (UnityEngine.Random.Range(0, eligible) == 0) prefabToSpawn = prefab;
                }
            }
            if (prefabToSpawn == null) return null;

            var go = PoolManager.Instance.Spawn(prefabToSpawn, position, Quaternion.identity);
            if (go == null) return null;

            var controller = go.GetComponent<EnemyController>();
            if (controller == null)
            {
                controller = go.AddComponent<EnemyController>();
            }

            RegisterEnemy(controller);
            if (StageManager.Instance != null) StageManager.Instance.ConfigureMob(controller);
            return controller;
        }

        public void RegisterEnemy(EnemyController controller)
        {
            if (controller == null) return;
            controller.OnDeath -= HandleEnemyDeath;
            controller.OnDeath += HandleEnemyDeath;
            if (!_activeEnemies.Contains(controller)) _activeEnemies.Add(controller);
        }

        public void ClearEnemies()
        {
            // Despawn is not a kill: no gold, rage or stage progress is awarded.
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                var enemy = _activeEnemies[i];
                if (enemy == null) continue;
                enemy.OnDeath -= HandleEnemyDeath;
                PoolManager.Instance.Despawn(enemy.gameObject);
            }
            _activeEnemies.Clear();
            _spawnTimer = 0f;
            if (Hero != null) Hero.GetComponent<HeroCombat>().ResetCombo();
        }

        private void SpawnEnemyAhead(Vector2 heroPos)
        {
            float minimum = Mathf.Max(6f, _spawnDistanceMin);
            float spawnX = heroPos.x + UnityEngine.Random.Range(minimum, Mathf.Max(minimum, _spawnDistanceMax));
            foreach (var enemy in _activeEnemies)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
                    spawnX = Mathf.Max(spawnX, enemy.Position.x + BattleLane.EnemySpacing);
            SpawnEnemy(new Vector2(spawnX, BattleLane.GroundY));
        }

        private void ResolveLaneSpacing(float heroX)
        {
            _laneOrder.Clear();
            foreach (var enemy in _activeEnemies)
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy) _laneOrder.Add(enemy);
            _laneOrder.Sort(CompareLanePosition);
            float nextX = heroX + BattleLane.MeleeDistance;
            foreach (var enemy in _laneOrder)
            {
                float x = Mathf.Max(enemy.Position.x, nextX);
                enemy.transform.position = BattleLane.Position(x);
                nextX = x + BattleLane.EnemySpacing;
            }
        }

        private void HandleEnemyDeath(EnemyController enemy)
        {
            enemy.OnDeath -= HandleEnemyDeath;
            OnEnemyKilled?.Invoke(enemy);
        }

        #region Spatial Queries (Zero Alloc)

        /// <summary>
        /// Finds the nearest alive enemy to an origin within maxDistance.
        /// </summary>
        public EnemyController GetNearestEnemy(Vector2 origin, float maxDistance = 15f)
        {
            EnemyController nearest = null;
            float nearestDistSqr = maxDistance * maxDistance;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                var enemy = _activeEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;

                float distSqr = (enemy.Position - origin).sqrMagnitude;
                if (distSqr < nearestDistSqr)
                {
                    nearestDistSqr = distSqr;
                    nearest = enemy;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Collects all alive enemies in a forward sector/fan (Cleave AoE).
        /// </summary>
        public int GetEnemiesInSector(Vector2 origin, Vector2 forwardDir, float radius, float halfAngleDeg, List<EnemyController> results)
        {
            results.Clear();
            float radiusSqr = radius * radius;
            float cosThreshold = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            forwardDir = forwardDir.normalized;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                var enemy = _activeEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;

                Vector2 toEnemy = enemy.Position - origin;
                float distSqr = toEnemy.sqrMagnitude;

                if (distSqr <= radiusSqr)
                {
                    if (distSqr < 0.0001f)
                    {
                        results.Add(enemy);
                    }
                    else
                    {
                        Vector2 dir = toEnemy / Mathf.Sqrt(distSqr);
                        float dot = Vector2.Dot(forwardDir, dir);
                        if (dot >= cosThreshold)
                        {
                            results.Add(enemy);
                        }
                    }
                }
            }

            return results.Count;
        }

        /// <summary>
        /// Collects all alive enemies within a box/rectangle.
        /// </summary>
        public int GetEnemiesInBox(Vector2 center, Vector2 size, float angleDeg, List<EnemyController> results)
        {
            results.Clear();
            Quaternion rotInv = Quaternion.Euler(0, 0, -angleDeg);
            Vector2 halfSize = size * 0.5f;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                var enemy = _activeEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;

                Vector2 localPos = rotInv * (enemy.Position - center);
                if (Mathf.Abs(localPos.x) <= halfSize.x && Mathf.Abs(localPos.y) <= halfSize.y)
                {
                    results.Add(enemy);
                }
            }

            return results.Count;
        }

        #endregion
    }
}
