using System;
using System.Collections.Generic;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Combat;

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
        private bool _loadedFromSave;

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

        public event Action OnStatsRecalculated;
        public event Action OnCurrenciesChanged;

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

        private void Update() => TickStanceCooldown(Time.deltaTime);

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
            _diamonds += amount;
            OnCurrenciesChanged?.Invoke();
        }

        public BigDouble GetAtkUpgradeCost() => 10 * BigDouble.Pow(1.10, _atkLevel - 1);
        public BigDouble GetHpUpgradeCost() => 10 * BigDouble.Pow(1.10, _hpLevel - 1);
        public BigDouble GetMeaningfulAtkUpgradeCost()
        {
            BigDouble cost = 0;
            BigDouble target = TotalAtk * 1.1;
            int level = _atkLevel;
            while (CalculateAtkAtLevel(level) < target && level - _atkLevel < 1000)
            {
                cost += 10 * BigDouble.Pow(1.10, level - 1);
                level++;
            }
            return cost;
        }

        private BigDouble CalculateAtkAtLevel(int level)
        {
            BigDouble equipped = 0;
            foreach (var item in _equippedItems.Values)
                if (item != null) equipped += item.equipAtkBonus;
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
            double growth = stat == TrainingStat.CritRate ? 1.25 : 1.10;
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
            RecalculateStats();
            OnCurrenciesChanged?.Invoke();
            return quote.Count;
        }

        private int GetTrainingLevel(TrainingStat stat) => stat == TrainingStat.Attack ? _atkLevel
            : stat == TrainingStat.Health ? _hpLevel : _critRateLevel;

        public bool TryUpgradeAtk() => PurchaseUpgrades(TrainingStat.Attack) > 0;
        public bool TryUpgradeHp() => PurchaseUpgrades(TrainingStat.Health) > 0;
        public bool TryUpgradeCritRate() => PurchaseUpgrades(TrainingStat.CritRate) > 0;

        #endregion

        #region Equipment & Gacha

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
                    equipAtk += item.equipAtkBonus;
                    equipHp += item.equipHpBonus;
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

            // 4. Stances multiply the complete build and preserve the hero's health ratio.
            CombatStanceProfile stance = CombatStances.Get(_combatStance);
            RageGainMultiplier *= stance.Rage;
            DamageReduction += stance.Reduction;
            BigDouble flatAtk = _baseAtk + upgradeAtk + equipAtk;
            TotalAtk = flatAtk * (1.0 + (double)ownAtkPercent * 0.01) * stance.Attack;

            BigDouble flatHp = _baseHp + upgradeHp + equipHp;
            TotalHp = flatHp * (1.0 + (double)ownHpPercent * 0.01) * stance.Health;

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

        public void LoadFromSave(BigDouble gold, int diamonds, int atkLvl, int hpLvl, int critLvl, Dictionary<string, int> owned, List<string> equippedIds, int critDmgLvl = 0, CombatStance stance = CombatStance.Balanced)
        {
            _loadedFromSave = true;
            _gold = gold;
            _diamonds = diamonds;
            _atkLevel = Mathf.Max(1, atkLvl);
            _hpLevel = Mathf.Max(1, hpLvl);
            _critRateLevel = Mathf.Max(0, critLvl);
            _critDmgLevel = Mathf.Max(0, critDmgLvl);
            _combatStance = stance >= CombatStance.Balanced && stance <= CombatStance.Fury ? stance : CombatStance.Balanced;
            _stanceSwitchTimer = 0f;

            _ownedItems.Clear();
            if (owned != null)
            {
                foreach (var kvp in owned) _ownedItems[kvp.Key] = kvp.Value;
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

            RecalculateStats();
            OnCurrenciesChanged?.Invoke();
        }

        #endregion
    }
}
