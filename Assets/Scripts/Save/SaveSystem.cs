using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Save
{
    [Serializable]
    public class OwnedItemSaveEntry
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public class EquipmentEnhancementSaveEntry
    {
        public string itemId;
        public int level;
    }

    [Serializable]
    public class GameSaveData
    {
        public string lastSaveTimeUtc;
        public double goldMantissa;
        public long goldExponent;
        public int diamonds;
        public int atkLevel;
        public int hpLevel;
        public int critRateLevel;
        public int critDmgLevel;
        public int combatStance;
        public int currentStage = 1;
        public int waveKills;
        public bool farmMode;
        public int[] companionLevels;
        public int deployedCompanions;
        public int[] goalProgress;
        public int[] claimedGoalTiers;
        public int adventureClaims;
        public BerserkIdle.Combat.BossRecoveryState bossRecovery;
        // 0 is a legacy save with no preference, 1 is manual, 2 is automatic.
        public int skillAutoCastMode;
        public int manualSkillMask;
        public int trainingAutomationMode;
        public int highestClearedStage;
        public string pendingBossLootId;
        public int pendingBossLootStage;
        public BerserkIdle.Equipment.EquipmentLoadout[] equipmentLoadouts;
        public int[] skillLevels;
        public List<string> equippedItemIds = new List<string>();
        public List<OwnedItemSaveEntry> ownedItems = new List<OwnedItemSaveEntry>();
        public List<EquipmentEnhancementSaveEntry> itemEnhancements = new List<EquipmentEnhancementSaveEntry>();
    }

    /// <summary>
    /// Local JSON Save/Load system with Offline/AFK reward calculation based on DateTime.UtcNow.
    /// Supports Auto-saving on pause and periodic intervals.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        private static SaveSystem _instance;
        public static SaveSystem Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<SaveSystem>();
                    if (_instance == null)
                    {
                        var go = new GameObject("[SaveSystem]");
                        _instance = go.AddComponent<SaveSystem>();
                    }
                }
                return _instance;
            }
        }

        [Header("Config")]
        [SerializeField] private string _saveFileName = "berserk_save.json";
        [SerializeField] private float _autoSaveInterval = 30f;
        [SerializeField] private float _maxAfkHours = 12f;

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, _saveFileName);
        private string BackupFilePath => SaveFilePath + ".bak";
        private string TemporarySaveFilePath => SaveFilePath + ".tmp";
        private float _autoSaveTimer = 0f;
        private bool _preserveBackupOnNextSave;

        public event Action<TimeSpan, BigDouble> OnOfflineRewardGranted; // duration, gold
        public event Action OnSaveCompleted;
        public TimeSpan PendingOfflineDuration { get; private set; }
        public BigDouble PendingOfflineGold { get; private set; }
        public BigDouble OfflineGoldPerSecond => BerserkIdle.Combat.ExpeditionEconomy.EstimateFarmGoldPerSecond(
            StatManager.Instance, BerserkIdle.Combat.StageManager.Instance != null ? BerserkIdle.Combat.StageManager.Instance.CurrentStage : 1,
            BerserkIdle.Skills.SkillManager.Instance, FindObjectOfType<BerserkIdle.Combat.HeroCombat>())
            * BerserkIdle.Combat.ExpeditionEconomy.OfflineEfficiency;

        public void AcknowledgeOfflineReward()
        {
            PendingOfflineDuration = TimeSpan.Zero;
            PendingOfflineGold = BigDouble.Zero;
        }

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);
        }

        private void Start()
        {
            LoadGame();
        }

        private void Update()
        {
            _autoSaveTimer += Time.deltaTime;
            if (_autoSaveTimer >= _autoSaveInterval)
            {
                _autoSaveTimer = 0f;
                SaveGame();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveGame();
            }
        }

        private void OnApplicationQuit()
        {
            SaveGame();
        }

        public void SaveGame()
        {
            var statMgr = StatManager.Instance;
            if (statMgr == null) return;

            var data = new GameSaveData
            {
                lastSaveTimeUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                goldMantissa = statMgr.Gold.Mantissa,
                goldExponent = statMgr.Gold.Exponent,
                diamonds = statMgr.Diamonds,
                atkLevel = statMgr.AtkLevel,
                hpLevel = statMgr.HpLevel,
                critRateLevel = statMgr.CritRateLevel,
                critDmgLevel = statMgr.CritDmgLevel,
                combatStance = (int)statMgr.SelectedStance,
                companionLevels = statMgr.CopyCompanionLevels(),
                deployedCompanions = statMgr.DeployedCompanionMask,
                goalProgress = statMgr.CopyGoalProgress(),
                claimedGoalTiers = statMgr.CopyClaimedGoalTiers(),
                adventureClaims = statMgr.AdventureClaims,
                trainingAutomationMode = (int)statMgr.AutomationMode,
                highestClearedStage = statMgr.HighestClearedStage,
                pendingBossLootId = statMgr.PendingBossLoot != null ? statMgr.PendingBossLoot.itemId : null,
                pendingBossLootStage = statMgr.PendingBossLootStage,
                equipmentLoadouts = statMgr.CopyEquipmentLoadouts(),
                skillLevels = statMgr.CopySkillLevels(),
                bossRecovery = BerserkIdle.Combat.StageManager.Instance != null ? BerserkIdle.Combat.StageManager.Instance.Recovery : default,
                skillAutoCastMode = BerserkIdle.Skills.SkillManager.Instance != null
                    ? (BerserkIdle.Skills.SkillManager.Instance.AutoCast ? 2 : 1) : 0,
                manualSkillMask = BerserkIdle.Skills.SkillManager.Instance != null
                    ? BerserkIdle.Skills.SkillManager.Instance.ManualSkillMask : 0,
                currentStage = BerserkIdle.Combat.StageManager.Instance != null ? BerserkIdle.Combat.StageManager.Instance.CurrentStage : 1,
                waveKills = BerserkIdle.Combat.StageManager.Instance != null ? BerserkIdle.Combat.StageManager.Instance.KillsInCurrentWave : 0,
                farmMode = BerserkIdle.Combat.StageManager.Instance != null && !BerserkIdle.Combat.StageManager.Instance.AutoChallengeBoss
            };

            foreach (var kvp in statMgr.EquippedItems)
            {
                if (kvp.Value != null)
                {
                    data.equippedItemIds.Add(kvp.Value.itemId);
                }
            }

            foreach (var kvp in statMgr.OwnedItems)
            {
                data.ownedItems.Add(new OwnedItemSaveEntry { itemId = kvp.Key, count = kvp.Value });
            }
            foreach (var entry in statMgr.ItemEnhancements)
                data.itemEnhancements.Add(new EquipmentEnhancementSaveEntry { itemId = entry.Key, level = entry.Value });

            string json = JsonUtility.ToJson(data, true);
            string temporary = TemporarySaveFilePath;
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(SaveFilePath))
                File.Replace(temporary, SaveFilePath, _preserveBackupOnNextSave ? null : BackupFilePath);
            else
                File.Move(temporary, SaveFilePath);
            _preserveBackupOnNextSave = false;

            OnSaveCompleted?.Invoke();
        }

        public bool LoadGame()
        {
            bool recovered = false;
            if (!TryReadSaveFile(SaveFilePath, out GameSaveData data))
            {
                if (!TryReadSaveFile(BackupFilePath, out data)) return false;
                recovered = true;
                Debug.LogWarning("[SaveSystem] Restored progress from the backup save.");
            }

            try
            {
                var statMgr = StatManager.Instance;
                if (statMgr == null) return false;
                _preserveBackupOnNextSave = recovered;

                var ownedDict = new Dictionary<string, int>();
                if (data.ownedItems != null)
                {
                    for (int i = 0; i < data.ownedItems.Count; i++)
                    {
                        var entry = data.ownedItems[i];
                        if (entry != null) ownedDict[entry.itemId] = entry.count;
                    }
                }

                BigDouble savedGold = new BigDouble(data.goldMantissa, data.goldExponent);
                var enhancements = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (data.itemEnhancements != null)
                    foreach (var entry in data.itemEnhancements)
                        if (entry != null && !string.IsNullOrWhiteSpace(entry.itemId))
                        {
                            enhancements.TryGetValue(entry.itemId, out int existing);
                            enhancements[entry.itemId] = Math.Max(existing, entry.level);
                        }
                statMgr.LoadFromSave(savedGold, data.diamonds, data.atkLevel, data.hpLevel, data.critRateLevel, ownedDict, data.equippedItemIds,
                    data.critDmgLevel, (CombatStance)data.combatStance, data.companionLevels, data.deployedCompanions,
                    data.goalProgress, data.claimedGoalTiers, data.currentStage, enhancements, data.adventureClaims,
                    (TrainingAutomationMode)data.trainingAutomationMode, data.highestClearedStage,
                    data.pendingBossLootId, data.pendingBossLootStage, data.equipmentLoadouts, data.skillLevels);
                BerserkIdle.Combat.StageManager.Instance?.LoadProgress(data.currentStage, data.waveKills, !data.farmMode, data.bossRecovery);
                if (BerserkIdle.Skills.SkillManager.Instance != null)
                {
                    BerserkIdle.Skills.SkillManager.Instance.LoadSkillAutoCastPreferences(data.manualSkillMask);
                    BerserkIdle.Skills.SkillManager.Instance.SetAutoCast(data.skillAutoCastMode != 1);
                }

                // Calculate Offline / AFK Reward
                CalculateOfflineReward(data.lastSaveTimeUtc, statMgr);
                // Advance the timestamp immediately so repeated loads cannot claim the same interval.
                SaveGame();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Failed to load save file: {ex.Message}");
                return false;
            }
        }

        private static bool TryReadSaveFile(string path, out GameSaveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;
            try
            {
                var candidate = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
                if (candidate == null || candidate.atkLevel < 1 || candidate.hpLevel < 1
                    || candidate.diamonds < 0 || candidate.critRateLevel < 0 || candidate.critDmgLevel < 0
                    || candidate.goldMantissa < 0 || double.IsNaN(candidate.goldMantissa) || double.IsInfinity(candidate.goldMantissa)
                    || !DateTime.TryParse(candidate.lastSaveTimeUtc, CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out _))
                    throw new InvalidDataException("The save is missing valid progress fields.");
                if (candidate.ownedItems != null)
                {
                    foreach (var entry in candidate.ownedItems)
                        if (entry != null && (string.IsNullOrWhiteSpace(entry.itemId) || entry.count <= 0))
                            throw new InvalidDataException("The save contains an invalid equipment entry.");
                }
                data = candidate;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Cannot read {Path.GetFileName(path)}: {ex.Message}");
                return false;
            }
        }

        private void CalculateOfflineReward(string lastSaveTimeStr, StatManager statMgr)
        {
            if (string.IsNullOrEmpty(lastSaveTimeStr)) return;

            if (DateTime.TryParse(lastSaveTimeStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime lastSaveUtc))
            {
                TimeSpan offlineDuration = DateTime.UtcNow - lastSaveUtc;
                if (offlineDuration.TotalSeconds < 10) return; // Ignore very brief pauses

                // Cap offline time to max AFK duration (e.g. 12 hours)
                double maxSeconds = float.IsNaN(_maxAfkHours) || float.IsInfinity(_maxAfkHours)
                    ? 12 * 3600 : Math.Min(12, Math.Max(0, _maxAfkHours)) * 3600.0;
                double eligibleSeconds = Math.Min(offlineDuration.TotalSeconds, maxSeconds);
                if (eligibleSeconds <= 0) return;

                BigDouble offlineReward = OfflineGoldPerSecond * eligibleSeconds;

                statMgr.AddGold(offlineReward, false);
                PendingOfflineDuration = TimeSpan.FromSeconds(eligibleSeconds);
                PendingOfflineGold = offlineReward;
                OnOfflineRewardGranted?.Invoke(PendingOfflineDuration, offlineReward);
            }
        }

        public void DeleteSave()
        {
            foreach (string path in new[] { SaveFilePath, BackupFilePath, TemporarySaveFilePath })
            {
                if (File.Exists(path)) File.Delete(path);
            }
            _preserveBackupOnNextSave = false;
        }
    }
}
