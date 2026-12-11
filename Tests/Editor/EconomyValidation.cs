using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EconomyValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static HeroController _hero;
    private static HeroCombat _combat;
    private static SkillManager _skills;
    private static SaveSystem _save;
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Economy Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Economy Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            Set(_stage, "_bossPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Boss.prefab"));
            _hero = new GameObject("Economy Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _combat = _hero.GetComponent<HeroCombat>();
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Economy Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_combat);
            _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
            _skills = new GameObject("Economy Skills").AddComponent<SkillManager>();
            Call(_skills, "Awake");
            string[] names = { "Whirlwind", "Thunder", "GroundSlam", "BloodRush", "BladeStorm", "BerserkRoar" };
            for (int i = 0; i < names.Length; i++)
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_" + names[i] + ".asset");
                Check(skill != null, "Real skill data is available: " + names[i]);
                _skills.SetSkill(i, skill);
            }
            _save = SaveSystem.Instance;
            Set(_save, "_saveFileName", "economy_" + Guid.NewGuid().ToString("N") + ".json");
            ValidateRewards();
            ValidateBuildEstimate();
            ValidateOffline();
            ValidatePacing();
            _save.DeleteSave();
            Debug.Log($"ECONOMY VALIDATION PASSED: {_assertions} assertions; live mob and boss rewards, bulk training, equipment/party/skill-aware estimates, huge numbers, capped offline rewards, old saves and duplicate prevention, stage 10/30/50 pacing samples.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateRewards()
    {
        var drops = new GameObject("Economy Drops").AddComponent<DropManager>();
        Call(drops, "Awake"); Call(drops, "Start");
        foreach (int stage in new[] { 1, 10, 30, 50 })
        {
            _stage.LoadProgress(stage, 15, false);
            var enemy = _enemies.SpawnEnemy(BattleLane.Position(2));
            var gold = _stats.Gold;
            enemy.TakeDamage(enemy.MaxHp * 100, false, Vector2.zero);
            Near(_stats.Gold - gold, 5 * BigDouble.Pow(1.2, stage - 1), "A real mob pays the stage-scaled reward");
            Check(_stage.TryChallengeBoss(), "A real boss starts for economy validation");
            gold = _stats.Gold;
            var boss = _stage.CurrentBoss;
            boss.TakeDamage(boss.MaxHp * 100, false, Vector2.zero);
            Near(_stats.Gold - gold, ExpeditionEconomy.MobGold(stage) * 20, "A real boss pays twenty base mobs at every milestone");
            gold = _stats.Gold;
            boss.TakeDamage(boss.MaxHp * 100, false, Vector2.zero);
            Check(_stats.Gold == gold, "The same boss cannot pay twice");
        }
        _stats.LoadFromSave(100000, 300, 10, 10, 0, null, null);
        BigDouble individual = 0;
        for (int i = 0; i < 10; i++) individual += 10 * BigDouble.Pow(1.08, 9 + i);
        Near(_stats.GetUpgradeCost(TrainingStat.Attack, 10), individual, "Bulk training follows the new eight-percent price curve");
        BigDouble before = _stats.Gold;
        Check(_stats.PurchaseUpgrades(TrainingStat.Attack, 10) == 10 && _stats.AtkLevel == 20,
            "The new curve buys actual training levels");
        Near(before - _stats.Gold, individual, "The training purchase spends exactly its full batch quote");
    }

    private static BigDouble Estimate() => ExpeditionEconomy.EstimateFarmGoldPerSecond(_stats, _stage.CurrentStage, _skills, _combat);
    private static void ValidateBuildEstimate()
    {
        _stage.LoadProgress(30, 0, false);
        _stats.LoadFromSave(100000, 300, 1, 1, 0, null, null);
        _skills.SetAutoCast(false);
        var baseline = Estimate();
        _skills.SetAutoCast(true);
        Check(Estimate() > baseline, "Automatic skills contribute to the farm estimate");
        baseline = Estimate();
        foreach (int slot in new[] { 0, 1, 2, 3, 4, 5 }) _skills.SetSkillAutoCastEnabled(slot, false);
        Check(Estimate() < baseline, "Reserved manual skills cannot inflate offline income");
        _skills.LoadSkillAutoCastPreferences(0);
        baseline = Estimate();
        _stats.LoadFromSave(100000, 300, 1, 1, 0, null, null, skillLevels: new[] { 10, 10, 10, 10, 10, 10 });
        Check(Estimate() > baseline, "Trained damage skills improve offline earning power");
        baseline = Estimate();
        _stats.LoadFromSave(100000, 300, 1, 1, 0, null, null, companionLevels: new[] { 5, 5, 5 }, deployedCompanions: 3,
            skillLevels: new[] { 10, 10, 10, 10, 10, 10 });
        Check(Estimate() > baseline, "Deployed companions and their synergy improve the estimate");
        var db = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
        var sword = ScriptableObject.CreateInstance<EquipmentDataSO>();
        sword.itemId = "economy_sword"; sword.slot = EquipmentSlot.Weapon; sword.equipAtkBonus = 100; sword.equipHpBonus = 100;
        db.items.Add(sword); _stats.SetDatabase(db);
        baseline = Estimate();
        _stats.AddOwnedItem(sword.itemId); _stats.EquipItem(sword);
        Check(Estimate() > baseline, "Equipped stats improve the estimate without changing ATK training level");
        _stats.LoadFromSave(0, 0, 10000, 10000, 0, null, null);
        var huge = ExpeditionEconomy.EstimateFarmGoldPerSecond(_stats, 10000, _skills, _combat);
        Check(huge > 0 && !double.IsNaN(huge.Mantissa) && !double.IsInfinity(huge.Mantissa),
            "Offline rates retain BigDouble precision beyond double range");
    }

    private static void ValidateOffline()
    {
        _stats.LoadFromSave(1000, 300, 30, 30, 0, null, null);
        _stage.LoadProgress(30, 0, false);
        Set(_save, "_maxAfkHours", 12f);
        _save.AcknowledgeOfflineReward();
        var before = _stats.Gold;
        Call(_save, "CalculateOfflineReward", DateTime.UtcNow.AddSeconds(5).ToString("o"), _stats);
        Call(_save, "CalculateOfflineReward", DateTime.UtcNow.AddSeconds(-5).ToString("o"), _stats);
        Check(_stats.Gold == before && _save.PendingOfflineGold == 0, "Future clocks and short pauses cannot earn offline rewards");
        TimeSpan shownDuration = TimeSpan.Zero;
        Action<TimeSpan, BigDouble> rewarded = (duration, gold) => shownDuration = duration;
        _save.OnOfflineRewardGranted += rewarded;
        Call(_save, "CalculateOfflineReward", DateTime.UtcNow.AddHours(-24).ToString("o"), _stats);
        _save.OnOfflineRewardGranted -= rewarded;
        Near(_save.PendingOfflineGold, Estimate() * 0.6f * 43200, "A day away pays sixty percent of the estimated rate for twelve hours");
        Check(_save.PendingOfflineDuration.TotalHours == 12, "The popup receives the credited duration instead of the uncapped time away");
        Check(shownDuration.TotalHours == 12, "An already subscribed popup also receives the capped reward duration");
        var online = ProgressionMetrics.GoldEarnedThisRun;
        _save.SaveGame();
        string path = Path.Combine(Application.persistentDataPath, (string)typeof(SaveSystem).GetField("_saveFileName", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_save));
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        data.lastSaveTimeUtc = DateTime.UtcNow.AddHours(-1).ToString("o");
        File.WriteAllText(path, JsonUtility.ToJson(data));
        Check(_save.LoadGame(), "An existing save receives the new offline calculation without migration fields");
        before = _stats.Gold;
        Check(_save.LoadGame() && _stats.Gold == before, "Repeated loads cannot collect the same offline interval twice");
        Check(ProgressionMetrics.GoldEarnedThisRun == online, "Offline payouts never inflate online income measurements");
    }

    private static void ValidatePacing()
    {
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
        _skills.LoadSkillAutoCastPreferences(0);
        _skills.SetAutoCast(true);
        string report = "stage,atkLevel,hpLevel,farmGoldPerSecond,offlineGoldPerSecond,secondsToTenPercentAtk,bossGold\n";
        for (int stage = 1; stage <= 50; stage++)
        {
            _stage.LoadProgress(stage, 0, false);
            _stats.AddGold(ExpeditionEconomy.MobGold(stage) * 25 + ExpeditionEconomy.BossGold(stage), false);
            // Spend a comparable share on ATK and HP, using real quotes and purchases.
            BigDouble budget = _stats.Gold * 0.5;
            while (_stats.GetAtkUpgradeCost() <= budget)
            {
                var price = _stats.GetAtkUpgradeCost();
                _stats.PurchaseUpgrades(TrainingStat.Attack); budget -= price;
            }
            _stats.PurchaseUpgrades(TrainingStat.Health, int.MaxValue);
            if (stage != 10 && stage != 30 && stage != 50) continue;
            BigDouble rate = Estimate();
            BigDouble wait = _stats.GetMeaningfulAtkUpgradeCost() / rate;
            Check(rate > 0 && wait > 0 && wait < 180, "A ten-percent ATK improvement remains reachable within three estimated farm minutes at stage " + stage);
            report += $"{stage},{_stats.AtkLevel},{_stats.HpLevel},{(double)rate:F2},{(double)(rate * 0.6f):F2},{(double)wait:F2},{(double)ExpeditionEconomy.BossGold(stage):F2}\n";
        }
        string folder = Path.Combine(Directory.GetCurrentDirectory(), "Captures");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "economy-pacing.csv"), report);
        Debug.Log("ECONOMY PACING\n" + report);
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); _assertions++; }
    private static void Near(BigDouble actual, BigDouble expected, string message) => Check(BigDouble.Abs(actual - expected) <= BigDouble.Max(0.00001, BigDouble.Abs(expected) * 0.00001), message + $" ({actual} / {expected})");
    private static void Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
