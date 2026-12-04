using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EquipmentEnhancementValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static HeroController _hero;
    private static EquipmentDataSO _sword, _axe, _shield, _unowned;
    private static Dictionary<string, int> _owned;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _hero = new GameObject("Enhancement Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _stats = new GameObject("Enhancement Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            var database = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
            _sword = Item("enhancement_sword", EquipmentSlot.Weapon, Rarity.Common, 40, 100, 0.05f);
            _axe = Item("enhancement_axe", EquipmentSlot.Weapon, Rarity.Epic, 70, 30, 0.2f);
            _shield = Item("enhancement_shield", EquipmentSlot.Shield, Rarity.Rare, 5, 200, 0.03f);
            _unowned = Item("enhancement_unowned", EquipmentSlot.Mount, Rarity.Mythic, 50, 50, 0);
            _sword.rageGainBonus = 0.2f;
            _sword.aoeRadiusBonus = 0.15f;
            _sword.bossDamageBonus = 0.3f;
            _sword.damageReduction = 0.1f;
            _sword.lifeSteal = 0.05f;
            database.items.AddRange(new[] { _sword, _axe, _shield, _unowned });
            _stats.SetDatabase(database);
            _owned = new Dictionary<string, int> { { _sword.itemId, 3 }, { _axe.itemId, 1 }, { _shield.itemId, 1 } };
            Reset();

            Check(EquipmentEnhancement.StatMultiplier(-1) == 1 && EquipmentEnhancement.StatMultiplier(0) == 1
                && EquipmentEnhancement.StatMultiplier(20) == 3 && EquipmentEnhancement.StatMultiplier(int.MaxValue) == 3,
                "Enhancement multipliers stay between 100% and 300% of base");
            for (int rarity = 0; rarity <= (int)Rarity.Mythic; rarity++)
            {
                Near(EquipmentEnhancement.Cost((Rarity)rarity, 0), 100 * (rarity + 1), "Initial price scales by rarity");
                Near(EquipmentEnhancement.Cost((Rarity)rarity, 1), 160 * (rarity + 1), "Each next price grows by 60%");
            }
            Check(EquipmentEnhancement.Cost((Rarity)100, 0) == 0 && EquipmentEnhancement.Cost(Rarity.Common, -1) == 0
                && EquipmentEnhancement.Cost(Rarity.Common, 20) == 0, "Invalid or maximum levels have no purchasable quote");
            BigDouble gold = _stats.Gold;
            Check(!_stats.TryEnhanceItem(null) && !_stats.TryEnhanceItem("") && !_stats.TryEnhanceItem("missing")
                && !_stats.TryEnhanceItem(_unowned.itemId) && _stats.Gold == gold,
                "Invalid, unknown, and unowned items cannot consume gold or create equipment");

            ValidateLiveStats();
            ValidateComparison();
            ValidateCapAndAffordability();
            ValidatePersistence();
            Debug.Log($"EQUIPMENT ENHANCEMENT VALIDATION PASSED: {_assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateLiveStats()
    {
        BigDouble attack = _stats.TotalAtk;
        BigDouble health = _stats.TotalHp;
        int diamonds = _stats.Diamonds;
        Check(_stats.TryEnhanceItem(_axe.itemId) && _stats.GetItemEnhancementLevel(_axe.itemId) == 1,
            "Owned equipment can be enhanced before equipping it");
        Near(_stats.TotalAtk, attack, "Enhancing an unequipped item grants no active attack");
        Near(_stats.TotalHp, health, "Enhancing an unequipped item grants no active health");
        var gold = _stats.Gold;
        float rage = _stats.RageGainMultiplier, aoe = _stats.AoeRadiusMultiplier;
        float reduction = _stats.DamageReduction, lifesteal = _stats.LifeSteal;
        float boss = _stats.BossDamageMultiplier, crit = _stats.TotalCritRate;
        _hero.TakeDamage(100);
        double ratio = (double)(_hero.CurrentHp / _hero.MaxHp);
        Check(_stats.TryEnhanceItem(_sword.itemId) && _stats.GetItemEnhancementLevel(_sword.itemId) == 1,
            "Equipped items enhance exactly one level at a time");
        Near(_stats.Gold, gold - 100, "A successful enhancement charges its displayed gold price once");
        // Three sword copies plus one axe and one shield yield +10% ATK and +25% HP passives.
        Near(_stats.TotalAtk - attack, 4 * 1.1 * 0.85f, "Enhanced flat attack includes ownership and the selected stance");
        Near(_stats.TotalHp - health, 10 * 1.25 * 1.25f, "Enhanced flat health includes ownership and the selected stance");
        Near(_hero.GetComponent<HeroCombat>().BaseAtk, _stats.TotalAtk, "Enhancement reaches the real combat damage source");
        Near(_hero.MaxHp, _stats.TotalHp, "Enhancement reaches the hero's actual maximum health");
        Check(Math.Abs((double)(_hero.CurrentHp / _hero.MaxHp) - ratio) < 0.00001,
            "Enhancing equipped health preserves the current HP percentage");
        Check(_stats.Diamonds == diamonds && _stats.OwnedItems[_sword.itemId] == 3
            && _stats.RageGainMultiplier == rage && _stats.AoeRadiusMultiplier == aoe
            && _stats.DamageReduction == reduction && _stats.LifeSteal == lifesteal
            && _stats.BossDamageMultiplier == boss && _stats.TotalCritRate == crit,
            "Enhancement preserves copies, diamonds, passive ownership, crit, and special effects");
        Check(_sword.equipAtkBonus == 40 && _sword.equipHpBonus == 100,
            "Runtime enhancement never mutates shared equipment asset stats");
        _stats.UnequipItem(EquipmentSlot.Weapon);
        BigDouble unequippedAttack = _stats.TotalAtk;
        _stats.EquipItem(_sword);
        Near(_stats.TotalAtk - unequippedAttack, 44 * 1.1 * 0.85f, "Re-equipping restores the enhanced item contribution");
        _stats.AddOwnedItem(_sword.itemId, 2);
        Check(_stats.GetItemEnhancementLevel(_sword.itemId) == 1 && _stats.OwnedItems[_sword.itemId] == 5,
            "New duplicate copies keep the existing enhancement and still add ownership bonuses");
    }

    private static void ValidateComparison()
    {
        var attack = _stats.TotalAtk;
        var health = _stats.TotalHp;
        var gold = _stats.Gold;
        var preview = _stats.PreviewEquipment(_axe.itemId);
        Check(_stats.TotalAtk == attack && _stats.TotalHp == health && _stats.Gold == gold
            && _stats.EquippedItems[EquipmentSlot.Weapon] == _sword, "Inspecting a comparison has no gameplay side effects");
        _stats.EquipItem(_axe);
        Near(_stats.TotalAtk, preview.Attack, "Swap preview matches actual attack after equipping the inspected item");
        Near(_stats.TotalHp, preview.Health, "Swap preview matches actual health after equipping the inspected item");
        Check(Mathf.Abs(_stats.TotalCritRate - preview.CritRate) < 0.000001f, "Swap preview matches actual crit chance");
        var next = _stats.PreviewEquipment(_axe.itemId, 2);
        Check(_stats.TryEnhanceItem(_axe.itemId), "A second enhancement can be purchased");
        Near(_stats.TotalAtk, next.Attack, "Next enhancement preview matches its resulting attack");
        Near(_stats.TotalHp, next.Health, "Next enhancement preview matches its resulting health");
        _stats.UnequipItem(EquipmentSlot.Shield);
        preview = _stats.PreviewEquipment(_shield.itemId);
        _stats.EquipItem(_shield);
        Near(_stats.TotalHp, preview.Health, "Comparison supports filling an empty equipment slot");
        var invalid = _stats.PreviewEquipment(_unowned.itemId);
        Near(invalid.Attack, _stats.TotalAtk, "Unowned comparison does not grant hypothetical ownership bonuses");

        float originalCrit = _axe.equipCritRateBonus;
        _axe.equipCritRateBonus = 0;
        _stats.LoadFromSave(1000, 300, 1, 1, 150, _owned, new List<string> { _sword.itemId, _shield.itemId });
        Check(_stats.TotalCritRate == 0.95f, "Crit preview regression starts from the capped live build");
        preview = _stats.PreviewEquipment(_axe.itemId);
        _stats.EquipItem(_axe);
        Check(Mathf.Abs(preview.CritRate - 0.93f) < 0.000001f && Mathf.Abs(preview.CritRate - _stats.TotalCritRate) < 0.000001f,
            "A lower-crit replacement calculates from uncapped bonuses rather than subtracting from the cap");
        _axe.equipCritRateBonus = originalCrit;
    }

    private static void ValidateCapAndAffordability()
    {
        Reset(99);
        var attack = _stats.TotalAtk;
        Check(!_stats.CanEnhanceItem(_sword.itemId) && !_stats.TryEnhanceItem(_sword.itemId)
            && _stats.Gold == 99 && _stats.TotalAtk == attack && _stats.GetItemEnhancementLevel(_sword.itemId) == 0,
            "Insufficient gold leaves level, balance, and combat stats unchanged");
        _stats.AddGold(1, false);
        Check(_stats.TryEnhanceItem(_sword.itemId) && _stats.Gold == 0, "An exact balance buys one enhancement without negative gold");
        Reset();
        BigDouble expectedGold = _stats.Gold;
        for (int level = 0; level < EquipmentEnhancement.MaxLevel; level++)
        {
            var cost = _stats.GetItemEnhancementCost(_sword.itemId);
            expectedGold -= cost;
            Check(_stats.TryEnhanceItem(_sword.itemId) && _stats.GetItemEnhancementLevel(_sword.itemId) == level + 1,
                "Every enhancement level is reachable: +" + (level + 1));
            Near(_stats.Gold, expectedGold, "Successive enhancement charges remain exact");
        }
        Near(_stats.GetEquippedItemAttack(_sword), 120, "Maximum enhancement gives 300% base equipped ATK");
        Near(_stats.GetEquippedItemHealth(_sword), 300, "Maximum enhancement gives 300% base equipped HP");
        Check(!_stats.CanEnhanceItem(_sword.itemId) && !_stats.TryEnhanceItem(_sword.itemId)
            && _stats.GetItemEnhancementCost(_sword.itemId) == 0 && _stats.Gold == expectedGold,
            "Maximum enhancement cannot charge for an ineffective upgrade");
        Check(_stats.GetGoalProgress(ExpeditionGoal.Training) == 7,
            "Item enhancement does not count as buying hero training levels");
    }

    private static void ValidatePersistence()
    {
        var save = SaveSystem.Instance;
        string filename = "enhancement_validation_" + Guid.NewGuid().ToString("N") + ".json";
        Set(save, "_saveFileName", filename);
        string path = Path.Combine(Application.persistentDataPath, filename);
        var attack = _stats.TotalAtk;
        var gold = _stats.Gold;
        save.SaveGame();
        Reset();
        Check(save.LoadGame() && _stats.GetItemEnhancementLevel(_sword.itemId) == 20 && _stats.OwnedItems[_sword.itemId] == 3,
            "Save roundtrip restores enhancements and duplicate counts independently");
        Near(_stats.TotalAtk, attack, "Reloading applies saved enhancement to the live build");
        Near(_stats.Gold, gold, "Reloading cannot repeat an enhancement charge");
        var legacy = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        legacy.itemEnhancements = null;
        File.WriteAllText(path, JsonUtility.ToJson(legacy));
        Check(save.LoadGame() && _stats.GetItemEnhancementLevel(_sword.itemId) == 0
            && _stats.OwnedItems[_sword.itemId] == 3 && _stats.EquippedItems[EquipmentSlot.Weapon] == _sword,
            "Older saves without enhancement fields preserve gear and start at +0");
        var malformed = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        malformed.itemEnhancements = new List<EquipmentEnhancementSaveEntry>
        {
            new EquipmentEnhancementSaveEntry { itemId = _sword.itemId, level = 1 },
            new EquipmentEnhancementSaveEntry { itemId = _sword.itemId.ToUpperInvariant(), level = int.MaxValue },
            new EquipmentEnhancementSaveEntry { itemId = _axe.itemId, level = -3 },
            new EquipmentEnhancementSaveEntry { itemId = _unowned.itemId, level = 10 },
            new EquipmentEnhancementSaveEntry { itemId = "unknown", level = 10 },
            new EquipmentEnhancementSaveEntry { itemId = "", level = 10 }, null
        };
        File.WriteAllText(path, JsonUtility.ToJson(malformed));
        Check(save.LoadGame() && _stats.GetItemEnhancementLevel(_sword.itemId) == 20 && _stats.ItemEnhancements.Count == 1,
            "Duplicate or malformed enhancement entries are bounded and ignore unknown/unowned items");
        save.SaveGame();
        File.WriteAllText(path, "broken json");
        Check(save.LoadGame() && _stats.GetItemEnhancementLevel(_sword.itemId) == 20,
            "Backup recovery retains enhancement levels alongside equipment");
        save.DeleteSave();
    }

    private static EquipmentDataSO Item(string id, EquipmentSlot slot, Rarity rarity, int atk, int hp, float crit)
    {
        var item = ScriptableObject.CreateInstance<EquipmentDataSO>();
        item.itemId = id;
        item.slot = slot;
        item.rarity = rarity;
        item.equipAtkBonus = atk;
        item.equipHpBonus = hp;
        item.equipCritRateBonus = crit;
        item.ownAtkBonus = 2;
        item.ownHpBonus = 5;
        return item;
    }

    private static void Reset(double gold = 1000000000) => _stats.LoadFromSave(gold, 300, 5, 4, 0, _owned,
        new List<string> { _sword.itemId, _shield.itemId }, stance: CombatStance.Guardian);
    private static void Near(BigDouble actual, BigDouble expected, string message) =>
        Check(Math.Abs((double)(actual - expected)) <= Math.Max(0.00001, Math.Abs((double)expected) * 0.000001), message);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
