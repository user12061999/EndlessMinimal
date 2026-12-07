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

public static class EquipmentLoadoutValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static HeroController _hero;
    private static EquipmentDataSO _sword, _axe, _helmet, _shield, _unowned;
    private static Dictionary<string, int> _owned;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _hero = new GameObject("Loadout Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _stats = new GameObject("Loadout Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            var database = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
            _sword = Item("loadout_sword", EquipmentSlot.Weapon, 40, 30, 0.02f);
            _axe = Item("loadout_axe", EquipmentSlot.Weapon, 90, 10, 0.4f);
            _helmet = Item("loadout_helmet", EquipmentSlot.Headgear, 5, 120, 0.01f);
            _shield = Item("loadout_shield", EquipmentSlot.Shield, 10, 300, 0.1f);
            _unowned = Item("loadout_unowned", EquipmentSlot.Mount, 9000, 9000, 0.9f);
            _axe.bossDamageBonus = 0.3f;
            _shield.damageReduction = 0.15f;
            database.items.AddRange(new[] { _sword, _axe, _helmet, _shield, _unowned });
            _stats.SetDatabase(database);
            _owned = new Dictionary<string, int> { { _sword.itemId, 2 }, { _axe.itemId, 1 }, { _helmet.itemId, 1 }, { _shield.itemId, 1 } };
            Reset();
            ValidateTransactions();
            ValidateEmptyAndMalformedSets();
            ValidatePersistence();
            Debug.Log($"EQUIPMENT LOADOUT VALIDATION PASSED: {_assertions} assertions; atomic equipment sets, live previews, HP preservation, empty slots, invalid data and save migration.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateTransactions()
    {
        Check(!_stats.HasEquipmentLoadout(0) && !_stats.HasEquipmentLoadout(1)
            && !_stats.TryApplyEquipmentLoadout(0) && !_stats.TryPreviewEquipmentLoadout(0, out _), "Fresh equipment sets are empty and cannot change gear");
        Check(!_stats.SaveEquipmentLoadout(-1) && !_stats.SaveEquipmentLoadout(2)
            && !_stats.TryApplyEquipmentLoadout(int.MaxValue) && _stats.GetEquipmentLoadoutItem(0, (EquipmentSlot)99) == null,
            "Invalid set and slot indices cannot mutate the build");
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        int events = 0;
        Action changed = () => events++;
        _stats.OnLoadoutsChanged += changed;
        Check(_stats.SaveEquipmentLoadout(0) && _stats.HasEquipmentLoadout(0) && _stats.IsEquipmentLoadoutCurrent(0)
            && events == 1, "Saving the farming set captures the current five equipment slots once");
        Check(!_stats.SaveEquipmentLoadout(0) && !_stats.TryApplyEquipmentLoadout(0) && events == 1,
            "Repeated save and apply input does not create ineffective transactions");
        _stats.OnLoadoutsChanged -= changed;
        _stats.EquipItem(_axe);
        _stats.EquipItem(_shield);
        _stats.UnequipItem(EquipmentSlot.Headgear);
        Check(_stats.SaveEquipmentLoadout(1), "The boss set can retain a different weapon, shield, and deliberately empty headgear");
        Check(_stats.TrySetCombatStance(CombatStance.Guardian), "Loadout checks use a real non-default combat stance");
        Check(_stats.TryTrainCompanion(CompanionRole.Ranger), "Loadout checks retain a real deployed companion");
        gold = _stats.Gold;
        float stanceCooldown = _stats.StanceSwitchRemaining;
        _hero.TakeDamage(100);
        double ratio = (double)(_hero.CurrentHp / _hero.MaxHp);
        var attack = _stats.TotalAtk;
        var health = _stats.TotalHp;
        Check(_stats.TryPreviewEquipmentLoadout(0, out var preview), "A saved farming build has a full stat preview");
        Check(_stats.TotalAtk == attack && _stats.TotalHp == health && _stats.EquippedItems[EquipmentSlot.Weapon] == _axe
            && _stats.Gold == gold, "Previewing a saved set does not alter equipment, HP, stats, or money");
        int recalculations = 0;
        bool completeBuildSeen = true;
        Action recalculated = () =>
        {
            recalculations++;
            completeBuildSeen &= _stats.EquippedItems[EquipmentSlot.Weapon] == _sword
                && _stats.EquippedItems.ContainsKey(EquipmentSlot.Headgear) && !_stats.EquippedItems.ContainsKey(EquipmentSlot.Shield);
        };
        _stats.OnStatsRecalculated += recalculated;
        Check(_stats.TryApplyEquipmentLoadout(0), "Applying the farming set restores the saved build");
        _stats.OnStatsRecalculated -= recalculated;
        Check(recalculations == 1 && completeBuildSeen, "Listeners see one complete equipment transaction, including emptied slots");
        Near(_stats.TotalAtk, preview.Attack, "Farming ATK preview includes current enhancements, ownership and stance");
        Near(_stats.TotalHp, preview.Health, "Farming HP preview matches the real completed build");
        Check(Mathf.Abs(_stats.TotalCritRate - preview.CritRate) < 0.00001f, "Farming crit preview matches live combat");
        Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Changing several HP items preserves the current health percentage");
        Check(_hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk && _hero.MaxHp == _stats.TotalHp,
            "Applying a set updates actual damage and maximum health");
        Check(_stats.Gold == gold && _stats.Diamonds == diamonds && _stats.OwnedItems[_sword.itemId] == 2
            && _stats.GetItemEnhancementLevel(_axe.itemId) == 2, "Switching sets neither spends currency nor creates copies or changes enhancements");
        Check(_stats.SelectedStance == CombatStance.Guardian && _stats.StanceSwitchRemaining == stanceCooldown
            && _stats.IsCompanionDeployed(CompanionRole.Ranger), "Equipment sets preserve the selected stance, its cooldown and companions");
        Check(_stats.TryEnhanceItem(_axe.itemId) && _stats.TryPreviewEquipmentLoadout(1, out preview)
            && _stats.TryApplyEquipmentLoadout(1), "A stored set uses the item's latest enhancement rather than a snapshot of its old stats");
        Near(_stats.TotalAtk, preview.Attack, "Enhanced boss-set preview agrees with live ATK");
        Near(_stats.TotalHp, preview.Health, "Enhanced boss-set preview agrees with live HP");
        Check(_stats.BossDamageMultiplier > 1 && _stats.DamageReduction >= 0.15f,
            "Applying a set also restores equipment build effects");
        var copied = _stats.CopyEquipmentLoadouts();
        copied[1].itemIds[0] = _unowned.itemId;
        copied[0] = null;
        Check(_stats.GetEquipmentLoadoutItem(1, EquipmentSlot.Weapon) == _axe && _stats.HasEquipmentLoadout(0),
            "Save adapters expose independent copies of both the set array and its item IDs");
    }

    private static void ValidateEmptyAndMalformedSets()
    {
        foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot))) _stats.UnequipItem(slot);
        Check(_stats.SaveEquipmentLoadout(0), "An intentionally empty build can be saved");
        _stats.EquipItem(_sword);
        Check(_stats.TryPreviewEquipmentLoadout(0, out var preview) && _stats.TryApplyEquipmentLoadout(0)
            && _stats.EquippedItems.Count == 0, "Applying an empty saved build unequips all five slots");
        Near(_stats.TotalAtk, preview.Attack, "Empty-build preview retains base, training, collection and stance bonuses");
        var originalAttack = _axe.equipAtkBonus;
        var originalHealth = _axe.equipHpBonus;
        _axe.equipAtkBonus = _axe.equipHpBonus = BigDouble.Pow(10, 100);
        _stats.EquipItem(_axe);
        Check(_stats.TryPreviewEquipmentLoadout(0, out preview) && preview.Attack > 0 && preview.Health > 0
            && _stats.TryApplyEquipmentLoadout(0), "Empty-build previews retain base stats even when replacing equipment with enormous idle-game values");
        Near(_stats.TotalAtk, preview.Attack, "Huge-item replacement preview avoids subtractive precision loss");
        _axe.equipAtkBonus = originalAttack;
        _axe.equipHpBonus = originalHealth;
        foreach (string invalid in new[] { "missing_item", _unowned.itemId, _helmet.itemId })
        {
            var malformed = new EquipmentLoadout { itemIds = new[] { invalid, null, null, null, null } };
            Reset(new[] { malformed });
            var attack = _stats.TotalAtk;
            Check(_stats.HasEquipmentLoadout(0) && !_stats.TryPreviewEquipmentLoadout(0, out _)
                && !_stats.TryApplyEquipmentLoadout(0) && _stats.TotalAtk == attack
                && _stats.EquippedItems[EquipmentSlot.Weapon] == _sword && !_stats.OwnedItems.ContainsKey(_unowned.itemId),
                "Unknown, unowned, or wrong-slot saved gear cannot partially replace a build or grant ownership: " + invalid);
            Check(_stats.SaveEquipmentLoadout(0) && _stats.IsEquipmentLoadoutCurrent(0), "The player can replace an unavailable set with valid current gear");
        }
        Reset(new[] { new EquipmentLoadout { itemIds = new[] { _sword.itemId } }, new EquipmentLoadout(), new EquipmentLoadout() });
        Check(!_stats.HasEquipmentLoadout(0) && !_stats.HasEquipmentLoadout(1) && _stats.CopyEquipmentLoadouts().Length == 2,
            "Malformed item arrays are discarded and extra saved set slots are ignored");
        var ids = new[] { _axe.itemId.ToUpperInvariant(), null, null, null, null };
        var source = new EquipmentLoadout { itemIds = ids };
        Reset(new[] { source });
        ids[0] = _unowned.itemId;
        Check(_stats.TryApplyEquipmentLoadout(0) && _stats.EquippedItems[EquipmentSlot.Weapon] == _axe,
            "Loading defensively copies saved IDs and resolves existing IDs without case sensitivity");
        _stats.LoadFromSave(10000, 300, 1, 1, 150, _owned, new List<string> { _axe.itemId }, equipmentLoadouts: new[]
        {
            new EquipmentLoadout { itemIds = new[] { _sword.itemId, null, null, null, null } }
        });
        Check(_stats.TotalCritRate == 0.95f && _stats.TryPreviewEquipmentLoadout(0, out preview)
            && _stats.TryApplyEquipmentLoadout(0) && Mathf.Abs(preview.CritRate - _stats.TotalCritRate) < 0.00001f,
            "Replacing a crit-capped build computes its preview from uncapped bonuses");
        _hero.TakeDamage(_hero.MaxHp * 100);
        Check(_hero.IsDead && _stats.SaveEquipmentLoadout(1), "A dead hero can still prepare equipment for respawn");
        _stats.EquipItem(_shield);
        Check(_stats.TryApplyEquipmentLoadout(1) && _hero.IsDead && _hero.CurrentHp == 0,
            "Applying gear while dead cannot heal or bypass respawning");
        Call(_hero, "Respawn");
    }

    private static void ValidatePersistence()
    {
        Reset();
        _stats.SaveEquipmentLoadout(0);
        _stats.EquipItem(_axe);
        _stats.EquipItem(_shield);
        _stats.SaveEquipmentLoadout(1);
        var save = SaveSystem.Instance;
        string filename = "loadout_validation_" + Guid.NewGuid().ToString("N") + ".json";
        Set(save, "_saveFileName", filename);
        string path = Path.Combine(Application.persistentDataPath, filename);
        save.SaveGame();
        Reset();
        Check(save.LoadGame() && _stats.HasEquipmentLoadout(0) && _stats.HasEquipmentLoadout(1)
            && _stats.IsEquipmentLoadoutCurrent(1), "Save roundtrip restores both stored sets and the independently equipped build");
        Check(_stats.TryApplyEquipmentLoadout(0) && _stats.EquippedItems[EquipmentSlot.Weapon] == _sword
            && !_stats.EquippedItems.ContainsKey(EquipmentSlot.Shield), "Restored sets remain usable and retain intentional empty slots");
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        data.equipmentLoadouts = null;
        File.WriteAllText(path, JsonUtility.ToJson(data));
        Check(save.LoadGame() && !_stats.HasEquipmentLoadout(0) && !_stats.HasEquipmentLoadout(1)
            && _stats.EquippedItems[EquipmentSlot.Weapon] == _axe && _stats.GetItemEnhancementLevel(_axe.itemId) == 2,
            "Older saves gain two empty sets while keeping their current equipment, ownership and enhancements");
        _stats.SaveEquipmentLoadout(1);
        save.SaveGame();
        save.SaveGame();
        File.WriteAllText(path, "broken json");
        Check(save.LoadGame() && _stats.HasEquipmentLoadout(1) && _stats.IsEquipmentLoadoutCurrent(1),
            "Backup recovery restores saved equipment sets alongside the current build");
        save.DeleteSave();
    }

    private static EquipmentDataSO Item(string id, EquipmentSlot slot, int attack, int health, float crit)
    {
        var item = ScriptableObject.CreateInstance<EquipmentDataSO>();
        item.itemId = item.itemName = id;
        item.slot = slot;
        item.equipAtkBonus = attack;
        item.equipHpBonus = health;
        item.equipCritRateBonus = crit;
        return item;
    }

    private static void Reset(EquipmentLoadout[] sets = null) => _stats.LoadFromSave(100000, 300, 5, 5, 0, _owned,
        new List<string> { _sword.itemId, _helmet.itemId },
        itemEnhancements: new Dictionary<string, int> { { _axe.itemId, 2 }, { _shield.itemId, 1 } }, equipmentLoadouts: sets);
    private static void Near(BigDouble actual, BigDouble expected, string message) =>
        Check(Math.Abs((double)(actual - expected)) <= Math.Max(0.00001, Math.Abs((double)expected) * 0.000001), message);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
