using System;
using System.Collections.Generic;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Combat;
using BerserkIdle.Skills;

namespace BerserkIdle.Stats
{
    public enum TrainingStat
    {
        Attack,
        Health,
        CritRate
    }

    public readonly struct UpgradeQuote
    {
        public readonly int Count;
        public readonly BigDouble Cost;

        public UpgradeQuote(int count, BigDouble cost)
        {
            Count = count;
            Cost = cost;
        }
    }

    /// <summary>
    /// Centralized stat calculator and progression manager.
    /// Combines Base Stats, Gold Upgrades, Equipped Item Bonuses, and Cumulative Owned Bonuses.
    /// Pushes calculated stats to HeroCombat in real-time.
    /// </summary>
    public class StatManager : MonoBehaviour
    {
        private static StatManager _instance;
        public static StatManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<StatManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("[StatManager]");
                        _instance = go.AddComponent<StatManager>();
                    }
                }
                return _instance;
            }
        }

        [Header("Currencies")]
        [SerializeField] private BigDouble _gold = 1000;
        [SerializeField] private int _diamonds = 300;

        [Header("Upgrade Levels")]
        [SerializeField] private int _atkLevel = 1;
        [SerializeField] private int _hpLevel = 1;
        [SerializeField] private int _critRateLevel = 0;
        [SerializeField] private int _critDmgLevel = 0;

        [Header("Combat Stance")]
        [SerializeField] private CombatStance _combatStance;
        private float _stanceSwitchTimer;

        [Header("Base Stats")]
        [SerializeField] private BigDouble _baseAtk = 25;
        [SerializeField] private BigDouble _baseHp = 200;
        [SerializeField] private float _baseCritRate = 0.15f;
        [SerializeField] private float _baseCritDmg = 1.5f;

        [Header("References")]
        [SerializeField] private EquipmentDatabaseSO _database;
        [SerializeField] private HeroEquipmentView _equipmentView;
        [SerializeField] private HeroCombat _heroCombat;

        // Inventory state: ItemId -> Owned Level/Count
        private readonly Dictionary<string, int> _ownedItems = new Dictionary<string, int>();

        // Equipped slots: Slot -> EquipmentDataSO
        private readonly Dictionary<EquipmentSlot, EquipmentDataSO> _equippedItems = new Dictionary<EquipmentSlot, EquipmentDataSO>();
        private readonly Dictionary<string, int> _itemEnhancements = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private double _ownedAtkMultiplier = 1.0;
        private double _ownedHpMultiplier = 1.0;
        private bool _loadedFromSave;
        private readonly int[] _companionLevels = new int[Companions.Count];
        private int _deployedCompanions;
        private readonly int[] _goalProgress = new int[ExpeditionGoals.Count];
        private readonly int[] _claimedGoalTiers = new int[ExpeditionGoals.Count];
        private int _adventureClaims;
        private TrainingAutomationMode _automationMode;
        private float _automationTimer;
        private int _highestClearedStage;
        private string _pendingBossLootId;
        private int _pendingBossLootStage;
        private readonly EquipmentLoadout[] _equipmentLoadouts = new EquipmentLoadout[EquipmentLoadouts.Count];
        private readonly int[] _skillLevels = { 1, 1, 1, 1, 1, 1 };

        public BigDouble Gold => _gold;
        public int Diamonds => _diamonds;
        public int AtkLevel => _atkLevel;
        public int HpLevel => _hpLevel;
        public int CritRateLevel => _critRateLevel;
        public int CritDmgLevel => _critDmgLevel;
        public CombatStance SelectedStance => _combatStance;
        public float StanceSwitchRemaining => _stanceSwitchTimer;

        // Computed Stats
        public BigDouble TotalAtk { get; private set; }
        public BigDouble TotalHp { get; private set; }
        public float TotalCritRate { get; private set; }
        public float TotalCritMultiplier { get; private set; }
        public float RageGainMultiplier { get; private set; } = 1f;
        public float AoeRadiusMultiplier { get; private set; } = 1f;
        public float BossDamageMultiplier { get; private set; } = 1f;
        public float DamageReduction { get; private set; }
        public float LifeSteal { get; private set; }

        public IReadOnlyDictionary<string, int> OwnedItems => _ownedItems;
        public IReadOnlyDictionary<EquipmentSlot, EquipmentDataSO> EquippedItems => _equippedItems;
        public EquipmentDatabaseSO Database => _database;
        public IReadOnlyDictionary<string, int> ItemEnhancements => _itemEnhancements;

        public event Action OnStatsRecalculated;
        public event Action OnCurrenciesChanged;
        public event Action OnPartyChanged;
        public event Action OnGoalsChanged;
        public event Action OnAdventureChanged;
        public event Action OnLoadoutsChanged;
        public event Action OnSkillTrainingChanged;
        public int AdventureClaims => _adventureClaims;
        public TrainingAutomationMode AutomationMode => _automationMode;
        public int HighestClearedStage => _highestClearedStage;
        public EquipmentDataSO PendingBossLoot => GetOwnedEquipment(_pendingBossLootId);
        public int PendingBossLootStage => _pendingBossLootStage;

        public EquipmentDataSO AwardBossMilestoneLoot(int stage)
        {
            if (stage <= _highestClearedStage) return null;
            _highestClearedStage = stage;
            if (!BossMilestoneLoot.IsMilestone(stage) || _database == null) return null;
            var candidates = _database.GetItemsByRarity(BossMilestoneLoot.Quality(stage));
            if (candidates.Count == 0) return null;
            var item = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            _pendingBossLootId = item.itemId;
            _pendingBossLootStage = stage;
            AddOwnedItem(item.itemId);
            return item;
        }

        public void AcknowledgeBossLoot()
        {
            _pendingBossLootId = null;
            _pendingBossLootStage = 0;
        }
        public bool CanClaimAdventure => AdventurePath.IsValid(_adventureClaims)
            && AdventurePath.Progress(this, _adventureClaims) >= AdventurePath.Target(_adventureClaims);

        public bool TryClaimAdventure()
        {
            if (!CanClaimAdventure) return false;
            GoalReward reward = AdventurePath.Reward(_adventureClaims);
            // Consume the step before events so repeated or reentrant clicks cannot pay twice.
            _adventureClaims++;
            _gold += reward.Gold;
            _diamonds = (int)Math.Min(int.MaxValue, (long)_diamonds + reward.Diamonds);
            OnCurrenciesChanged?.Invoke();
            OnAdventureChanged?.Invoke();
            return true;
        }

        public int GetGoalProgress(ExpeditionGoal goal) => ExpeditionGoals.IsValid(goal) ? _goalProgress[(int)goal] : 0;
        public int GetClaimedGoalTiers(ExpeditionGoal goal) => ExpeditionGoals.IsValid(goal) ? _claimedGoalTiers[(int)goal] : 0;
        public int[] CopyGoalProgress() => (int[])_goalProgress.Clone();
        public int[] CopyClaimedGoalTiers() => (int[])_claimedGoalTiers.Clone();

        public bool CanClaimGoal(ExpeditionGoal goal)
        {
            if (!ExpeditionGoals.IsValid(goal)) return false;
            int tier = GetClaimedGoalTiers(goal);
            return tier < ExpeditionGoals.TierCount && GetGoalProgress(goal) >= ExpeditionGoals.Target(goal, tier);
        }

        public int ClaimableGoalCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ExpeditionGoals.Count; i++) if (CanClaimGoal((ExpeditionGoal)i)) count++;
                return count;
            }
        }

        public bool TryClaimGoal(ExpeditionGoal goal)
        {
            if (!CanClaimGoal(goal)) return false;
            GoalReward reward = ExpeditionGoals.Reward(goal, GetClaimedGoalTiers(goal));
            // Advance the tier before notifying UI listeners so a reward cannot be claimed twice.
            _claimedGoalTiers[(int)goal]++;
            _gold += reward.Gold;
            _diamonds = (int)Math.Min(int.MaxValue, (long)_diamonds + reward.Diamonds);
            OnCurrenciesChanged?.Invoke();
            OnGoalsChanged?.Invoke();
            return true;
        }

        public void RecordEnemyDefeat(bool boss, bool elite)
        {
            AdvanceGoal(ExpeditionGoal.Enemies, 1);
            if (boss) AdvanceGoal(ExpeditionGoal.Bosses, 1);
            else if (elite) AdvanceGoal(ExpeditionGoal.Elites, 1);
            OnGoalsChanged?.Invoke();
        }

        private void AdvanceGoal(ExpeditionGoal goal, int count) =>
            _goalProgress[(int)goal] = (int)Math.Min(int.MaxValue, (long)_goalProgress[(int)goal] + Math.Max(0, count));

        public int GetCompanionLevel(CompanionRole role) => Companions.IsValid(role) ? _companionLevels[(int)role] : 0;
        public bool IsCompanionDeployed(CompanionRole role) => Companions.IsValid(role) && (_deployedCompanions & (1 << (int)role)) != 0;
        public int DeployedCompanionMask => _deployedCompanions;
        public PartySynergy ActivePartySynergy => PartySynergies.ForFormation(_deployedCompanions);
        public int DeployedCompanionCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Companions.Count; i++) if (IsCompanionDeployed((CompanionRole)i)) count++;
                return count;
            }
        }

        public UpgradeQuote GetCompanionTrainingQuote(CompanionRole role, int requestedCount = 1)
        {
            if (!Companions.IsValid(role) || requestedCount <= 0) return default;
            int level = GetCompanionLevel(role);
            if (level >= Companions.MaxLevel) return default;
            int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
            if (level == 0 && stage < Companions.UnlockStage(role)) return default;

            // Recruitment is a single purchase; batches apply to companions already in the roster.
            int limit = level == 0 ? 1 : Math.Min(requestedCount, Companions.MaxLevel - level);
            int count = 0;
            BigDouble total = BigDouble.Zero;
            while (count < limit)
            {
                BigDouble next = total + Companions.Cost(role, level + count);
                if (next > _gold) break;
                total = next;
                count++;
            }
            return new UpgradeQuote(count, total);
        }

        public bool CanTrainCompanion(CompanionRole role) => GetCompanionTrainingQuote(role).Count > 0;

        public int PurchaseCompanionTraining(CompanionRole role, int requestedCount = 1)
        {
            UpgradeQuote quote = GetCompanionTrainingQuote(role, requestedCount);
            if (quote.Count == 0) return 0;
            PartySynergy previousSynergy = ActivePartySynergy;
            bool recruited = GetCompanionLevel(role) == 0;
            _gold = BigDouble.Max(0, _gold - quote.Cost);
            _companionLevels[(int)role] += quote.Count;
            if (recruited && DeployedCompanionCount < Companions.Capacity)
                _deployedCompanions |= 1 << (int)role;
            if (ActivePartySynergy != previousSynergy) RecalculateStats();
            OnCurrenciesChanged?.Invoke();
            OnPartyChanged?.Invoke();
            return quote.Count;
        }

        public bool TryTrainCompanion(CompanionRole role) => PurchaseCompanionTraining(role) > 0;

        public bool SetCompanionDeployed(CompanionRole role, bool deployed)
        {
            if (!Companions.IsValid(role) || GetCompanionLevel(role) == 0 || IsCompanionDeployed(role) == deployed
                || (deployed && DeployedCompanionCount >= Companions.Capacity)) return false;
            PartySynergy previousSynergy = ActivePartySynergy;
            if (deployed) _deployedCompanions |= 1 << (int)role;
            else _deployedCompanions &= ~(1 << (int)role);
            if (ActivePartySynergy != previousSynergy) RecalculateStats();
            OnPartyChanged?.Invoke();
            return true;
        }

        public int[] CopyCompanionLevels() => (int[])_companionLevels.Clone();

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            if (_heroCombat == null) _heroCombat = FindObjectOfType<HeroCombat>();
            if (_equipmentView == null) _equipmentView = FindObjectOfType<HeroEquipmentView>();
        }

        private void Start()
        {
            if (!_loadedFromSave && _equippedItems.Count == 0 && _database != null && _database.items != null)
            {
                // Equip default starter gear if empty
                var defaultWp = _database.items.Find(e => e != null && e.slot == EquipmentSlot.Weapon);
                var defaultHelm = _database.items.Find(e => e != null && e.slot == EquipmentSlot.Headgear);
                var defaultArmor = _database.items.Find(e => e != null && e.slot == EquipmentSlot.Outfit);

                if (defaultWp != null) EquipItem(defaultWp);
                if (defaultHelm != null) EquipItem(defaultHelm);
                if (defaultArmor != null) EquipItem(defaultArmor);
            }

            RecalculateStats();
        }

        private void Update()
        {
            TickStanceCooldown(Time.deltaTime);
            TickTrainingAutomation(Time.deltaTime);
        }

        public bool SetTrainingAutomation(TrainingAutomationMode mode)
        {
            if (!TrainingAutomation.IsValid(mode) || mode == _automationMode) return false;
            var stage = StageManager.Instance;
            if (mode != TrainingAutomationMode.Off && (stage == null || stage.CurrentStage < TrainingAutomation.UnlockStage)) return false;
            _automationMode = mode;
            _automationTimer = 0f;
            return true;
        }

        public bool TickTrainingAutomation(float deltaTime)
        {
            if (_automationMode == TrainingAutomationMode.Off)
            {
                _automationTimer = 0f;
                return false;
            }
            var stage = StageManager.Instance;
            var hero = _heroCombat != null ? _heroCombat.GetComponent<HeroController>() : null;
            if (stage == null || stage.CurrentStage < TrainingAutomation.UnlockStage
                || stage.State != StageState.FarmingMobs || hero == null || hero.IsDead)
            {
                _automationTimer = 0f;
                return false;
            }
            _automationTimer += Mathf.Max(0f, deltaTime);
            if (_automationTimer < TrainingAutomation.Interval) return false;
            // One purchase at most per tick: paused time and long frames never create a spending burst.
            _automationTimer = 0f;
            TrainingStat stat = _automationMode == TrainingAutomationMode.Health ? TrainingStat.Health
                : _automationMode == TrainingAutomationMode.Attack || _atkLevel <= _hpLevel ? TrainingStat.Attack : TrainingStat.Health;
            BigDouble cost = GetUpgradeCost(stat);
            // Compare the remainder: adding 100 to a huge idle-game price can round the reserve away.
            if (_gold - cost < TrainingAutomation.GoldReserve || PurchaseUpgrades(stat, 1) == 0) return false;
            BerserkIdle.Save.SaveSystem.Instance.SaveGame();
            return true;
        }

        public void TickStanceCooldown(float deltaTime)
        {
            _stanceSwitchTimer = Mathf.Max(0f, _stanceSwitchTimer - Mathf.Max(0f, deltaTime));
        }

        public bool TrySetCombatStance(CombatStance stance)
        {
            if (stance < CombatStance.Balanced || stance > CombatStance.Fury
                || stance == _combatStance || _stanceSwitchTimer > 0f) return false;
            _combatStance = stance;
            _stanceSwitchTimer = CombatStances.SwitchCooldown;
            RecalculateStats();
            return true;
        }

        #region Currency & Upgrades

        public void AddGold(BigDouble amount, bool trackEarnings = true)
        {
            if (amount <= BigDouble.Zero) return;
            _gold += amount;
            if (trackEarnings) ProgressionMetrics.RecordGold(amount);
            OnCurrenciesChanged?.Invoke();
        }

        public void AddDiamonds(int amount)
        {
            _diamonds = (int)Math.Max(0L, Math.Min(int.MaxValue, (long)_diamonds + amount));
            OnCurrenciesChanged?.Invoke();
        }

        public const double TrainingCostGrowth = 1.08;
        public BigDouble GetAtkUpgradeCost() => 10 * BigDouble.Pow(TrainingCostGrowth, _atkLevel - 1);
        public BigDouble GetHpUpgradeCost() => 10 * BigDouble.Pow(TrainingCostGrowth, _hpLevel - 1);
        public BigDouble GetMeaningfulAtkUpgradeCost()
        {
            BigDouble cost = 0;
            BigDouble target = TotalAtk * 1.1;
            int level = _atkLevel;
            while (CalculateAtkAtLevel(level) < target && level - _atkLevel < 1000)
            {
                cost += 10 * BigDouble.Pow(TrainingCostGrowth, level - 1);
                level++;
            }
            return cost;
        }

        private BigDouble CalculateAtkAtLevel(int level)
        {
            BigDouble equipped = 0;
            foreach (var item in _equippedItems.Values)
                if (item != null) equipped += GetEquippedItemAttack(item);
            BigDouble currentFlat = _baseAtk * BigDouble.Pow(1.06, _atkLevel - 1) + (_atkLevel - 1) * 5 + equipped;
            BigDouble multiplier = currentFlat > 0 ? TotalAtk / currentFlat : BigDouble.One;
            return (_baseAtk * BigDouble.Pow(1.06, level - 1) + (level - 1) * 5 + equipped) * multiplier;
        }
        public BigDouble GetCritRateUpgradeCost() => 100 * BigDouble.Pow(1.25, _critRateLevel);

        public UpgradeQuote GetUpgradeQuote(TrainingStat stat, int requestedCount = 1)
        {
            if (requestedCount <= 0) return new UpgradeQuote(0, BigDouble.Zero);

            int level = GetTrainingLevel(stat);
            int limit = Math.Min(requestedCount, int.MaxValue - level);
            if (stat == TrainingStat.CritRate)
            {
                float equippedCrit = 0f;
                foreach (var item in _equippedItems.Values)
                    if (item != null) equippedCrit += item.equipCritRateBonus;
                int maxLevel = Mathf.Max(0, Mathf.CeilToInt((0.95f - _baseCritRate - equippedCrit) / 0.005f - 0.0001f));
                limit = Math.Min(limit, Math.Max(0, maxLevel - level));
            }

            int low = 0;
            int high = limit;
            while (low < high)
            {
                int count = low + (int)(((long)high - low + 1) / 2);
                if (GetUpgradeCost(stat, count) <= _gold) low = count;
                else high = count - 1;
            }
            return new UpgradeQuote(low, GetUpgradeCost(stat, low));
        }

        public BigDouble GetUpgradeCost(TrainingStat stat, int count = 1)
        {
            if (count <= 0) return BigDouble.Zero;
            BigDouble first = stat == TrainingStat.Attack ? GetAtkUpgradeCost()
                : stat == TrainingStat.Health ? GetHpUpgradeCost() : GetCritRateUpgradeCost();
            if (count == 1) return first;
            double growth = stat == TrainingStat.CritRate ? 1.25 : TrainingCostGrowth;
            return first * (BigDouble.Pow(growth, count) - 1) / (growth - 1);
        }

        public int PurchaseUpgrades(TrainingStat stat, int requestedCount = 1)
        {
            UpgradeQuote quote = GetUpgradeQuote(stat, requestedCount);
            if (quote.Count == 0) return 0;
            _gold = BigDouble.Max(0, _gold - quote.Cost);
            if (stat == TrainingStat.Attack) _atkLevel += quote.Count;
            else if (stat == TrainingStat.Health) _hpLevel += quote.Count;
            else _critRateLevel += quote.Count;
            AdvanceGoal(ExpeditionGoal.Training, quote.Count);
            RecalculateStats();
            OnCurrenciesChanged?.Invoke();
            OnGoalsChanged?.Invoke();
            return quote.Count;
        }

        private int GetTrainingLevel(TrainingStat stat) => stat == TrainingStat.Attack ? _atkLevel
            : stat == TrainingStat.Health ? _hpLevel : _critRateLevel;

        public bool TryUpgradeAtk() => PurchaseUpgrades(TrainingStat.Attack) > 0;
        public bool TryUpgradeHp() => PurchaseUpgrades(TrainingStat.Health) > 0;
        public bool TryUpgradeCritRate() => PurchaseUpgrades(TrainingStat.CritRate) > 0;

        public int GetSkillLevel(SkillType type) => SkillTraining.IsValid(type) ? _skillLevels[(int)type] : 0;
        public int[] CopySkillLevels() => (int[])_skillLevels.Clone();
        public BigDouble GetSkillUpgradeCost(SkillType type) => SkillTraining.Cost(type, GetSkillLevel(type));

        public bool CanUpgradeSkill(SkillDataSO skill)
        {
            if (skill == null || !SkillTraining.IsValid(skill.skillType)) return false;
            int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
            BigDouble cost = GetSkillUpgradeCost(skill.skillType);
            return stage >= Mathf.Max(1, skill.unlockStage) && cost > 0 && _gold >= cost;
        }

        public bool TryUpgradeSkill(SkillDataSO skill)
        {
            if (!CanUpgradeSkill(skill)) return false;
            _gold = BigDouble.Max(0, _gold - GetSkillUpgradeCost(skill.skillType));
            _skillLevels[(int)skill.skillType]++;
            OnCurrenciesChanged?.Invoke();
            OnSkillTrainingChanged?.Invoke();
            return true;
        }

        #endregion

        #region Equipment & Gacha

        public bool HasEquipmentLoadout(int index) => EquipmentLoadouts.IsValid(index) && _equipmentLoadouts[index] != null;

        public EquipmentLoadout[] CopyEquipmentLoadouts()
        {
            var result = new EquipmentLoadout[EquipmentLoadouts.Count];
            for (int i = 0; i < result.Length; i++) result[i] = _equipmentLoadouts[i]?.Copy();
            return result;
        }

        public bool IsEquipmentLoadoutCurrent(int index)
        {
            if (!HasEquipmentLoadout(index)) return false;
            var ids = _equipmentLoadouts[index].itemIds;
            for (int slot = 0; slot < EquipmentLoadouts.SlotCount; slot++)
            {
                _equippedItems.TryGetValue((EquipmentSlot)slot, out var item);
                if (!string.Equals(ids[slot] ?? "", item != null ? item.itemId : "", StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        public bool SaveEquipmentLoadout(int index)
        {
            if (!EquipmentLoadouts.IsValid(index) || IsEquipmentLoadoutCurrent(index)) return false;
            var ids = new string[EquipmentLoadouts.SlotCount];
            for (int slot = 0; slot < ids.Length; slot++)
            {
                _equippedItems.TryGetValue((EquipmentSlot)slot, out var item);
                ids[slot] = item != null ? item.itemId : null;
            }
            _equipmentLoadouts[index] = new EquipmentLoadout { itemIds = ids };
            OnLoadoutsChanged?.Invoke();
            return true;
        }

        private bool TryResolveEquipmentLoadout(int index, out EquipmentDataSO[] items)
        {
            items = null;
            if (!HasEquipmentLoadout(index)) return false;
            var ids = _equipmentLoadouts[index].itemIds;
            var resolved = new EquipmentDataSO[EquipmentLoadouts.SlotCount];
            for (int slot = 0; slot < resolved.Length; slot++)
            {
                if (string.IsNullOrEmpty(ids[slot])) continue;
                var item = GetOwnedEquipment(ids[slot]);
                if (item == null || item.slot != (EquipmentSlot)slot) return false;
                resolved[slot] = item;
            }
            items = resolved;
            return true;
        }

        public bool TryPreviewEquipmentLoadout(int index, out EquipmentPreview preview)
        {
            preview = new EquipmentPreview(TotalAtk, TotalHp, TotalCritRate);
            if (!TryResolveEquipmentLoadout(index, out var items)) return false;
            var stance = CombatStances.Get(_combatStance);
            var synergy = PartySynergies.Get(ActivePartySynergy);
            BigDouble equippedAttack = 0, equippedHealth = 0;
            float crit = _baseCritRate + _critRateLevel * 0.005f;
            for (int slot = 0; slot < items.Length; slot++)
            {
                var item = items[slot];
                equippedAttack += GetEquippedItemAttack(item);
                equippedHealth += GetEquippedItemHealth(item);
                if (item != null) crit += item.equipCritRateBonus;
            }
            BigDouble upgradeAttack = _baseAtk * (BigDouble.Pow(1.06, _atkLevel - 1) - 1) + (_atkLevel - 1) * 5;
            BigDouble upgradeHealth = _baseHp * (BigDouble.Pow(1.06, _hpLevel - 1) - 1) + (_hpLevel - 1) * 30;
            BigDouble attack = (_baseAtk + upgradeAttack + equippedAttack) * _ownedAtkMultiplier * stance.Attack * synergy.Attack;
            BigDouble health = (_baseHp + upgradeHealth + equippedHealth) * _ownedHpMultiplier * stance.Health * synergy.Health;
            preview = new EquipmentPreview(attack, health, Mathf.Clamp(crit, 0, 0.95f));
            return true;
        }

        public EquipmentDataSO GetEquipmentLoadoutItem(int index, EquipmentSlot slot) => HasEquipmentLoadout(index)
            && (int)slot >= 0 && (int)slot < EquipmentLoadouts.SlotCount
            ? GetOwnedEquipment(_equipmentLoadouts[index].itemIds[(int)slot]) : null;

        public bool TryApplyEquipmentLoadout(int index)
        {
            if (!TryResolveEquipmentLoadout(index, out var items) || IsEquipmentLoadoutCurrent(index)) return false;
            // Validate every slot first, then publish one complete build and preserve HP once.
            _equippedItems.Clear();
            for (int slot = 0; slot < items.Length; slot++)
            {
                var item = items[slot];
                if (item != null) _equippedItems[(EquipmentSlot)slot] = item;
                if (_equipmentView == null) continue;
                if (item != null) _equipmentView.Equip(item);
                else _equipmentView.Unequip((EquipmentSlot)slot);
            }
            RecalculateStats();
            return true;
        }

        public int GetItemEnhancementLevel(string itemId) => !string.IsNullOrEmpty(itemId)
            && _itemEnhancements.TryGetValue(itemId, out int level) ? level : 0;

        public BigDouble GetEquippedItemAttack(EquipmentDataSO item) => item == null ? BigDouble.Zero
            : item.equipAtkBonus * EquipmentEnhancement.StatMultiplier(GetItemEnhancementLevel(item.itemId));

        public BigDouble GetEquippedItemHealth(EquipmentDataSO item) => item == null ? BigDouble.Zero
            : item.equipHpBonus * EquipmentEnhancement.StatMultiplier(GetItemEnhancementLevel(item.itemId));

        public EquipmentDataSO GetOwnedEquipment(string itemId)
        {
            var item = !string.IsNullOrEmpty(itemId) && _database != null ? _database.GetItemById(itemId) : null;
            return item != null && _ownedItems.TryGetValue(item.itemId, out int count) && count > 0 ? item : null;
        }

        public BigDouble GetItemEnhancementCost(string itemId)
        {
            var item = GetOwnedEquipment(itemId);
            return item == null ? BigDouble.Zero : EquipmentEnhancement.Cost(item.rarity, GetItemEnhancementLevel(item.itemId));
        }

        public bool CanEnhanceItem(string itemId)
        {
            BigDouble cost = GetItemEnhancementCost(itemId);
            return cost > 0 && _gold >= cost;
        }

        public bool TryEnhanceItem(string itemId)
        {
            var item = GetOwnedEquipment(itemId);
            if (item == null) return false;
            BigDouble cost = GetItemEnhancementCost(item.itemId);
            if (cost <= 0 || _gold < cost) return false;
            _gold = BigDouble.Max(0, _gold - cost);
            _itemEnhancements[item.itemId] = GetItemEnhancementLevel(item.itemId) + 1;
            RecalculateStats();
            OnCurrenciesChanged?.Invoke();
            return true;
        }

        // Preview a slot replacement with the same passive collection bonuses and stance as the live build.
        public EquipmentPreview PreviewEquipment(string itemId, int enhancementLevel = -1)
        {
            var item = GetOwnedEquipment(itemId);
            if (item == null) return new EquipmentPreview(TotalAtk, TotalHp, TotalCritRate);
            _equippedItems.TryGetValue(item.slot, out var equipped);
            int level = enhancementLevel < 0 ? GetItemEnhancementLevel(item.itemId) : enhancementLevel;
            double multiplier = EquipmentEnhancement.StatMultiplier(level);
            CombatStanceProfile stance = CombatStances.Get(_combatStance);
            var synergy = PartySynergies.Get(ActivePartySynergy);
            BigDouble attack = TotalAtk + (item.equipAtkBonus * multiplier - GetEquippedItemAttack(equipped))
                * _ownedAtkMultiplier * stance.Attack * synergy.Attack;
            BigDouble health = TotalHp + (item.equipHpBonus * multiplier - GetEquippedItemHealth(equipped))
                * _ownedHpMultiplier * stance.Health * synergy.Health;
            float crit = _baseCritRate + _critRateLevel * 0.005f;
            foreach (var current in _equippedItems.Values)
                if (current != null && current.slot != item.slot) crit += current.equipCritRateBonus;
            crit = Mathf.Clamp(crit + item.equipCritRateBonus, 0f, 0.95f);
            return new EquipmentPreview(attack, health, crit);
        }

        public void EquipItem(EquipmentDataSO item)
        {
            if (item == null) return;
            // Starter gear is also owned, so it survives inventory filtering and saves.
            if (!_ownedItems.ContainsKey(item.itemId)) _ownedItems[item.itemId] = 1;

            _equippedItems[item.slot] = item;
            if (_equipmentView != null)
            {
                _equipmentView.Equip(item);
            }

            RecalculateStats();
        }

        public void UnequipItem(EquipmentSlot slot)
        {
            if (_equippedItems.Remove(slot))
            {
                if (_equipmentView != null)
                {
                    _equipmentView.Unequip(slot);
                }
                RecalculateStats();
            }
        }

        public void AddOwnedItem(string itemId, int count = 1)
        {
            if (_ownedItems.ContainsKey(itemId))
            {
                _ownedItems[itemId] += count;
            }
            else
            {
                _ownedItems[itemId] = count;
            }
            RecalculateStats();
        }

        public int GrantEquipmentCollection()
        {
            if (_database == null || _database.items == null) return 0;
            int granted = 0;
            foreach (var item in _database.items)
            {
                if (item == null || _ownedItems.ContainsKey(item.itemId)) continue;
                _ownedItems[item.itemId] = 1;
                granted++;
            }
            if (granted > 0) RecalculateStats();
            return granted;
        }

        public List<EquipmentDataSO> PullGacha(int pullCount = 1, int diamondCostPerPull = 30)
        {
            if (pullCount <= 0 || diamondCostPerPull <= 0 || pullCount > int.MaxValue / diamondCostPerPull)
                return new List<EquipmentDataSO>();
            int totalCost = pullCount * diamondCostPerPull;
            if (_diamonds < totalCost || _database == null) return new List<EquipmentDataSO>();

            _diamonds -= totalCost;
            OnCurrenciesChanged?.Invoke();

            var pulled = new List<EquipmentDataSO>();
            for (int i = 0; i < pullCount; i++)
            {
                var item = _database.PullRandom();
                if (item != null)
                {
                    AddOwnedItem(item.itemId, 1);
                    pulled.Add(item);

                    // Auto-equip if slot is empty
                    if (!_equippedItems.ContainsKey(item.slot))
                    {
                        EquipItem(item);
                    }
                }
            }

            return pulled;
        }

        #endregion

        #region Stat Calculation Engine

        /// <summary>
        /// Recalculates total stats by aggregating:
        /// Flat = Base + LevelUpgrades + EquippedBonus
        /// Multiplier = 1 + OwnedCumulativeBonus%
        /// </summary>
        public void RecalculateStats()
        {
            // 1. Upgrade contributions
            BigDouble upgradeAtk = _baseAtk * (BigDouble.Pow(1.06, _atkLevel - 1) - 1) + (_atkLevel - 1) * 5;
            BigDouble upgradeHp = _baseHp * (BigDouble.Pow(1.06, _hpLevel - 1) - 1) + (_hpLevel - 1) * 30;
            double upgradeCritRate = _critRateLevel * 0.005;

            // 2. Equipped bonuses
            BigDouble equipAtk = 0;
            BigDouble equipHp = 0;
            float equipCritRate = 0f;
            RageGainMultiplier = AoeRadiusMultiplier = BossDamageMultiplier = 1f;
            DamageReduction = LifeSteal = 0f;

            foreach (var kvp in _equippedItems)
            {
                var item = kvp.Value;
                if (item != null)
                {
                    equipAtk += GetEquippedItemAttack(item);
                    equipHp += GetEquippedItemHealth(item);
                    equipCritRate += item.equipCritRateBonus;
                    RageGainMultiplier += item.rageGainBonus;
                    AoeRadiusMultiplier += item.aoeRadiusBonus;
                    BossDamageMultiplier += item.bossDamageBonus;
                    DamageReduction += item.damageReduction;
                    LifeSteal += item.lifeSteal;
                }
            }

            // 3. Passive Owned bonuses (Cumulative across all owned items!)
            BigDouble ownAtkPercent = 0;
            BigDouble ownHpPercent = 0;

            if (_database != null)
            {
                foreach (var kvp in _ownedItems)
                {
                    string id = kvp.Key;
                    int count = kvp.Value;
                    var item = _database.GetItemById(id);
                    if (item != null)
                    {
                        ownAtkPercent += item.ownAtkBonus * count;
                        ownHpPercent += item.ownHpBonus * count;
                    }
                }
            }

            // 4. Stances and the deployed companion pair affect the complete build.
            CombatStanceProfile stance = CombatStances.Get(_combatStance);
            var synergy = PartySynergies.Get(ActivePartySynergy);
            RageGainMultiplier *= stance.Rage;
            DamageReduction += stance.Reduction + synergy.Reduction;
            _ownedAtkMultiplier = 1.0 + (double)ownAtkPercent * 0.01;
            _ownedHpMultiplier = 1.0 + (double)ownHpPercent * 0.01;
            BigDouble flatAtk = _baseAtk + upgradeAtk + equipAtk;
            TotalAtk = flatAtk * _ownedAtkMultiplier * stance.Attack * synergy.Attack;

            BigDouble flatHp = _baseHp + upgradeHp + equipHp;
            TotalHp = flatHp * _ownedHpMultiplier * stance.Health * synergy.Health;

            TotalCritRate = Mathf.Clamp((float)(_baseCritRate + upgradeCritRate + equipCritRate), 0f, 0.95f);
            TotalCritMultiplier = _baseCritDmg + (_critDmgLevel * 0.05f);
            DamageReduction = Mathf.Clamp(DamageReduction, 0f, 0.75f);
            LifeSteal = Mathf.Clamp(LifeSteal, 0f, 0.2f);

            // 5. Push to HeroCombat
            if (_heroCombat != null)
            {
                _heroCombat.ConfigureStats(TotalAtk, TotalCritRate, TotalCritMultiplier,
                    AoeRadiusMultiplier, BossDamageMultiplier, LifeSteal);
            }

            var hero = _heroCombat != null ? _heroCombat.GetComponent<HeroController>() : FindObjectOfType<HeroController>();
            if (hero != null) hero.ConfigureVitals(TotalHp, DamageReduction, RageGainMultiplier);

            OnStatsRecalculated?.Invoke();
        }

        #endregion

        #region Save / Load Data Adapters

        public void SetDatabase(EquipmentDatabaseSO db) => _database = db;
        public void SetHeroCombat(HeroCombat combat) => _heroCombat = combat;
        public void SetEquipmentView(HeroEquipmentView view) => _equipmentView = view;

        public void LoadFromSave(BigDouble gold, int diamonds, int atkLvl, int hpLvl, int critLvl, Dictionary<string, int> owned, List<string> equippedIds, int critDmgLvl = 0, CombatStance stance = CombatStance.Balanced,
            int[] companionLevels = null, int deployedCompanions = 0, int[] goalProgress = null,
            int[] claimedGoalTiers = null, int savedStage = 1, Dictionary<string, int> itemEnhancements = null,
            int adventureClaims = 0, TrainingAutomationMode automationMode = TrainingAutomationMode.Off,
            int highestClearedStage = 0, string pendingBossLootId = null, int pendingBossLootStage = 0,
            EquipmentLoadout[] equipmentLoadouts = null, int[] skillLevels = null)
        {
            _loadedFromSave = true;
            _adventureClaims = Mathf.Clamp(adventureClaims, 0, AdventurePath.Count);
            _automationMode = TrainingAutomation.IsValid(automationMode) ? automationMode : TrainingAutomationMode.Off;
            _automationTimer = 0f;
            for (int i = 0; i < _skillLevels.Length; i++)
                _skillLevels[i] = skillLevels != null && i < skillLevels.Length ? Mathf.Clamp(skillLevels[i], 1, SkillTraining.MaxLevel) : 1;
            for (int i = 0; i < _equipmentLoadouts.Length; i++)
            {
                var entry = equipmentLoadouts != null && i < equipmentLoadouts.Length ? equipmentLoadouts[i] : null;
                _equipmentLoadouts[i] = entry?.itemIds != null && entry.itemIds.Length == EquipmentLoadouts.SlotCount ? entry.Copy() : null;
            }
            _highestClearedStage = Math.Max(Math.Max(0, highestClearedStage), (int)Math.Max(0L, (long)savedStage - 1));
            _pendingBossLootId = null;
            _pendingBossLootStage = 0;
            _gold = gold;
            _diamonds = diamonds;
            _atkLevel = Mathf.Max(1, atkLvl);
            _hpLevel = Mathf.Max(1, hpLvl);
            _critRateLevel = Mathf.Max(0, critLvl);
            _critDmgLevel = Mathf.Max(0, critDmgLvl);
            _combatStance = stance >= CombatStance.Balanced && stance <= CombatStance.Fury ? stance : CombatStance.Balanced;
            _stanceSwitchTimer = 0f;
            for (int i = 0; i < ExpeditionGoals.Count; i++)
            {
                _goalProgress[i] = goalProgress != null && i < goalProgress.Length ? Mathf.Max(0, goalProgress[i]) : 0;
                _claimedGoalTiers[i] = claimedGoalTiers != null && i < claimedGoalTiers.Length
                    ? Mathf.Clamp(claimedGoalTiers[i], 0, ExpeditionGoals.TierCount) : 0;
            }
            // Existing saves can recover training levels and bosses already cleared from their current progression.
            _goalProgress[(int)ExpeditionGoal.Training] = Math.Max(_goalProgress[(int)ExpeditionGoal.Training],
                (int)Math.Min(int.MaxValue, (long)_atkLevel - 1 + _hpLevel - 1 + _critRateLevel));
            if (goalProgress == null || goalProgress.Length <= (int)ExpeditionGoal.Bosses)
                _goalProgress[(int)ExpeditionGoal.Bosses] = (int)Math.Max(0L, (long)savedStage - 1);
            _deployedCompanions = 0;
            for (int i = 0; i < Companions.Count; i++)
            {
                _companionLevels[i] = companionLevels != null && i < companionLevels.Length ? Mathf.Clamp(companionLevels[i], 0, Companions.MaxLevel) : 0;
                if (_companionLevels[i] > 0 && (deployedCompanions & (1 << i)) != 0 && DeployedCompanionCount < Companions.Capacity)
                    _deployedCompanions |= 1 << i;
            }

            _ownedItems.Clear();
            if (owned != null)
            {
                foreach (var kvp in owned) _ownedItems[kvp.Key] = kvp.Value;
            }

            _itemEnhancements.Clear();
            if (itemEnhancements != null)
                foreach (var entry in itemEnhancements)
                {
                    var item = GetOwnedEquipment(entry.Key);
                    if (item == null || entry.Value <= 0) continue;
                    _itemEnhancements[item.itemId] = Mathf.Clamp(entry.Value, 0, EquipmentEnhancement.MaxLevel);
                }

            _equippedItems.Clear();
            if (_equipmentView != null)
                foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot))) _equipmentView.Unequip(slot);
            if (_database != null && equippedIds != null)
            {
                for (int i = 0; i < equippedIds.Count; i++)
                {
                    var item = _database.GetItemById(equippedIds[i]);
                    if (item != null)
                    {
                        _equippedItems[item.slot] = item;
                        if (_equipmentView != null) _equipmentView.Equip(item);
                    }
                }
            }

            if (BossMilestoneLoot.IsMilestone(pendingBossLootStage) && pendingBossLootStage <= _highestClearedStage
                && GetOwnedEquipment(pendingBossLootId) != null)
            {
                _pendingBossLootId = _database.GetItemById(pendingBossLootId).itemId;
                _pendingBossLootStage = pendingBossLootStage;
            }
            RecalculateStats();
            OnCurrenciesChanged?.Invoke();
            OnPartyChanged?.Invoke();
            OnGoalsChanged?.Invoke();
            OnAdventureChanged?.Invoke();
            OnLoadoutsChanged?.Invoke();
            OnSkillTrainingChanged?.Invoke();
        }

        #endregion
    }
}
