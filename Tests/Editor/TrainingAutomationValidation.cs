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

public static class TrainingAutomationValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static HeroController _hero;
    private static SaveSystem _save;
    private static string _path;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var enemies = new GameObject("Auto Training Enemies").AddComponent<EnemyManager>();
            Call(enemies, "Awake");
            _stage = new GameObject("Auto Training Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Auto Training Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Auto Training Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _save = SaveSystem.Instance;
            string filename = "training_automation_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(_save, "_saveFileName", filename);
            _path = Path.Combine(Application.persistentDataPath, filename);
            Reset(1000, 1);
            Check(!_stats.SetTrainingAutomation(TrainingAutomationMode.Balanced)
                && !_stats.SetTrainingAutomation((TrainingAutomationMode)99)
                && !_stats.TickTrainingAutomation(100) && _stats.Gold == 1000,
                "Automation starts off, rejects invalid modes, and cannot unlock before stage five");
            ValidatePurchases();
            ValidatePauses();
            ValidatePersistence();
            _save.DeleteSave();
            Debug.Log($"TRAINING AUTOMATION VALIDATION PASSED: {_assertions} assertions; opt-in modes, stage unlock, reserve, timing, pauses, and persistence.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePurchases()
    {
        Reset(1000);
        Check(_stats.SetTrainingAutomation(TrainingAutomationMode.Balanced), "The player can opt into Balanced at stage five");
        Check(!_stats.TickTrainingAutomation(1.99f) && _stats.AtkLevel == 1 && _stats.HpLevel == 1,
            "Automatic training cannot purchase before its interval");
        var gold = _stats.Gold;
        var cost = _stats.GetAtkUpgradeCost();
        int saves = 0;
        Action saved = () => saves++;
        _save.OnSaveCompleted += saved;
        Check(_stats.TickTrainingAutomation(0.02f) && _stats.AtkLevel == 2 && _stats.HpLevel == 1
            && _stats.Gold == gold - cost && saves == 1, "Balanced trains attack first, charges once, and saves the purchase immediately");
        Check(_stats.TickTrainingAutomation(2) && _stats.AtkLevel == 2 && _stats.HpLevel == 2,
            "Balanced next trains the lower health level");
        Check(_stats.GetGoalProgress(ExpeditionGoal.Training) == 2 && _hero.MaxHp == _stats.TotalHp
            && _hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk,
            "Automatic purchases use real training progression and reach combat stats");
        _save.OnSaveCompleted -= saved;
        int before = _stats.AtkLevel + _stats.HpLevel;
        Check(_stats.TickTrainingAutomation(1000) && _stats.AtkLevel + _stats.HpLevel == before + 1,
            "A long frame cannot spend a backlog of automatic purchases");
        Check(_stats.SetTrainingAutomation(TrainingAutomationMode.Attack) && !_stats.TickTrainingAutomation(1.99f),
            "Changing mode starts a fresh interval");
        int hp = _stats.HpLevel;
        Check(_stats.TickTrainingAutomation(0.02f) && _stats.HpLevel == hp, "ATK mode does not spend on health");
        _stats.SetTrainingAutomation(TrainingAutomationMode.Health);
        int atk = _stats.AtkLevel;
        Check(_stats.TickTrainingAutomation(2) && _stats.AtkLevel == atk, "HP mode does not spend on attack");
        Reset(109);
        _stats.SetTrainingAutomation(TrainingAutomationMode.Attack);
        Check(!_stats.TickTrainingAutomation(2) && _stats.Gold == 109 && _stats.AtkLevel == 1,
            "An automatic purchase cannot spend the 100-gold reserve");
        _stats.AddGold(1, false);
        Check(_stats.TickTrainingAutomation(2) && _stats.Gold == TrainingAutomation.GoldReserve && _stats.AtkLevel == 2,
            "An exact balance can train one level and retain the full reserve");
        Check(!_stats.TickTrainingAutomation(2) && _stats.Gold == 100, "Insufficient gold never creates debt or a partial level");
        _stats.SetTrainingAutomation(TrainingAutomationMode.Off);
        _stats.AddGold(10000, false);
        Check(!_stats.TickTrainingAutomation(100) && _stats.AtkLevel == 2, "Turning automation off stops spending immediately");
        BigDouble enormousPrice = 10 * BigDouble.Pow(1.08, 19999);
        _stats.LoadFromSave(enormousPrice, 300, 20000, 1, 0, null, null);
        _stats.SetTrainingAutomation(TrainingAutomationMode.Attack);
        Check(!_stats.TickTrainingAutomation(2) && _stats.Gold == enormousPrice && _stats.AtkLevel == 20000,
            "The gold reserve cannot disappear through rounding when the price exceeds double range");
        _stats.AddGold(enormousPrice, false);
        Check(_stats.TickTrainingAutomation(2) && _stats.Gold >= TrainingAutomation.GoldReserve,
            "Very large affordable prices still buy one real level while retaining a positive reserve");
    }

    private static void ValidatePauses()
    {
        Reset(1000);
        _stats.SetTrainingAutomation(TrainingAutomationMode.Balanced);
        _stats.TickTrainingAutomation(1);
        _stage.LoadProgress(5, 0, false);
        Set(_stage, "_state", StageState.BossFight);
        Check(!_stats.TickTrainingAutomation(100) && _stats.AtkLevel == 1, "Boss fights suspend automatic spending");
        _stage.LoadProgress(5, 0, false);
        Check(!_stats.TickTrainingAutomation(1) && _stats.TickTrainingAutomation(1), "Returning to farming restarts a full interval");
        _hero.TakeDamage(_hero.MaxHp * 100);
        int levels = _stats.AtkLevel + _stats.HpLevel;
        Check(!_stats.TickTrainingAutomation(100) && _stats.AtkLevel + _stats.HpLevel == levels,
            "Respawning suspends automated purchases");
        Call(_hero, "Respawn");
        _stage.LoadProgress(4, 0, false);
        Check(!_stats.TickTrainingAutomation(100) && !_stats.SetTrainingAutomation(TrainingAutomationMode.Attack)
            && _stats.SetTrainingAutomation(TrainingAutomationMode.Off),
            "A loaded lower stage cannot run automation and can still turn the preference off");
    }

    private static void ValidatePersistence()
    {
        Reset(1000);
        _stats.SetTrainingAutomation(TrainingAutomationMode.Health);
        _save.SaveGame();
        _stats.SetTrainingAutomation(TrainingAutomationMode.Off);
        Check(_save.LoadGame() && _stats.AutomationMode == TrainingAutomationMode.Health,
            "The selected automatic training mode survives a complete reload");
        Check(!_stats.TickTrainingAutomation(1) && _stats.HpLevel == 1,
            "Reloading does not immediately spend a saved partial timer or offline backlog");
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(_path));
        data.trainingAutomationMode = 999;
        File.WriteAllText(_path, JsonUtility.ToJson(data));
        Check(_save.LoadGame() && _stats.AutomationMode == TrainingAutomationMode.Off,
            "Invalid saved modes safely default to Off");
        var json = File.ReadAllText(_path);
        json = System.Text.RegularExpressions.Regex.Replace(json, "\\s*\"trainingAutomationMode\":\\s*\\d+,", "");
        File.WriteAllText(_path, json);
        Check(_save.LoadGame() && _stats.AutomationMode == TrainingAutomationMode.Off,
            "Old saves remain manual until the player explicitly opts in");
    }

    private static void Reset(int gold, int stage = 5)
    {
        _stage.LoadProgress(stage, 0, false);
        _stats.LoadFromSave(gold, 300, 1, 1, 0, null, null);
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
}
