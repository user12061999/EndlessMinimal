using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// A fixed-budget benchmark in the actual scene; records observations rather than asserting a particular random outcome.
[InitializeOnLoad]
public static class EconomyPacingValidation
{
    private const string RunningKey = "BerserkIdle.EconomyPacing.Running";
    private static readonly int[] Stages = { 10, 30, 50 };
    private static HeroController _hero;
    private static StatManager _stats;
    private static StageManager _stage;
    private static int _index, _phase;
    private static float _started, _farmRateSeconds;
    private static BigDouble _farmRate, _offlineRate, _upgradeWait;
    private static int _deaths;
    private static double _deadline;
    private static string _report, _runtimeError;
    static EconomyPacingValidation()
    {
        EditorApplication.update += Update;
        Application.logMessageReceived += (message, trace, type) =>
        {
            if (SessionState.GetBool(RunningKey, false) && (type == LogType.Error || type == LogType.Exception))
                _runtimeError = message + "\n" + trace;
        };
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath);
        var save = new SerializedObject(UnityEngine.Object.FindObjectOfType<SaveSystem>());
        save.FindProperty("_saveFileName").stringValue = "economy_pacing_" + Guid.NewGuid().ToString("N") + ".json";
        save.ApplyModifiedPropertiesWithoutUndo();
        SessionState.SetBool(RunningKey, true);
        EditorApplication.isPlaying = true;
    }
    private static void Update()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        try
        {
            if (_deadline == 0) _deadline = EditorApplication.timeSinceStartup + 180;
            if (EditorApplication.timeSinceStartup > _deadline) throw new Exception("Economy pacing exceeded its time limit.");
            if (_runtimeError != null) throw new Exception(_runtimeError);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount < 8) return;
            if (_phase == 0)
            {
                _hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                _stats = StatManager.Instance;
                _stage = StageManager.Instance;
                Time.timeScale = 20;
                Time.maximumDeltaTime = 0.05f;
                Application.targetFrameRate = 300;
                _report = "stage,atkLevel,hpLevel,farmSeconds,actualFarmGoldPerSecond,offlineGoldPerSecond,secondsToTenPercentAtk,deaths,bossSeconds,bossOutcome\n";
                BeginSample();
            }
            else if (_phase == 1 && Time.time - _started >= 120)
            {
                _farmRateSeconds = Time.time - _started;
                _farmRate = ProgressionMetrics.FarmGoldPerSecond;
                if (_farmRate <= 0) throw new Exception("The benchmark build cannot farm at stage " + Stages[_index]);
                _offlineRate = SaveSystem.Instance.OfflineGoldPerSecond;
                _upgradeWait = _stats.GetMeaningfulAtkUpgradeCost() / _farmRate;
                _deaths = ProgressionMetrics.DeathsThisRun;
                if (_hero.IsDead) return;
                _stage.StartBossFight();
                _started = Time.time;
                _phase = 2;
            }
            else if (_phase == 2 && _stage.State != StageState.BossFight)
            {
                string outcome = ProgressionMetrics.LastBossVictory ? "victory" : ProgressionMetrics.LastBossEndReason;
                _report += $"{Stages[_index]},{_stats.AtkLevel},{_stats.HpLevel},{_farmRateSeconds:F2},{(double)_farmRate:F2},{(double)_offlineRate:F2},{(double)_upgradeWait:F2},{_deaths},{ProgressionMetrics.LastBossSeconds:F2},{outcome}\n";
                _index++;
                if (_index < Stages.Length) BeginSample();
                else
                {
                    string folder = Path.Combine(Directory.GetCurrentDirectory(), "Captures");
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, "economy-live-pacing.csv"), _report);
                    SaveSystem.Instance.DeleteSave();
                    SessionState.SetBool(RunningKey, false);
                    Debug.Log("ECONOMY LIVE PACING\n" + _report);
                    Debug.Log("ECONOMY PACING VALIDATION PASSED: 120 seconds of actual farm combat and a real boss encounter at stages 10, 30 and 50; fixed earned-gold budgets, no catalogue claims, level-one skills and two level-one companions.");
                    EditorApplication.Exit(0);
                }
            }
        }
        catch (Exception ex)
        {
            SessionState.SetBool(RunningKey, false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void BeginSample()
    {
        int stage = Stages[_index];
        _stage.LoadProgress(stage, 0, false);
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, companionLevels: new[] { 1, 1, 0 }, deployedCompanions: 3);
        for (int cleared = 1; cleared < stage; cleared++)
            _stats.AddGold(ExpeditionEconomy.MobGold(cleared) * 25 + ExpeditionEconomy.BossGold(cleared), false);
        BigDouble attackBudget = _stats.Gold * 0.5;
        while (_stats.GetAtkUpgradeCost() <= attackBudget)
        {
            var price = _stats.GetAtkUpgradeCost();
            _stats.PurchaseUpgrades(TrainingStat.Attack); attackBudget -= price;
        }
        _stats.PurchaseUpgrades(TrainingStat.Health, int.MaxValue);
        typeof(HeroController).GetMethod("Respawn", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_hero, null);
        _hero.transform.position = BattleLane.Position(0);
        var skills = SkillManager.Instance;
        for (int slot = 0; slot < SkillManager.MaxSkillSlots; slot++) skills.SetSkill(slot, skills.EquippedSkills[slot]);
        skills.LoadSkillAutoCastPreferences(0);
        skills.SetAutoCast(true);
        ProgressionMetrics.Reset();
        UnityEngine.Random.InitState(1700 + stage);
        _started = Time.time;
        _phase = 1;
    }
}
