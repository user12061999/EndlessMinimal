using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GoalsValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static SaveSystem _save;
    private static string _savePath;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Goals Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Goals Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            var hero = new GameObject("Goals Hero").AddComponent<HeroController>();
            Call(hero, "Awake");
            _enemies.SetHeroTransform(hero.transform);
            _stats = new GameObject("Goals Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(hero.GetComponent<HeroCombat>());
            _stats.LoadFromSave(5000, 300, 1, 1, 0, null, null);
            _stage.LoadProgress(1, 0, false);
            _save = SaveSystem.Instance;
            string filename = "goals_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(_save, "_saveFileName", filename);
            _savePath = Path.Combine(Application.persistentDataPath, filename);

            ValidateDefinitions();
            Check(_stats.ClaimableGoalCount == 0 && !_stats.TryClaimGoal((ExpeditionGoal)(-1))
                && !_stats.TryClaimGoal((ExpeditionGoal)100), "Fresh and invalid goals cannot grant rewards");
            var gold = _stats.Gold;
            int diamonds = _stats.Diamonds;
            Check(!_stats.TryClaimGoal(ExpeditionGoal.Enemies) && _stats.Gold == gold && _stats.Diamonds == diamonds,
                "An unfinished goal leaves currencies unchanged");

            for (int i = 0; i < 9; i++) DefeatEnemy();
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 9 && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == 0,
                "Normal combat deaths count enemies without awarding a boss victory");
            _stage.LoadProgress(1, 15, false);
            Check(_stage.TryChallengeBoss(), "An actual boss encounter starts for goal validation");
            var boss = _stage.CurrentBoss;
            boss.TakeDamage(boss.MaxHp * 2, false, Vector2.right);
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 10 && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == 1,
                "Boss deaths advance both applicable goal counters exactly once");
            boss.TakeDamage(100000, false, Vector2.right);
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 10 && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == 1,
                "Repeated damage to a dead target does not count another defeat");
            var victorySave = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_savePath));
            Check(victorySave.goalProgress[(int)ExpeditionGoal.Bosses] == 1,
                "The boss victory autosave includes its goal progress");

            _stage.LoadProgress(3, 15, false);
            for (int i = 0; i < 7; i++) DefeatEnemy();
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 17 && _stats.GetGoalProgress(ExpeditionGoal.Elites) == 1
                && _stage.KillsInCurrentWave == 15,
                "Continued farming at a full wave still counts enemies and the actual seventh-spawn elite");
            var live = _enemies.SpawnEnemy(new Vector2(3, BattleLane.GroundY));
            Check(live != null, "A living enemy is available for cleanup validation");
            _enemies.ClearEnemies();
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 17,
                "Clearing living enemies on encounter changes never grants goal credit");

            Check(_stats.PurchaseUpgrades(TrainingStat.Attack, 10) == 10
                && _stats.PurchaseUpgrades(TrainingStat.Health, 5) == 5
                && _stats.GetGoalProgress(ExpeditionGoal.Training) == 15,
                "Bulk purchases count the levels actually bought across training stats");
            Check(_stats.PurchaseUpgrades(TrainingStat.Attack, 0) == 0
                && _stats.GetGoalProgress(ExpeditionGoal.Training) == 15,
                "Ineffective training does not advance goals");
            Check(_stats.ClaimableGoalCount == ExpeditionGoals.Count, "All four first-tier rewards are available after their milestones");
            gold = _stats.Gold;
            diamonds = _stats.Diamonds;
            for (int i = 0; i < ExpeditionGoals.Count; i++)
            {
                var goal = (ExpeditionGoal)i;
                GoalReward reward = ExpeditionGoals.Reward(goal, 0);
                gold += reward.Gold;
                diamonds += reward.Diamonds;
                Check(_stats.TryClaimGoal(goal) && _stats.GetClaimedGoalTiers(goal) == 1,
                    "Claiming advances exactly one tier: " + goal);
                Check(!_stats.TryClaimGoal(goal), "A second claim cannot repeat the same reward: " + goal);
            }
            Check(_stats.Gold == gold && _stats.Diamonds == diamonds && _stats.ClaimableGoalCount == 0,
                "Claimed rewards match the advertised gold and diamonds exactly");
            Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 17,
                "Claiming preserves cumulative progress toward the next milestone");

            ValidatePersistence();
            ValidateBounds();
            _save.DeleteSave();
            Debug.Log($"GOALS VALIDATION PASSED: {_assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateDefinitions()
    {
        for (int i = 0; i < ExpeditionGoals.Count; i++)
        {
            var goal = (ExpeditionGoal)i;
            int previous = 0;
            for (int tier = 0; tier < ExpeditionGoals.TierCount; tier++)
            {
                GoalReward reward = ExpeditionGoals.Reward(goal, tier);
                int target = ExpeditionGoals.Target(goal, tier);
                Check(target > previous && reward.Gold > 0 && reward.Diamonds > 0,
                    "Each successive goal tier has a larger target and positive rewards: " + goal + " / " + tier);
                previous = target;
            }
        }
        Check(ExpeditionGoals.Target((ExpeditionGoal)100, 0) == 0
            && ExpeditionGoals.Target(ExpeditionGoal.Enemies, -1) == 0
            && ExpeditionGoals.Reward(ExpeditionGoal.Enemies, ExpeditionGoals.TierCount).Gold == 0,
            "Invalid or completed tier definitions have no reward");
    }

    private static void ValidatePersistence()
    {
        _save.SaveGame();
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        _stats.LoadFromSave(1, 1, 1, 1, 0, null, null);
        Check(_save.LoadGame() && _stats.Gold == gold && _stats.Diamonds == diamonds
            && _stats.GetGoalProgress(ExpeditionGoal.Enemies) == 17 && _stats.GetGoalProgress(ExpeditionGoal.Training) == 15,
            "Save roundtrip restores progress and awarded currencies together");
        for (int i = 0; i < ExpeditionGoals.Count; i++)
            Check(_stats.GetClaimedGoalTiers((ExpeditionGoal)i) == 1 && !_stats.TryClaimGoal((ExpeditionGoal)i),
                "Reloading cannot repeat an already claimed reward: " + (ExpeditionGoal)i);
        int[] snapshot = _stats.CopyGoalProgress();
        snapshot[0] = int.MaxValue;
        Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 17, "Save snapshots cannot mutate live goal counters");

        var legacy = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_savePath));
        legacy.goalProgress = null;
        legacy.claimedGoalTiers = null;
        File.WriteAllText(_savePath, JsonUtility.ToJson(legacy));
        Check(_save.LoadGame() && _stats.GetGoalProgress(ExpeditionGoal.Training) == 15
            && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == 2
            && _stats.GetGoalProgress(ExpeditionGoal.Enemies) == 0 && _stats.GetGoalProgress(ExpeditionGoal.Elites) == 0,
            "Older saves credit existing training and cleared stages without inventing defeat history");
        Check(_stats.TryClaimGoal(ExpeditionGoal.Bosses), "Legacy progress can claim its newly introduced milestone");
        _save.SaveGame();
        Check(_save.LoadGame() && !_stats.TryClaimGoal(ExpeditionGoal.Bosses),
            "A migrated legacy save retains its claimed reward on subsequent loads");
    }

    private static void ValidateBounds()
    {
        _stats.LoadFromSave(1000, int.MaxValue, 1, 1, 0, null, null,
            goalProgress: new[] { int.MaxValue, int.MaxValue, 0, 0 });
        _stats.RecordEnemyDefeat(true, true);
        Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == int.MaxValue
            && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == int.MaxValue
            && _stats.GetGoalProgress(ExpeditionGoal.Elites) == 0,
            "Counters saturate without overflow and bosses do not count as elites");
        _stats.RecordEnemyDefeat(false, true);
        Check(_stats.TryClaimGoal(ExpeditionGoal.Elites) && _stats.Diamonds == int.MaxValue,
            "A reward at the diamond cap cannot wrap currency negative");
        for (int tier = 0; tier < ExpeditionGoals.TierCount; tier++)
            Check(_stats.TryClaimGoal(ExpeditionGoal.Enemies), "Completed history unlocks each successive tier once: " + tier);
        Check(!_stats.TryClaimGoal(ExpeditionGoal.Enemies)
            && _stats.GetClaimedGoalTiers(ExpeditionGoal.Enemies) == ExpeditionGoals.TierCount,
            "The final goal tier stays complete and cannot generate further rewards");
        _stats.LoadFromSave(0, 0, 1, 1, 0, null, null,
            goalProgress: new[] { -5 }, claimedGoalTiers: new[] { int.MaxValue, -1 });
        Check(_stats.GetGoalProgress(ExpeditionGoal.Enemies) == 0
            && _stats.GetClaimedGoalTiers(ExpeditionGoal.Enemies) == ExpeditionGoals.TierCount
            && _stats.GetClaimedGoalTiers(ExpeditionGoal.Bosses) == 0,
            "Short or invalid saved arrays are bounded safely");
        Check(_stats.PurchaseUpgrades(TrainingStat.Attack, 10) == 0
            && _stats.GetGoalProgress(ExpeditionGoal.Training) == 0,
            "Unaffordable training cannot create milestone progress");
    }

    private static void DefeatEnemy()
    {
        var enemy = _enemies.SpawnEnemy(new Vector2(3, BattleLane.GroundY));
        if (enemy == null) throw new Exception("A goal validation enemy could not spawn.");
        enemy.TakeDamage(enemy.MaxHp * 2, false, Vector2.right);
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
