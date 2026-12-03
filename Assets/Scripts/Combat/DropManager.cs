using System;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Spawns physical coin drops upon mob kills and connects combat events to Camera Shake.
    /// </summary>
    public class DropManager : MonoBehaviour
    {
        private static DropManager _instance;
        public static DropManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<DropManager>();
                return _instance;
            }
        }

        [Header("Drop Prefabs")]
        [SerializeField] private GoldCoinDrop _coinPrefab;
        [SerializeField] private int _coinsPerKill = 3;

        [Header("References")]
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraShake _cameraShake;
        private EnemyManager _subscribedEnemies;
        private HeroController _hero;
        private StageManager _stage;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            if (_camera == null) _camera = Camera.main;
            if (_cameraShake == null) _cameraShake = FindObjectOfType<CameraShake>();
        }

        private void Start()
        {
            _subscribedEnemies = EnemyManager.Instance;
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.OnEnemyKilled += HandleEnemyKilled;
            }

            _hero = FindObjectOfType<HeroController>();
            var hero = _hero;
            if (hero != null)
            {
                hero.OnBerserkStateChanged += HandleBerserkShake;
            }

            _stage = StageManager.Instance;
            var stageMgr = _stage;
            if (stageMgr != null)
            {
                stageMgr.OnBossSpawned += HandleBossSpawnShake;
            }

            if (_coinPrefab != null)
            {
                PoolManager.Instance.Prewarm(_coinPrefab.gameObject, 30);
            }
        }

        private void OnDestroy()
        {
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.OnEnemyKilled -= HandleEnemyKilled;
            }

            var hero = _hero;
            if (hero != null)
            {
                hero.OnBerserkStateChanged -= HandleBerserkShake;
            }

            var stageMgr = _stage;
            if (stageMgr != null)
            {
                stageMgr.OnBossSpawned -= HandleBossSpawnShake;
            }
        }

        public void SetCoinPrefab(GoldCoinDrop prefab)
        {
            _coinPrefab = prefab;
            if (prefab != null)
            {
                PoolManager.Instance.Prewarm(prefab.gameObject, 30);
            }
        }

        private void HandleEnemyKilled(EnemyController enemy)
        {
            if (enemy == null || enemy.IsBoss) return;

            // Target top-left Gold HUD location in World Space
            Vector3 hudWorldPos = _camera != null ? _camera.ViewportToWorldPoint(new Vector3(0.25f, 0.9f, 10f)) : enemy.transform.position;
            hudWorldPos.z = 0f;

            BigDouble totalGold = 5;
            if (StageManager.Instance != null)
            {
                totalGold = 5 * BigDouble.Pow(1.2, StageManager.Instance.CurrentStage - 1);
            }
            totalGold *= enemy.GoldRewardMultiplier;

            // Currency is gameplay state; animation is cosmetic and must not gate or lose rewards.
            StatManager.Instance.AddGold(totalGold);
            if (enemy.DiamondReward > 0) StatManager.Instance.AddDiamonds(enemy.DiamondReward);
            if (_coinPrefab == null || _camera == null || _coinsPerKill <= 0) return;
            BigDouble goldPerCoin = totalGold / _coinsPerKill;

            for (int i = 0; i < _coinsPerKill; i++)
            {
                var coin = PoolManager.Instance.Spawn(_coinPrefab, enemy.Position, Quaternion.identity);
                if (coin != null)
                {
                    coin.Setup(goldPerCoin, enemy.Position, hudWorldPos);
                }
            }
        }

        private void HandleBerserkShake(bool isBerserk)
        {
            if (isBerserk && _cameraShake != null)
            {
                _cameraShake.Shake(0.35f, 0.35f);
            }
        }

        private void HandleBossSpawnShake(int stage, EnemyController boss)
        {
            if (_cameraShake != null)
            {
                _cameraShake.Shake(0.5f, 0.45f);
            }
        }
    }
}
