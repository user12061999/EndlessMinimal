using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BossLootValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static SaveSystem _save;
    private static string _path;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var enemies = new GameObject("Loot Enemies").AddComponent<EnemyManager>();
            Call(enemies, "Awake");
            enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Loot Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            var hero = new GameObject("Loot Hero").AddComponent<HeroController>();
            Call(hero, "Awake");
            enemies.SetHeroTransform(hero.transform);
            _stats = new GameObject("Loot Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetDatabase(AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath));
            _stats.SetHeroCombat(hero.GetComponent<HeroCombat>());
            Call(_stats, "Start");
            _save = SaveSystem.Instance;
            string filename = "boss_loot_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(_save, "_saveFileName", filename);
            _path = Path.Combine(Application.persistentDataPath, filename);
            ValidateDefinitions();
            KillBoss(1);
            Check(_stats.HighestClearedStage == 1 && _stage.LastVictoryLoot == null && _stats.PendingBossLoot == null,
                "Regular boss victories advance the high-water mark without granting milestone gear");
            int[] stages = { 5, 10, 15, 20, 25, 30, 35 };
            foreach (int stage in stages) ValidateMilestone(stage);
            ValidateFailure();
            ValidatePersistence();
            ValidateDuplicateEnhancement();
            _save.DeleteSave();
            Debug.Log($"BOSS LOOT VALIDATION PASSED: {_assertions} assertions; quality milestones, real victories, no replay rewards, persistence, and legacy saves.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateDefinitions()
    {
        Check(!BossMilestoneLoot.IsMilestone(0) && !BossMilestoneLoot.IsMilestone(-5)
            && !BossMilestoneLoot.IsMilestone(4) && BossMilestoneLoot.IsMilestone(5), "Only positive five-stage boundaries grant equipment");
        Check(BossMilestoneLoot.Quality(5) == Rarity.Rare && BossMilestoneLoot.Quality(10) == Rarity.Epic
            && BossMilestoneLoot.Quality(20) == Rarity.Legendary && BossMilestoneLoot.Quality(30) == Rarity.Mythic,
            "The first four milestone qualities progress from Rare through Mythic");
        Check(BossMilestoneLoot.NextStage(0) == 5 && BossMilestoneLoot.NextStage(5) == 10
            && BossMilestoneLoot.NextStage(int.MaxValue) > int.MaxValue,
            "Next-loot previews remain correct at boundaries and do not overflow late-game stage numbers");
    }

    private static void ValidateMilestone(int stage)
    {
        int copies = _stats.OwnedItems.Values.Sum();
        var equipped = _stats.EquippedItems.ToDictionary(pair => pair.Key, pair => pair.Value);
        KillBoss(stage);
        var item = _stage.LastVictoryLoot;
        Check(item != null && item.rarity == BossMilestoneLoot.Quality(stage)
            && _stats.OwnedItems.Values.Sum() == copies + 1 && _stats.GetOwnedEquipment(item.itemId) == item,
            "A real first-clear milestone grants exactly one item of its advertised quality: " + stage);
        Check(_stats.HighestClearedStage == stage && _stats.PendingBossLoot == item && _stats.PendingBossLootStage == stage,
            "Milestone loot remains available to inspect after combat: " + stage);
        Check(_stats.EquippedItems.Count == equipped.Count && equipped.All(pair => _stats.EquippedItems[pair.Key] == pair.Value),
            "Bonus loot does not silently replace the player's equipped build");
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_path));
        Check(data.highestClearedStage == stage && data.pendingBossLootId == item.itemId && data.pendingBossLootStage == stage,
            "The victory save includes loot ownership, notification and replay protection");
        copies = _stats.OwnedItems.Values.Sum();
        KillBoss(stage);
        Check(_stage.LastVictoryLoot == null && _stats.OwnedItems.Values.Sum() == copies && _stats.PendingBossLoot == item,
            "Replaying an already-cleared milestone cannot duplicate its equipment reward");
    }

    private static void ValidateFailure()
    {
        _stats.AcknowledgeBossLoot();
        int highest = _stats.HighestClearedStage;
        int copies = _stats.OwnedItems.Values.Sum();
        _stage.LoadProgress(40, 15, true);
        _stage.TryChallengeBoss();
        _stage.Tick(31);
        Check(_stats.HighestClearedStage == highest && _stats.OwnedItems.Values.Sum() == copies && _stats.PendingBossLoot == null,
            "A milestone timeout cannot grant loot or mark the milestone cleared");
        _stage.LoadProgress(40, 15, true);
        _stage.TryChallengeBoss();
        _stage.TryRetreatFromBoss();
        Check(_stats.HighestClearedStage == highest && _stats.OwnedItems.Values.Sum() == copies,
            "A deliberate retreat cannot grant milestone equipment");
    }

    private static void ValidatePersistence()
    {
        KillBoss(40);
        string id = _stats.PendingBossLoot.itemId;
        int count = _stats.OwnedItems[id];
        _stats.AcknowledgeBossLoot();
        Check(_save.LoadGame() && _stats.PendingBossLoot != null && _stats.PendingBossLoot.itemId == id
            && _stats.OwnedItems[id] == count && _stats.HighestClearedStage == 40,
            "An unread loot reward survives loading without adding another copy");
        _stats.AcknowledgeBossLoot();
        _save.SaveGame();
        Check(_save.LoadGame() && _stats.PendingBossLoot == null && _stats.OwnedItems[id] == count,
            "Acknowledging loot clears only its notification and persists the owned reward");
        KillBoss(40);
        Check(_stage.LastVictoryLoot == null && _stats.OwnedItems[id] == count,
            "Loading and replaying the saved milestone cannot award it again");
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_path));
        data.highestClearedStage = 0;
        data.pendingBossLootId = "missing-item";
        data.pendingBossLootStage = 999;
        File.WriteAllText(_path, JsonUtility.ToJson(data));
        Check(_save.LoadGame() && _stats.HighestClearedStage == data.currentStage - 1 && _stats.PendingBossLoot == null,
            "Legacy saves derive their cleared stages and ignore invalid pending loot");
        int copies = _stats.OwnedItems.Values.Sum();
        KillBoss(35);
        Check(_stage.LastVictoryLoot == null && _stats.OwnedItems.Values.Sum() == copies,
            "Legacy migration cannot be used to re-claim old milestone equipment");
    }

    private static void KillBoss(int stage)
    {
        _stage.LoadProgress(stage, 15, false);
        Check(_stage.TryChallengeBoss(), "A real boss encounter starts at stage " + stage);
        _stage.CurrentBoss.TakeDamage(_stage.CurrentBoss.MaxHp * 2, false, Vector2.right);
    }

    private static void ValidateDuplicateEnhancement()
    {
        var originalDatabase = _stats.Database;
        var item = originalDatabase.GetItemsByRarity(Rarity.Rare)[0];
        var scratch = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
        scratch.items.Add(item);
        _stats.SetDatabase(scratch);
        _stats.LoadFromSave(1000, 300, 5, 5, 0,
            new Dictionary<string, int> { { item.itemId, 3 } }, new System.Collections.Generic.List<string> { item.itemId },
            itemEnhancements: new Dictionary<string, int> { { item.itemId, 7 } });
        KillBoss(5);
        Check(_stage.LastVictoryLoot == item && _stats.OwnedItems[item.itemId] == 4
            && _stats.GetItemEnhancementLevel(item.itemId) == 7 && _stats.EquippedItems[item.slot] == item,
            "A duplicate milestone item increments ownership without resetting its enhancement or equipped slot");
        _stats.SetDatabase(originalDatabase);
        UnityEngine.Object.DestroyImmediate(scratch);
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
}
