using System;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;
using BerserkIdle.UI;

namespace BerserkIdle.Combat
{
    public enum StageState
    {
        FarmingMobs,
        BossFight,
        StageVictory,
        StageDefeat
    }

    /// <summary>
    /// Manages stage progression, mob kill counts, boss summoning, and the 30-second boss timer.
    /// </summary>
    public class StageManager : MonoBehaviour
    {
        private static StageManager _instance;
        public static StageManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<StageManager>();
                return _instance;
            }
        }

        [Header("Progression")]
        [SerializeField] private int _currentStage = 1;
        [SerializeField] private int _killsInCurrentWave = 0;
        [SerializeField] private int _killsRequiredForBoss = 15;
        [SerializeField] private float _bossTimeLimit = 30.0f;
        [SerializeField] private bool _autoChallengeBoss = true;

        [Header("Boss Config")]
        [SerializeField] private GameObject _bossPrefab;

        [Header("Base Scaling")]
        [SerializeField] private BigDouble _baseMobHp = 60;
        [SerializeField] private BigDouble _baseMobAtk = 8;
        [SerializeField] private BigDouble _baseBossHp = 800;
        [SerializeField] private BigDouble _baseBossAtk = 25;

        private StageState _state = StageState.FarmingMobs;
        private float _bossTimer = 0f;
        private EnemyController _currentBoss;
        private float _farmElapsed;
        private float _bossElapsed;
        private int _encounterStage;
        private EnemyManager _subscribedEnemies;
        private int _mobSpawnCount;

        public int CurrentStage => _currentStage;
        public int KillsInCurrentWave => _killsInCurrentWave;
        public int KillsRequiredForBoss => _killsRequiredForBoss;
        public StageState State => _state;
        public float BossTimeRemaining => Mathf.Max(0f, _bossTimer);
        public EnemyController CurrentBoss => _currentBoss;
        public bool AutoChallengeBoss => _autoChallengeBoss;
        public bool IsBossReady => _state == StageState.FarmingMobs && _killsInCurrentWave >= _killsRequiredForBoss;
        public string LastDefeatReason { get; private set; }
        public BigDouble LastVictoryGold { get; private set; }
        public int LastVictoryDiamonds { get; private set; }
        public BossRecoveryState Recovery { get; private set; }
        public BerserkIdle.Equipment.EquipmentDataSO LastVictoryLoot { get; private set; }

        public event Action<int, int> OnMobKillProgress;            // currentKills, targetKills
        public event Action<int, EnemyController> OnBossSpawned;     // stage, boss
        public event Action<int, bool> OnBossFightEnded;             // stage, isVictory
        public event Action<int> OnStageChanged;                    // newStage
        public event Action<bool> OnAutoChallengeChanged;
        public event Action<EnemyController> OnEliteSpawned;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            EnsureSubscribed();
        }

        private void Start()
        {
            EnsureSubscribed();
            if (_bossPrefab != null)
            {
                PoolManager.Instance.Prewarm(_bossPrefab, 2);
            }
            UpdateStageHUD();
            OnMobKillProgress?.Invoke(_killsInCurrentWave, _killsRequiredForBoss);
            if (Debug.isDebugBuild && GetComponent<ProgressionDebugHUD>() == null)
                gameObject.AddComponent<ProgressionDebugHUD>();
        }

        public void ConfigureMob(EnemyController enemy)
        {
            if (enemy == null) return;
            enemy.SetBoss(false);
            _mobSpawnCount++;
            EliteAffix affix = _currentStage >= 3 && _mobSpawnCount % 7 == 0
                ? (EliteAffix)(1 + ((_mobSpawnCount / 7 - 1) % 3)) : EliteAffix.None;
            enemy.SetEliteAffix(affix);
            enemy.SetRegionalVariant(ExpeditionRegions.GetEnemyVariant(_currentStage, enemy.Species == EnemySpecies.Skeleton));
            enemy.InitializeStats(_baseMobHp * BigDouble.Pow(1.18, _currentStage - 1) * enemy.MobHealthMultiplier
                    * enemy.RegionalHealthMultiplier * (enemy.IsElite ? 2.2f : 1f),
                _baseMobAtk * BigDouble.Pow(1.12, _currentStage - 1) * enemy.MobAttackMultiplier
                    * enemy.RegionalAttackMultiplier * (enemy.IsElite ? 1.2f : 1f),
                1.2f * enemy.MobSpeedMultiplier * enemy.RegionalSpeedMultiplier);
            if (enemy.IsElite) OnEliteSpawned?.Invoke(enemy);
        }

        public void LoadProgress(int stage, int kills, bool autoChallengeBoss = true, BossRecoveryState recovery = default)
        {
            _currentStage = Mathf.Max(1, stage);
            _mobSpawnCount = 0;
            _killsRequiredForBoss = Mathf.Max(1, _killsRequiredForBoss);
            _killsInCurrentWave = Mathf.Clamp(kills, 0, _killsRequiredForBoss);
            _currentBoss = null;
            _state = StageState.FarmingMobs;
            _autoChallengeBoss = autoChallengeBoss;
            _bossTimer = 0f;
            Recovery = autoChallengeBoss ? default : BossRecoveryState.Create(recovery.reason, recovery.attack, recovery.health);
            LastVictoryLoot = null;
            LastDefeatReason = Recovery.IsActive ? Recovery.reason : null;
            _farmElapsed = _bossElapsed = 0f;
            EnemyManager.Instance.ClearEnemies();
            UpdateStageHUD();
            OnStageChanged?.Invoke(_currentStage);
            OnMobKillProgress?.Invoke(_killsInCurrentWave, _killsRequiredForBoss);
            OnAutoChallengeChanged?.Invoke(_autoChallengeBoss);
        }

        public void SetAutoChallengeBoss(bool enabled)
        {
            if (_autoChallengeBoss == enabled) return;
            _autoChallengeBoss = enabled;
            if (enabled) Recovery = default;
            OnAutoChallengeChanged?.Invoke(enabled);
        }

        public bool TryChallengeBoss()
        {
            if (!IsBossReady || (EnemyManager.Instance.Hero != null && EnemyManager.Instance.Hero.IsDead)) return false;
            StartBossFight();
            return _state == StageState.BossFight;
        }

        public bool TryRetreatFromBoss()
        {
            if (_state != StageState.BossFight) return false;
            EndDefeat("retreat");
            return true;
        }

        public void EnsureSubscribed()
        {
            var enemies = EnemyManager.Instance;
            if (_subscribedEnemies != null && _subscribedEnemies != enemies)
                _subscribedEnemies.OnEnemyKilled -= HandleEnemyKilled;
            _subscribedEnemies = enemies;
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.OnEnemyKilled -= HandleEnemyKilled;
                _subscribedEnemies.OnEnemyKilled += HandleEnemyKilled;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.OnEnemyKilled -= HandleEnemyKilled;
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            var hero = EnemyManager.Instance.Hero;
            ProgressionMetrics.Tick(dt);
            if (_state == StageState.FarmingMobs) ProgressionMetrics.TickFarm(dt);
            if (hero != null && hero.IsDead) return;
            if (_state == StageState.FarmingMobs)
            {
                _farmElapsed += dt;
                if (_autoChallengeBoss && IsBossReady) StartBossFight();
            }
            if (_state == StageState.BossFight)
            {
                _bossElapsed += dt;
                _bossTimer -= dt;
                if (_bossTimer <= 0f)
                {
                    OnBossTimeOver();
                }
            }
        }

        private void HandleEnemyKilled(EnemyController enemy)
        {
            if (enemy != null) StatManager.Instance.RecordEnemyDefeat(enemy.IsBoss, enemy.IsElite);
            if (_state == StageState.BossFight)
            {
                if (enemy == _currentBoss)
                {
                    OnBossDefeated();
                }
                return;
            }

            if (_state == StageState.FarmingMobs && _killsInCurrentWave < _killsRequiredForBoss)
            {
                _killsInCurrentWave++;
                OnMobKillProgress?.Invoke(_killsInCurrentWave, _killsRequiredForBoss);

                // Transition in Update, after damage/death callbacks finish using their target buffers.
            }
        }

        public void StartBossFight()
        {
            if (_state != StageState.FarmingMobs) return;
            if (EnemyManager.Instance.Hero != null && EnemyManager.Instance.Hero.IsDead) return;
            ProgressionMetrics.RecordFarm(_currentStage, _farmElapsed);
            _farmElapsed = 0f;
            _bossElapsed = 0f;
            _encounterStage = _currentStage;
            LastDefeatReason = null;
            Recovery = default;
            LastVictoryLoot = null;
            _state = StageState.BossFight;
            _bossTimer = _bossTimeLimit;
            EnemyManager.Instance.ClearEnemies();

            // Boss HP grows faster than mobs; training and equipped build effects bridge the gap.
            BigDouble bossHp = _baseBossHp * BigDouble.Pow(1.22, _currentStage - 1);
            BigDouble bossAtk = _baseBossAtk * BigDouble.Pow(1.15, _currentStage - 1);

            Vector2 spawnPos = new Vector2(4.2f, BattleLane.GroundY);
            if (HeroController.FindObjectOfType<HeroController>() != null)
            {
                spawnPos = new Vector2(HeroController.FindObjectOfType<HeroController>().transform.position.x + 4.2f, BattleLane.GroundY);
            }

            if (_bossPrefab != null)
            {
                var go = PoolManager.Instance.Spawn(_bossPrefab, spawnPos, Quaternion.identity);
                _currentBoss = go != null ? go.GetComponent<EnemyController>() : null;
            }
            else
            {
                _currentBoss = EnemyManager.Instance.SpawnEnemy(spawnPos);
            }

            if (_currentBoss != null)
            {
                EnemyManager.Instance.RegisterEnemy(_currentBoss);
                _currentBoss.SetBoss(true);
                _currentBoss.InitializeStats(bossHp, bossAtk, 0.9f);
                _currentBoss.ConfigureBossAbility(_currentStage);
            }
            else
            {
                Debug.LogError("[StageManager] Boss could not be spawned. Check enemy prefabs.");
                EndDefeat("spawn_failed");
                return;
            }

            OnBossSpawned?.Invoke(_currentStage, _currentBoss);
        }

        private void OnBossDefeated()
        {
            if (_state != StageState.BossFight) return;
            ProgressionMetrics.RecordBoss(_encounterStage, _bossElapsed, true, "victory");
            _state = StageState.StageVictory;
            _currentBoss = null;

            // Grant Stage Victory Rewards
            BigDouble rewardGold = ExpeditionEconomy.BossGold(_encounterStage);
            int rewardDiamonds = (int)Math.Min(int.MaxValue, 20L + (long)_encounterStage * 5);
            LastVictoryGold = rewardGold;
            LastVictoryDiamonds = rewardDiamonds;
            _bossTimer = 0f;

            if (StatManager.Instance != null)
            {
                StatManager.Instance.AddGold(rewardGold);
                StatManager.Instance.AddDiamonds(rewardDiamonds);
                LastVictoryLoot = StatManager.Instance.AwardBossMilestoneLoot(_encounterStage);
            }

            OnBossFightEnded?.Invoke(_encounterStage, true);
            if (Application.isPlaying) AudioManager.Play(AudioCue.Victory);
            if (Application.isPlaying && EnemyManager.Instance.Hero != null)
                CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Victory, (Vector2)EnemyManager.Instance.Hero.transform.position + Vector2.up * 1f);

            // Advance Stage
            if (_currentStage < int.MaxValue) _currentStage++;
            _mobSpawnCount = 0;
            _killsInCurrentWave = 0;
            _state = StageState.FarmingMobs;

            UpdateStageHUD();
            OnStageChanged?.Invoke(_currentStage);
            OnMobKillProgress?.Invoke(_killsInCurrentWave, _killsRequiredForBoss);
            var hero = EnemyManager.Instance.Hero;
            if (hero != null) hero.Heal(hero.MaxHp * 0.25);
            BerserkIdle.Save.SaveSystem.Instance.SaveGame();
        }

        private void OnBossTimeOver()
        {
            EndDefeat("timeout");
        }

        public void HandleHeroDeath()
        {
            ProgressionMetrics.RecordDeath(_currentStage);
            if (_state == StageState.BossFight) EndDefeat("hero_death");
            else
            {
                EnemyManager.Instance.ClearEnemies();
                _killsInCurrentWave = 0;
                _farmElapsed = 0f;
                OnMobKillProgress?.Invoke(0, _killsRequiredForBoss);
            }
        }

        private void EndDefeat(string reason)
        {
            if (_state != StageState.BossFight) return;
            LastDefeatReason = reason;
            var stats = StatManager.Instance;
            Recovery = BossRecoveryState.Create(reason, stats.TotalAtk, stats.TotalHp);
            _bossTimer = 0f;
            // A failed encounter returns to farming until the player chooses to retry.
            SetAutoChallengeBoss(false);
            ProgressionMetrics.RecordBoss(_currentStage, _bossElapsed, false, reason);
            _state = StageState.StageDefeat;
            EnemyManager.Instance.ClearEnemies();
            _currentBoss = null;

            OnBossFightEnded?.Invoke(_currentStage, false);

            // Reset wave and revert to farming
            _killsInCurrentWave = 0;
            _farmElapsed = 0f;
            _state = StageState.FarmingMobs;

            OnMobKillProgress?.Invoke(_killsInCurrentWave, _killsRequiredForBoss);
            BerserkIdle.Save.SaveSystem.Instance.SaveGame();
        }

        private void UpdateStageHUD()
        {
            var topHeader = FindObjectOfType<TopHeaderUI>();
            if (topHeader != null)
            {
                topHeader.SetStageText(ExpeditionRegions.StageTitle(_currentStage));
            }
        }
    }
}
