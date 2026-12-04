using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PartyValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static HeroController _hero;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Party Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _stage = new GameObject("Party Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Party Leader").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Party Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _stats.SetDatabase(AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath));
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab");
            _enemies.SetEnemyPrefab(enemyPrefab);
            _stage.LoadProgress(1, 0, false);
            _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
            BigDouble gold = _stats.Gold;
            Check(!_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.Gold == gold, "Stage locks never consume recruitment gold");
            Check(_stats.TryTrainCompanion(CompanionRole.Ranger) && _stats.Gold == gold - 100
                && _stats.GetCompanionLevel(CompanionRole.Ranger) == 1 && _stats.IsCompanionDeployed(CompanionRole.Ranger),
                "The first recruitment charges once and joins the formation");
            gold = _stats.Gold;
            Check(_stats.TryTrainCompanion(CompanionRole.Ranger) && _stats.Gold == gold - 135
                && _stats.GetCompanionLevel(CompanionRole.Ranger) == 2, "Training increases the level at its displayed price");
            Check(!_stats.TryTrainCompanion((CompanionRole)100), "Invalid role input cannot purchase a companion");
            _stage.LoadProgress(5, 0, false);
            _stats.AddGold(20000, false);
            Check(_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.TryTrainCompanion(CompanionRole.Priest),
                "Advanced companions can be recruited at their stage");
            Check(_stats.DeployedCompanionCount == 2 && !_stats.IsCompanionDeployed(CompanionRole.Priest)
                && !_stats.SetCompanionDeployed(CompanionRole.Priest, true), "A third recruit waits on the bench when both support slots are full");
            Check(_stats.SetCompanionDeployed(CompanionRole.Mage, false) && _stats.SetCompanionDeployed(CompanionRole.Priest, true),
                "A benched recruit can replace a resting companion");

            var party = _hero.gameObject.AddComponent<PartyManager>();
            party.Initialize(_hero, _stats);
            Check(party.GetCompanion(CompanionRole.Ranger) != null && party.GetCompanion(CompanionRole.Priest) != null,
                "Deployed companions have actual animated actors");
            SetDeployment(CompanionRole.Ranger);
            var target = Spawn(2);
            BigDouble health = target.CurrentHp;
            party.Tick(0.01f);
            Check(party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight && target.CurrentHp == health,
                "The ranger launches a visible shot before its damage arrives");
            party.Tick(0.3f);
            Near(health - target.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Ranger, 2),
                "The ranger's hit uses actual leader stats and its trained level");
            _stats.PurchaseUpgrades(TrainingStat.Attack, 1);
            health = target.CurrentHp;
            party.Tick(1.3f);
            party.Tick(0.3f);
            Near(health - target.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Ranger, 2),
                "Leader attack upgrades immediately improve companion damage");

            party.Tick(1.3f);
            Check(party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight, "A follow-up shot is pending");
            _enemies.ClearEnemies();
            var recycled = Spawn(2);
            for (int i = 0; i < 30 && recycled != target; i++) recycled = Spawn(2);
            Check(recycled == target, "The pool reuses the original target for the regression scenario");
            health = recycled.CurrentHp;
            party.Tick(0.3f);
            Check(recycled.CurrentHp == health && !party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight,
                "A shot from an earlier spawn cannot damage a recycled target");

            _enemies.ClearEnemies();
            SetDeployment(CompanionRole.Mage);
            var front = Spawn(2);
            var nearby = Spawn(3);
            var distant = Spawn(5);
            health = front.CurrentHp;
            party.Tick(0.01f);
            party.Tick(0.3f);
            Near(health - front.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Mage, 1), "Mage projectile damages its primary target");
            Near(health - nearby.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Mage, 1), "Mage splash also damages nearby enemies");
            Check(distant.CurrentHp == health, "Mage splash cannot reach enemies beyond its radius");

            SetDeployment(CompanionRole.Priest);
            _hero.TakeDamage(100);
            health = _hero.CurrentHp;
            party.Tick(0.01f);
            Near(_hero.CurrentHp - health, _hero.MaxHp * 0.04f, "Priest heals the wounded leader by the advertised fraction");
            health = _hero.CurrentHp;
            party.Tick(1f);
            Check(_hero.CurrentHp == health, "Priest cooldown prevents healing every frame");
            _stats.SetCompanionDeployed(CompanionRole.Priest, false);
            _stats.SetCompanionDeployed(CompanionRole.Priest, true);
            party.Tick(0.01f);
            Check(_hero.CurrentHp == health, "Resting and redeploying cannot reset a heal cooldown");
            _hero.TakeDamage(_hero.MaxHp * 100);
            int actions = party.GetCompanion(CompanionRole.Priest).ActionsExecuted;
            party.Tick(10f);
            Check(_hero.IsDead && party.GetCompanion(CompanionRole.Priest).ActionsExecuted == actions,
                "Companions stop acting while the leader is dead");

            ValidatePersistence();
            Debug.Log($"PARTY VALIDATION PASSED: {_assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePersistence()
    {
        var save = SaveSystem.Instance;
        string filename = "party_validation_" + Guid.NewGuid().ToString("N") + ".json";
        Set(save, "_saveFileName", filename);
        save.SaveGame();
        _stats.LoadFromSave(1, 1, 1, 1, 0, null, null);
        Check(save.LoadGame() && _stats.GetCompanionLevel(CompanionRole.Ranger) == 2
            && _stats.GetCompanionLevel(CompanionRole.Priest) == 1 && _stats.IsCompanionDeployed(CompanionRole.Priest)
            && !_stats.IsCompanionDeployed(CompanionRole.Mage), "Save roundtrip retains trained levels and the chosen bench");
        string path = Path.Combine(Application.persistentDataPath, filename);
        var legacy = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        legacy.companionLevels = null;
        legacy.deployedCompanions = 0;
        File.WriteAllText(path, JsonUtility.ToJson(legacy));
        Check(save.LoadGame() && _stats.GetCompanionLevel(CompanionRole.Ranger) == 0 && _stats.DeployedCompanionCount == 0,
            "Legacy saves without companions load an empty support formation");
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, 0, CombatStance.Balanced, new[] { 10000, -1, 5 }, 127);
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == Companions.MaxLevel && _stats.GetCompanionLevel(CompanionRole.Mage) == 0
            && _stats.DeployedCompanionMask == 5, "Invalid saved levels and deployment bits are sanitized");
        Check(!_stats.TryTrainCompanion(CompanionRole.Ranger), "Maximum-level companions cannot charge for ineffective training");
        save.DeleteSave();
    }

    private static EnemyController Spawn(float x)
    {
        var enemy = _enemies.SpawnEnemy(new Vector2(x, BattleLane.GroundY));
        enemy.InitializeStats(10000, 1, 0);
        return enemy;
    }

    private static void SetDeployment(CompanionRole selected)
    {
        for (int i = 0; i < Companions.Count; i++)
            if ((CompanionRole)i != selected) _stats.SetCompanionDeployed((CompanionRole)i, false);
        _stats.SetCompanionDeployed(selected, true);
    }
    private static void Near(BigDouble actual, BigDouble expected, string message) => Check(Math.Abs((double)(actual - expected)) < 0.001, message);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
