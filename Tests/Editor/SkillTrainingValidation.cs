using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkillTrainingValidation
{
    private static int _assertions;
    private static HeroController _hero;
    private static EnemyManager _enemies;
    private static StageManager _stage;
    private static StatManager _stats;
    private static SkillManager _skills;
    private static readonly SkillDataSO[] Data = new SkillDataSO[SkillManager.MaxSkillSlots];

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Skill Training Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Skill Training Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Skill Training Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Skill Training Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _skills = new GameObject("Skill Training Skills").AddComponent<SkillManager>();
            Call(_skills, "Awake");
            _skills.SetAutoCast(false);
            string[] names = { "Whirlwind", "Thunder", "GroundSlam", "BloodRush", "BladeStorm", "BerserkRoar" };
            for (int i = 0; i < names.Length; i++)
            {
                Data[i] = AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_" + names[i] + ".asset");
                Check(Data[i] != null, "A real skill asset is available: " + names[i]);
                _skills.SetSkill(i, Data[i]);
            }
            var save = SaveSystem.Instance;
            string filename = "skill_training_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(save, "_saveFileName", filename);
            Reset();
            ValidatePurchases();
            ValidateCombat();
            ValidateRushAndInterrupt();
            ValidatePersistence(save, Path.Combine(Application.persistentDataPath, filename));
            save.DeleteSave();
            Debug.Log($"SKILL TRAINING VALIDATION PASSED: {_assertions} assertions; real skill damage, duration, cooldowns, unlocks, price limits, independent levels and save migration.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePurchases()
    {
        Check(_stats.GetSkillLevel((SkillType)(-1)) == 0 && _stats.GetSkillUpgradeCost((SkillType)999) == 0
            && !_stats.TryUpgradeSkill(null), "Invalid or absent skills cannot access levels or spend gold");
        _stage.LoadProgress(1, 0, false);
        var gold = _stats.Gold;
        Check(!_stats.TryUpgradeSkill(Data[4]) && !_stats.TryUpgradeSkill(Data[5]) && _stats.Gold == gold,
            "Advanced skills cannot be trained before their actual unlock stages");
        _stage.LoadProgress(3, 0, false);
        Check(_stats.TryUpgradeSkill(Data[4]) && !_stats.TryUpgradeSkill(Data[5]), "Stage three allows Blade Storm training while Berserk Roar stays locked");
        Reset(149);
        Check(!_stats.CanUpgradeSkill(Data[0]) && !_stats.TryUpgradeSkill(Data[0]) && _stats.Gold == 149
            && _stats.GetSkillLevel(SkillType.Whirlwind) == 1, "Insufficient gold cannot buy a partial skill level");
        _stats.AddGold(1, false);
        Check(_stats.TryUpgradeSkill(Data[0]) && _stats.Gold == 0 && _stats.GetSkillLevel(SkillType.Whirlwind) == 2,
            "An exact balance pays the initial 150 gold once");
        Reset();
        int skillEvents = 0, currencyEvents = 0;
        Action trained = () => skillEvents++;
        Action currency = () => currencyEvents++;
        _stats.OnSkillTrainingChanged += trained;
        _stats.OnCurrenciesChanged += currency;
        int trainingGoal = _stats.GetGoalProgress(ExpeditionGoal.Training);
        var attack = _stats.TotalAtk;
        var hp = _hero.CurrentHp;
        int diamonds = _stats.Diamonds;
        for (int i = 0; i < Data.Length; i++)
        {
            var cost = _stats.GetSkillUpgradeCost(Data[i].skillType);
            gold = _stats.Gold;
            Check(_stats.TryUpgradeSkill(Data[i]) && _stats.Gold == gold - cost && _stats.GetSkillLevel(Data[i].skillType) == 2,
                "Each real skill trains independently and charges its displayed price: " + Data[i].skillName);
            Near(_stats.GetSkillUpgradeCost(Data[i].skillType), cost * 1.8, "The next skill price grows by 80%");
        }
        _stats.OnSkillTrainingChanged -= trained;
        _stats.OnCurrenciesChanged -= currency;
        Check(skillEvents == 6 && currencyEvents == 6 && _stats.Diamonds == diamonds && _stats.TotalAtk == attack
            && _hero.CurrentHp == hp && _stats.GetGoalProgress(ExpeditionGoal.Training) == trainingGoal,
            "Skill purchases publish once without changing hero training, HP, diamonds or flat attack");
        for (int level = 2; level < SkillTraining.MaxLevel; level++)
            Check(_stats.TryUpgradeSkill(Data[0]) && _stats.GetSkillLevel(SkillType.Whirlwind) == level + 1,
                "Every skill training level is reachable: " + (level + 1));
        gold = _stats.Gold;
        Check(!_stats.CanUpgradeSkill(Data[0]) && !_stats.TryUpgradeSkill(Data[0]) && _stats.Gold == gold
            && _stats.GetSkillUpgradeCost(SkillType.Whirlwind) == 0, "Maximum-level skills cannot charge for an ineffective upgrade");
        Near(SkillTraining.DamageMultiplier(10), 1.9, "Level ten provides 190% of the base damage");
        Check(SkillTraining.RushDurationBonus(int.MaxValue) == 4.5f && SkillTraining.DamageMultiplier(-99) == 1,
            "Invalid effect levels stay bounded to the intended range");
    }

    private static void ValidateCombat()
    {
        for (int i = 0; i < Data.Length; i++)
        {
            Reset();
            var skill = Data[i];
            var enemy = Target();
            Check(_skills.TryCastSkill(i), "An untrained skill casts in real combat: " + skill.skillName);
            BigDouble baseDamage = enemy.MaxHp - enemy.CurrentHp;
            Near(baseDamage, _stats.TotalAtk * skill.damageMultiplier, "Level one preserves the original skill damage");
            float cooldown = _skills.GetCooldownRemaining(i);
            float castLock = Get<float>(_skills, "_castLock");
            float rush = Get<float>(_hero, "_rushTimer");
            Check(_stats.TryUpgradeSkill(skill) && _skills.GetCooldownRemaining(i) == cooldown
                && Get<float>(_skills, "_castLock") == castLock && Get<float>(_hero, "_rushTimer") == rush
                && !_skills.TryCastSkill(i), "Upgrading a cooling skill cannot reset its cooldown, cast lock or active buff");
            _skills.Tick(skill.cooldown + 1);
            enemy.InitializeStats(1000000, 1, 0);
            enemy.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            Check(_skills.TryCastSkill(i), "The upgraded skill casts after its real cooldown expires");
            Near(enemy.MaxHp - enemy.CurrentHp, baseDamage * 1.1, "Upgrading increases actual dealt damage by 10% of base");
            Check(skill.damageMultiplier > 0 && _skills.GetCooldownRemaining(i) == skill.cooldown,
                "Training does not mutate shared skill tuning or the configured cooldown");
        }
        Reset();
        _stats.TryUpgradeSkill(Data[0]);
        var target = Target();
        _skills.SetAutoCast(true);
        // One target is enough for this boss encounter; Auto must use the trained damage path too.
        Set(_stage, "_state", StageState.BossFight);
        _skills.Tick(0);
        Near(target.MaxHp - target.CurrentHp, _stats.TotalAtk * Data[0].damageMultiplier * 1.1,
            "Automatic casting uses the same upgraded damage as manual casting");
        _skills.SetAutoCast(false);
    }

    private static void ValidateRushAndInterrupt()
    {
        Reset();
        _stats.TryUpgradeSkill(Data[3]);
        Check(_skills.TryCastSkill(3) && Get<float>(_hero, "_rushTimer") == Data[3].bloodRushDuration + 0.5f,
            "A trained Blood Rush extends the speed boost on its next actual cast");
        Check(Get<float>(_hero, "_rushSpeed") == Data[3].bloodRushSpeedMultiplier,
            "Blood Rush training keeps its original speed multiplier");
        Reset();
        _stats.TryUpgradeSkill(Data[1]);
        _stage.LoadProgress(2, 15, false);
        Check(_stage.TryChallengeBoss(), "A real boss encounter starts for a trained interrupt");
        var boss = _stage.CurrentBoss;
        boss.InitializeStats(1000000, 1, 0);
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        Set(boss, "_heavyAttackCooldown", 0f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp && _skills.TryCastSkill(1) && boss.InterruptCount == 1 && !boss.IsWindingUp,
            "Trained Thunder Strike still interrupts the real Ground Slam warning");
        Near(boss.MaxHp - boss.CurrentHp, _stats.TotalAtk * Data[1].damageMultiplier * 1.1 * 1.35,
            "Trained skill damage composes with the interrupt exposure bonus");
        Check(Mathf.Abs(Get<float>(boss, "_stunTimer") - Data[1].stunDuration * 0.35f) < 0.00001f,
            "Skill training cannot extend the boss stun duration");
    }

    private static void ValidatePersistence(SaveSystem save, string path)
    {
        Reset();
        _stats.TryUpgradeSkill(Data[0]);
        _stats.TryUpgradeSkill(Data[3]);
        save.SaveGame();
        Reset();
        Check(save.LoadGame() && _stats.GetSkillLevel(SkillType.Whirlwind) == 2 && _stats.GetSkillLevel(SkillType.BloodRush) == 2
            && _stats.GetSkillLevel(SkillType.ThunderStrike) == 1, "Reloading restores independent skill levels");
        var copy = _stats.CopySkillLevels();
        copy[0] = 10;
        Check(_stats.GetSkillLevel(SkillType.Whirlwind) == 2, "Save adapters cannot mutate live skill progress");
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        data.skillLevels = new[] { -1, 999, 3 };
        File.WriteAllText(path, JsonUtility.ToJson(data));
        Check(save.LoadGame() && _stats.GetSkillLevel(SkillType.Whirlwind) == 1 && _stats.GetSkillLevel(SkillType.ThunderStrike) == 10
            && _stats.GetSkillLevel(SkillType.GroundSlam) == 3 && _stats.GetSkillLevel(SkillType.BerserkRoar) == 1,
            "Malformed and short saved level arrays are bounded and missing skills default to level one");
        data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        data.skillLevels = null;
        File.WriteAllText(path, JsonUtility.ToJson(data));
        var gold = _stats.Gold;
        Check(save.LoadGame() && Array.TrueForAll(_stats.CopySkillLevels(), level => level == 1) && _stats.Gold == gold,
            "Older saves retain their currencies and gain base-level skills without a charge");
        _stats.TryUpgradeSkill(Data[0]);
        save.SaveGame();
        save.SaveGame();
        File.WriteAllText(path, "broken json");
        Check(save.LoadGame() && _stats.GetSkillLevel(SkillType.Whirlwind) == 2,
            "Backup recovery includes trained skill levels");
        var levels = new[] { 2, 3, 4, 5, 6, 7, 999 };
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, skillLevels: levels);
        levels[0] = 10;
        Check(_stats.GetSkillLevel(SkillType.Whirlwind) == 2 && _stats.CopySkillLevels().Length == 6,
            "Loading copies skill levels and ignores unknown extra skill entries");
    }

    private static EnemyController Target()
    {
        _enemies.ClearEnemies();
        var enemy = _enemies.SpawnEnemy(BattleLane.Position(_hero.transform.position.x + 1));
        enemy.SetEliteAffix(EliteAffix.None);
        enemy.InitializeStats(1000000, 1, 0);
        return enemy;
    }

    private static void Reset(int gold = 100000000)
    {
        _stage.LoadProgress(5, 0, false);
        _stats.LoadFromSave(gold, 300, 1, 1, 0, null, null);
        _skills.SetAutoCast(false);
        Set(_skills, "_castLock", 0f);
        for (int i = 0; i < Data.Length; i++) _skills.SetSkill(i, Data[i]);
        Set(_hero, "_rushTimer", 0f);
        Call(_hero, "ExitBerserk");
    }

    private static void Near(BigDouble actual, BigDouble expected, string message) =>
        Check(Math.Abs((double)(actual - expected)) <= Math.Max(0.00001, Math.Abs((double)expected) * 0.000001), message);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
