using System;
using System.IO;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Lightweight runtime telemetry for balancing. Values are intentionally kept in memory
    /// so designers can inspect the current run without changing the save format.
    /// </summary>
    public static class ProgressionMetrics
    {
        public static float LastFarmSeconds { get; private set; }
        public static float LastBossSeconds { get; private set; }
        public static int LastBossStage { get; private set; }
        public static bool LastBossVictory { get; private set; }
        public static string LastBossEndReason { get; private set; } = "none";
        public static int DeathsThisRun { get; private set; }
        public static int BossFailures { get; private set; }
        public static int BossRetreats { get; private set; }
        public static BigDouble GoldEarnedThisRun { get; private set; }
        public static BigDouble GoldPerSecond => _goldSeconds > 0f ? GoldEarnedThisRun / _goldSeconds : BigDouble.Zero;
        public static BigDouble FarmGoldPerSecond => _farmSeconds > 0f ? _farmGold / _farmSeconds : BigDouble.Zero;
        private static float _goldSeconds;
        private static float _farmSeconds;
        private static BigDouble _farmGold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            LastFarmSeconds = LastBossSeconds = _goldSeconds = 0f;
            _farmSeconds = 0f;
            _farmGold = BigDouble.Zero;
            LastBossStage = DeathsThisRun = BossFailures = BossRetreats = 0;
            LastBossVictory = false;
            LastBossEndReason = "none";
            GoldEarnedThisRun = BigDouble.Zero;
            OnChanged = null;
        }

        public static void Tick(float deltaTime) => _goldSeconds += Mathf.Max(0f, deltaTime);
        public static void TickFarm(float deltaTime) => _farmSeconds += Mathf.Max(0f, deltaTime);
        public static void RecordFarmGold(BigDouble gold) => _farmGold += BigDouble.Max(0, gold);

        public static BigDouble SecondsToMeaningfulUpgrade(StatManager stats)
        {
            if (stats == null || GoldPerSecond <= 0) return -1;
            return BigDouble.Max(0, stats.GetMeaningfulAtkUpgradeCost() - stats.Gold) / GoldPerSecond;
        }

        [Serializable]
        private class Sample
        {
            public string utc, kind, reason, goldPerSecond, farmGoldPerSecond, estimatedFarmGoldPerSecond, secondsToTenPercentAtk;
            public int stage, deaths, bossFailures, bossRetreats;
            public float seconds;
            public bool victory;
        }

        private static void Write(string kind, int stage, float seconds, bool victory = false, string reason = "")
        {
            var stats = StatManager.Instance;
            var sample = new Sample
            {
                utc = DateTime.UtcNow.ToString("o"), kind = kind, stage = stage, seconds = seconds,
                victory = victory, reason = reason, deaths = DeathsThisRun, bossFailures = BossFailures, bossRetreats = BossRetreats,
                goldPerSecond = GoldPerSecond.ToString(),
                farmGoldPerSecond = FarmGoldPerSecond.ToString(),
                estimatedFarmGoldPerSecond = ExpeditionEconomy.EstimateFarmGoldPerSecond(stats, stage,
                    BerserkIdle.Skills.SkillManager.Instance, UnityEngine.Object.FindObjectOfType<HeroCombat>()).ToString(),
                secondsToTenPercentAtk = SecondsToMeaningfulUpgrade(stats).ToString()
            };
            string json = JsonUtility.ToJson(sample);
            Debug.Log("[Progression] " + json);
            try { File.AppendAllText(Path.Combine(Application.persistentDataPath, "progression_metrics.jsonl"), json + Environment.NewLine); }
            catch (Exception ex) { Debug.LogWarning("[Progression] " + ex.Message); }
        }

        public static event Action OnChanged;

        public static void RecordFarm(int stage, float seconds)
        {
            LastFarmSeconds = Mathf.Max(0f, seconds);
            Write("farm", stage, LastFarmSeconds);
            OnChanged?.Invoke();
        }

        public static void RecordBoss(int stage, float seconds, bool victory, string reason)
        {
            LastBossStage = stage;
            LastBossSeconds = Mathf.Max(0f, seconds);
            LastBossVictory = victory;
            LastBossEndReason = reason;
            if (reason == "retreat") BossRetreats++;
            else if (!victory) BossFailures++;
            Write("boss", stage, LastBossSeconds, victory, reason);
            OnChanged?.Invoke();
        }

        public static void RecordDeath(int stage)
        {
            DeathsThisRun++;
            Write("death", stage, 0f);
            OnChanged?.Invoke();
        }

        public static void RecordGold(BigDouble amount)
        {
            GoldEarnedThisRun += amount;
            OnChanged?.Invoke();
        }
    }
}
