using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AdventureFlowValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static HeroController _hero;
    private static SaveSystem _save;
    private static string _savePath;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Flow Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Flow Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Flow Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Flow Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetDatabase(AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath));
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _save = SaveSystem.Instance;
            string filename = "adventure_flow_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(_save, "_saveFileName", filename);
            _savePath = Path.Combine(Application.persistentDataPath, filename);
            _stats.LoadFromSave(1000000, 300, 1, 1, 0, null, null);
            _stage.LoadProgress(1, 0, false);
            ValidateJourney();
            ValidateRecovery();
            ValidateRetreat();
            ValidatePersistence();
            ValidateSkillPreferences();
            _save.DeleteSave();
            Debug.Log($"ADVENTURE FLOW VALIDATION PASSED: {_assertions} assertions; journey rewards, boss recovery, immediate saves, and legacy migration.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateJourney()
    {
        Check(!AdventurePath.IsValid(-1) && !AdventurePath.IsValid(AdventurePath.Count)
            && AdventurePath.Target(-1) == 0 && AdventurePath.Reward(AdventurePath.Count).Gold == 0,
            "Invalid or completed journey steps have no reward");
        Check(!_stats.CanClaimAdventure && !_stats.TryClaimAdventure(), "An unfinished journey cannot grant currency");
        Check(_stats.PurchaseUpgrades(TrainingStat.Attack, 4) == 4 && _stats.CanClaimAdventure,
            "The first objective follows actual ATK purchases");
        Claim(0);
        Check(!_stats.CanClaimAdventure && !_stats.TryClaimAdventure(), "Repeated claims cannot pay the first objective again");
        Check(_stats.PurchaseUpgrades(TrainingStat.Health, 4) == 4, "HP training advances the next objective");
        Claim(1);
        Check(_stats.TryTrainCompanion(CompanionRole.Ranger), "Recruiting an actual ranger advances the party objective");
        Claim(2);
        for (int i = 0; i < 14; i++) KillMob();
        Check(!_stats.CanClaimAdventure, "The first wave objective does not complete early");
        var cleanup = _enemies.SpawnEnemy(new Vector2(3, BattleLane.GroundY));
        _enemies.ClearEnemies();
        Check(!_stats.CanClaimAdventure && cleanup != null, "Encounter cleanup never advances the journey");
        KillMob();
        Claim(3);
        KillBoss();
        Claim(4);
        var catalogue = _stats.Database.items.Take(5).ToArray();
        foreach (var item in catalogue) _stats.AddOwnedItem(item.itemId);
        Check(AdventurePath.Progress(_stats, 5) == 5, "Collection objective counts unique owned definitions");
        _stats.AddOwnedItem(catalogue[0].itemId, 10);
        Check(AdventurePath.Progress(_stats, 5) == 5, "Duplicate copies cannot masquerade as distinct equipment");
        Claim(5);
        _stats.PurchaseUpgrades(TrainingStat.Attack, 17);
        Claim(6);
        Check(_stats.TryEnhanceItem(catalogue[0].itemId), "A real enhancement advances the equipment objective");
        Claim(7);
        _stage.LoadProgress(3, 0, false);
        Check(_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.DeployedCompanionCount == 2,
            "A second available recruit fills the actual party");
        Claim(8);
        for (int step = 9; step < AdventurePath.FoundationCount; step++)
        {
            while (_stats.GetGoalProgress(ExpeditionGoal.Bosses) < AdventurePath.Target(step)) KillBoss();
            Claim(step);
        }
        Check(_stats.AdventureClaims == 13 && !_stats.CanClaimAdventure
            && AdventurePath.Destination(13) == AdventureDestination.SkillTraining, "Finishing the original path continues into skill mastery without replaying its thirteen rewards");
        var skill = AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_Whirlwind.asset");
        Check(_stats.TryUpgradeSkill(skill) && _stats.TryUpgradeSkill(skill), "Two real skill upgrades reach the signature-skill objective");
        Claim(13);
        Check(_stats.SaveEquipmentLoadout(0) && !_stats.CanClaimAdventure && _stats.SaveEquipmentLoadout(1),
            "Both independently saved equipment sets are required for the preparation objective");
        Claim(14);
        for (int i = 1; i < 5; i++) Check(_stats.TryTrainCompanion(CompanionRole.Ranger), "Ranger training advances its mastery objective");
        Claim(15);
        while (_stats.GetItemEnhancementLevel(catalogue[0].itemId) < 5)
            Check(_stats.TryEnhanceItem(catalogue[0].itemId), "Real enhancements advance the forging objective");
        Claim(16);
        foreach (var item in _stats.Database.items.Take(20)) _stats.AddOwnedItem(item.itemId);
        Claim(17);
        while (_stats.GetGoalProgress(ExpeditionGoal.Training) < AdventurePath.Target(18))
            Check(_stats.PurchaseUpgrades(_stats.AtkLevel <= _stats.HpLevel ? TrainingStat.Attack : TrainingStat.Health) == 1,
                "Actual balanced training purchases advance the extended 150-level objective");
        Claim(18);
        while (_stats.HighestClearedStage < 50) KillBoss();
        Claim(19);
        while (_stats.GetSkillLevel(skill.skillType) < SkillTraining.MaxLevel)
            Check(_stats.TryUpgradeSkill(skill), "A skill can be trained to maximum for the mastery objective");
        Claim(20);
        while (_stats.HighestClearedStage < 100) KillBoss();
        Claim(21);
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        Check(_stats.AdventureClaims == AdventurePath.Count && !_stats.CanClaimAdventure && !_stats.TryClaimAdventure()
            && _stats.Gold == gold && _stats.Diamonds == diamonds, "Completing the full journey closes its reward loop");
        _save.SaveGame();
        Check(_save.LoadGame() && _stats.AdventureClaims == AdventurePath.Count && !_stats.TryClaimAdventure(),
            "Reloading a completed journey cannot replay rewards");
    }

    private static void Claim(int step)
    {
        var reward = AdventurePath.Reward(step);
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        Check(_stats.AdventureClaims == step && _stats.CanClaimAdventure && _stats.TryClaimAdventure()
            && _stats.AdventureClaims == step + 1 && _stats.Gold == gold + reward.Gold
            && _stats.Diamonds == diamonds + reward.Diamonds, "Journey pays exactly its displayed reward once: " + step);
    }

    private static void ValidateRecovery()
    {
        _stats.LoadFromSave(1000000, 300, 5, 5, 0, null, null);
        _stage.LoadProgress(2, 15, true);
        Check(_stage.TryChallengeBoss(), "A real encounter starts for timeout recovery");
        _stage.Tick(31);
        Check(_stage.Recovery.IsActive && _stage.Recovery.reason == "timeout" && !_stage.AutoChallengeBoss
            && _stage.KillsInCurrentWave == 0 && !_stage.Recovery.HasImproved(_stats),
            "A timeout records the defeated build and returns to farming");
        var stored = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_savePath));
        Check(stored.farmMode && stored.bossRecovery.reason == "timeout" && stored.waveKills == 0,
            "Failure immediately saves farm mode, reset wave, and recovery context");
        var baseline = _stage.Recovery.attack;
        _stats.PurchaseUpgrades(TrainingStat.Health, 3);
        Check(!_stage.Recovery.HasImproved(_stats), "A timeout recommends offensive progress rather than unrelated HP training");
        _stats.PurchaseUpgrades(TrainingStat.Attack, 3);
        Check(_stage.Recovery.HasImproved(_stats) && _stats.TotalAtk >= baseline * 1.1,
            "Actual ATK improvement unlocks the resume recommendation");
        _save.SaveGame();
        _stage.LoadProgress(1, 0, true);
        Check(_save.LoadGame() && _stage.Recovery.IsActive && _stage.Recovery.HasImproved(_stats) && !_stage.AutoChallengeBoss,
            "Loading restores the recovery baseline and improved build without automatically retrying");
        _stage.SetAutoChallengeBoss(true);
        Check(!_stage.Recovery.IsActive, "Explicitly resuming Auto Boss clears the recovery recommendation");
        _stage.Tick(0.1f);
        Check(_stage.State == StageState.FarmingMobs, "Resuming still requires the player to complete a new farm wave");
        _stage.LoadProgress(2, 15, true);
        _stage.TryChallengeBoss();
        _hero.TakeDamage(_hero.MaxHp * 100);
        Check(_hero.IsDead && _stage.Recovery.reason == "hero_death" && !_stage.AutoChallengeBoss,
            "Actual hero death records a defensive recovery plan");
        _stats.PurchaseUpgrades(TrainingStat.Attack, 3);
        Check(!_stage.Recovery.HasImproved(_stats), "Attack alone does not complete a survival recommendation");
        _stats.PurchaseUpgrades(TrainingStat.Health, 3);
        Check(_stage.Recovery.HasImproved(_stats), "Actual HP improvement completes the survival recommendation");
        Call(_hero, "Respawn");
        _stage.LoadProgress(2, 15, false, _stage.Recovery);
        Check(_stage.TryChallengeBoss() && !_stage.Recovery.IsActive,
            "Manual boss challenges remain available and clear obsolete recovery state");
        Check(!BossRecoveryState.Create("unknown", 100, 100).IsActive
            && !BossRecoveryState.Create("timeout", 0, 100).IsActive
            && !BossRecoveryState.Create("hero_death", new BigDouble { mantissa = double.NaN }, 100).IsActive,
            "Malformed recovery snapshots cannot create stuck advice");
    }

    private static void ValidatePersistence()
    {
        _stage.LoadProgress(11, 0, false);
        _stats.LoadFromSave(1000, 300, 10, 10, 0, null, null, savedStage: 11, adventureClaims: 5);
        _save.SaveGame();
        _stats.LoadFromSave(1, 0, 1, 1, 0, null, null);
        Check(_save.LoadGame() && _stats.AdventureClaims == 5, "Partially claimed journey survives a full save roundtrip");
        var json = File.ReadAllText(_savePath);
        json = System.Text.RegularExpressions.Regex.Replace(json, "\\s*\"adventureClaims\":\\s*\\d+,", "");
        File.WriteAllText(_savePath, json);
        Check(_save.LoadGame() && _stats.AdventureClaims == 0 && _stats.CanClaimAdventure
            && _stats.AtkLevel == 10 && _stage.CurrentStage == 11,
            "Legacy saves start with unclaimed journey rewards and retain existing progression");
        _stats.LoadFromSave(1000, int.MaxValue - 2, 5, 1, 0, null, null, adventureClaims: -10);
        Check(_stats.TryClaimAdventure() && _stats.Diamonds == int.MaxValue,
            "Negative claimed indices are bounded and journey diamonds saturate safely");
        _stats.LoadFromSave(1000, 300, 5, 1, 0, null, null, adventureClaims: int.MaxValue);
        Check(_stats.AdventureClaims == AdventurePath.Count && !_stats.TryClaimAdventure(),
            "Oversized saved claim counts cannot index beyond the path");
        _stage.LoadProgress(31, 0, false);
        _stats.LoadFromSave(1000, 300, 5, 5, 0, null, null, savedStage: 31, adventureClaims: 13);
        _save.SaveGame();
        Check(_save.LoadGame() && _stats.AdventureClaims == 13 && !_stats.CanClaimAdventure
            && _stats.HighestClearedStage == 30 && AdventurePath.Progress(_stats, 13) == 1,
            "An older completed thirteen-step journey resumes at the first unclaimed mastery objective");
        _stats.LoadFromSave(1000, 300, 5, 5, 0, null, null, goalProgress: new[] { 200, 100, 10, 0 }, adventureClaims: 19);
        Check(!_stats.CanClaimAdventure && AdventurePath.Progress(_stats, 19) == 0,
            "Repeated low-stage boss wins cannot satisfy a first-clear stage fifty objective");
    }

    private static void ValidateRetreat()
    {
        _stage.LoadProgress(3, 0, false);
        Check(!_stage.TryRetreatFromBoss(), "Retreat outside a boss fight has no effect");
        _stage.LoadProgress(3, 15, true);
        _stage.TryChallengeBoss();
        var boss = _stage.CurrentBoss;
        boss.TakeDamage(boss.MaxHp * 0.25, false, Vector2.right);
        int failures = ProgressionMetrics.BossFailures, retreats = ProgressionMetrics.BossRetreats;
        int kills = _stats.GetGoalProgress(ExpeditionGoal.Bosses), diamonds = _stats.Diamonds;
        var gold = _stats.Gold;
        var health = _hero.CurrentHp;
        Check(_stage.TryRetreatFromBoss() && _stage.State == StageState.FarmingMobs && !_stage.AutoChallengeBoss
            && _stage.CurrentStage == 3 && _stage.KillsInCurrentWave == 0 && _stage.CurrentBoss == null,
            "A deliberate retreat returns to the same stage with a fresh farm wave");
        Check(_stats.Gold == gold && _stats.Diamonds == diamonds && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == kills
            && _hero.CurrentHp == health && _enemies.AliveEnemyCount == 0,
            "Retreat grants no boss reward, goal credit, heal, or duplicate enemy");
        Check(ProgressionMetrics.BossFailures == failures && ProgressionMetrics.BossRetreats == retreats + 1
            && !_stage.Recovery.IsActive, "Retreat is tracked separately from a failed battle and does not create defeat guidance");
        Check(!_stage.TryRetreatFromBoss() && !_stage.TryChallengeBoss(), "Repeated input cannot retreat twice or bypass the new wave");
        var stored = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_savePath));
        Check(stored.farmMode && stored.currentStage == 3 && stored.waveKills == 0, "Retreat immediately persists the return to farm");
        _stage.LoadProgress(1, 0, true);
        Check(_save.LoadGame() && _stage.CurrentStage == 3 && !_stage.AutoChallengeBoss && _stage.KillsInCurrentWave == 0,
            "Reloading a deliberate retreat cannot restart the abandoned boss");
    }

    private static void KillMob()
    {
        var enemy = _enemies.SpawnEnemy(new Vector2(3, BattleLane.GroundY));
        Check(enemy != null, "A real enemy is available for journey progress");
        enemy.TakeDamage(enemy.MaxHp * 2, false, Vector2.right);
    }

    private static void ValidateSkillPreferences()
    {
        var skills = new GameObject("Flow Skills").AddComponent<SkillManager>();
        Call(skills, "Awake");
        skills.SetAutoCast(false);
        _save.SaveGame();
        skills.SetAutoCast(true);
        Check(_save.LoadGame() && !skills.AutoCast, "A manual skill preference survives saving and loading");
        skills.SetAutoCast(true);
        _save.SaveGame();
        skills.SetAutoCast(false);
        Check(_save.LoadGame() && skills.AutoCast, "An automatic skill preference survives saving and loading");
        var json = File.ReadAllText(_savePath);
        json = System.Text.RegularExpressions.Regex.Replace(json, "\\s*\"skillAutoCastMode\":\\s*\\d+,", "");
        File.WriteAllText(_savePath, json);
        skills.SetAutoCast(false);
        Check(_save.LoadGame() && skills.AutoCast, "Legacy saves default to automatic skills without remaining stuck in manual mode");
    }

    private static void KillBoss()
    {
        _stage.LoadProgress(_stage.CurrentStage, 15, false);
        Check(_stage.TryChallengeBoss(), "A boss can be challenged for the next milestone");
        _stage.CurrentBoss.TakeDamage(_stage.CurrentBoss.MaxHp * 2, false, Vector2.right);
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
}
