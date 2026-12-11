using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkillAutomationValidation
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
            _enemies = new GameObject("Skill Auto Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Skill Auto Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Skill Auto Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Skill Auto Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _skills = new GameObject("Skill Auto Skills").AddComponent<SkillManager>();
            Call(_skills, "Awake");
            string[] names = { "Whirlwind", "Thunder", "GroundSlam", "BloodRush", "BladeStorm", "BerserkRoar" };
            for (int i = 0; i < names.Length; i++)
            {
                Data[i] = AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_" + names[i] + ".asset");
                Check(Data[i] != null, "Real skill tuning is available: " + names[i]);
            }
            var save = SaveSystem.Instance;
            string filename = "skill_auto_validation_" + Guid.NewGuid().ToString("N") + ".json";
            Set(save, "_saveFileName", filename);
            ValidatePreferences();
            ValidateCasting();
            ValidateBossControl();
            ValidateQuickInterrupt();
            ValidatePersistence(save, Path.Combine(Application.persistentDataPath, filename));
            save.DeleteSave();
            Debug.Log($"SKILL AUTOMATION VALIDATION PASSED: {_assertions} assertions; selective Auto, ready/in-range boss interrupts, actual damage and exposure, stale warning rejection, Perfect Dodge, cooldown integrity and save migration/recovery.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePreferences()
    {
        Reset();
        Check(_skills.ManualSkillMask == 0, "New games allow every skill to participate in Auto");
        int events = 0;
        Action changed = () => events++;
        _skills.OnSkillAutoCastChanged += changed;
        Check(!_skills.IsSkillAutoCastEnabled(-1) && !_skills.IsSkillAutoCastEnabled(6)
            && !_skills.SetSkillAutoCastEnabled(-1, false) && !_skills.SetSkillAutoCastEnabled(6, false),
            "Invalid slots cannot read or mutate Auto preferences");
        _skills.SetSkill(0, null);
        Check(!_skills.IsSkillAutoCastEnabled(0) && !_skills.SetSkillAutoCastEnabled(0, false),
            "Empty slots cannot change preferences");
        var invalid = ScriptableObject.CreateInstance<SkillDataSO>();
        invalid.skillType = (SkillType)999;
        _skills.SetSkill(0, invalid);
        Check(!_skills.IsSkillAutoCastEnabled(0) && !_skills.SetSkillAutoCastEnabled(0, false),
            "Invalid skill types cannot become mask bits");
        _skills.SetSkill(0, Data[0]);
        UnityEngine.Object.DestroyImmediate(invalid);
        _stage.LoadProgress(1, 0, false);
        Check(!_skills.SetSkillAutoCastEnabled(4, false) && !_skills.SetSkillAutoCastEnabled(5, false)
            && _skills.ManualSkillMask == 0 && events == 0,
            "Locked skills and rejected input cannot change preferences or publish events");
        _stage.LoadProgress(5, 0, false);
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds, training = _stats.GetGoalProgress(ExpeditionGoal.Training);
        for (int slot = 0; slot < Data.Length; slot++)
        {
            Check(_skills.IsSkillAutoCastEnabled(slot) && _skills.SetSkillAutoCastEnabled(slot, false),
                "Every unlocked skill can be reserved independently: " + slot);
            Check(!_skills.IsSkillAutoCastEnabled(slot) && !_skills.SetSkillAutoCastEnabled(slot, false),
                "Selecting the current mode is a no-op: " + slot);
        }
        Check(events == 6 && _skills.ManualSkillMask == 63 && _stats.Gold == gold && _stats.Diamonds == diamonds
            && _stats.GetGoalProgress(ExpeditionGoal.Training) == training,
            "Each preference publishes once without spending currency or granting training progress");
        _skills.SetAutoCast(false);
        _skills.SetAutoCast(true);
        Check(_skills.ManualSkillMask == 63, "The global Auto switch keeps all six individual preferences");
        _skills.LoadSkillAutoCastPreferences(1 << (int)SkillType.ThunderStrike);
        _skills.SetSkill(0, Data[1]);
        _skills.SetSkill(1, Data[0]);
        Check(!_skills.IsSkillAutoCastEnabled(0) && _skills.IsSkillAutoCastEnabled(1),
            "Preferences follow skill identity when skills move between slots");
        _skills.SetSkill(4, Data[1]);
        Check(!_skills.IsSkillAutoCastEnabled(4) && _skills.SetSkillAutoCastEnabled(4, true)
            && _skills.IsSkillAutoCastEnabled(0), "Two slots with the same skill share one preference");
        _skills.OnSkillAutoCastChanged -= changed;
    }

    private static void ValidateCasting()
    {
        for (int slot = 0; slot < Data.Length; slot++)
        {
            Reset();
            var boss = Boss();
            for (int other = 0; other < Data.Length; other++)
                if (other != slot) _skills.SetSkill(other, null);
            _skills.SetSkillAutoCastEnabled(slot, false);
            if (slot == 1 || slot == 5) BeginWarning(boss);
            var health = boss.CurrentHp;
            _skills.Tick(0.1f);
            Check(_skills.IsSkillReady(slot) && boss.CurrentHp == health && boss.InterruptCount == 0,
                "Auto cannot spend a held skill, including interrupt priority: " + Data[slot].skillName);
            Check(_skills.TryCastSkill(slot) && boss.CurrentHp < health && _skills.GetCooldownRemaining(slot) == Data[slot].cooldown,
                "Manual casting still deals real damage and starts the normal cooldown: " + Data[slot].skillName);
            float cooldown = _skills.GetCooldownRemaining(slot), castLock = Get<float>(_skills, "_castLock");
            float rush = Get<float>(_hero, "_rushTimer");
            _skills.SetSkillAutoCastEnabled(slot, true);
            _skills.SetSkillAutoCastEnabled(slot, false);
            Check(_skills.GetCooldownRemaining(slot) == cooldown && Get<float>(_skills, "_castLock") == castLock
                && Get<float>(_hero, "_rushTimer") == rush && !_skills.TryCastSkill(slot),
                "Toggling modes cannot refresh cooldowns, cast lock or a running Blood Rush");
        }

        Reset();
        var target = Boss();
        _skills.LoadSkillAutoCastPreferences(63);
        var hp = target.CurrentHp;
        _skills.Tick(100);
        Check(target.CurrentHp == hp && AllCooldownsZero(), "Global Auto with all skills held cannot silently cast or begin a cooldown");
        _skills.SetSkillAutoCastEnabled(0, true);
        _skills.SetAutoCast(false);
        _skills.Tick(1);
        Check(target.CurrentHp == hp && AllCooldownsZero(), "Global Auto OFF suppresses even individually enabled skills");
        _skills.SetAutoCast(true);
        _skills.Tick(0);
        Check(target.CurrentHp < hp && _skills.GetCooldownRemaining(0) > 0 && _skills.GetCooldownRemaining(1) == 0,
            "Resuming global Auto casts eligible damage skills without releasing held skills");
        Reset();
        _skills.SetSkillAutoCastEnabled(1, false);
        _hero.TakeDamage(_hero.MaxHp * 100);
        _hero.Tick(4);
        Check(!_hero.IsDead && !_skills.IsSkillAutoCastEnabled(1), "Death and respawn preserve individual preferences");
    }

    private static void ValidateBossControl()
    {
        Reset();
        var boss = Boss();
        _skills.SetSkillAutoCastEnabled(1, false);
        _skills.SetSkillAutoCastEnabled(5, false);
        BeginWarning(boss);
        var hp = boss.CurrentHp;
        _skills.Tick(0);
        Check(boss.IsWindingUp && boss.InterruptCount == 0 && boss.CurrentHp < hp
            && _skills.GetCooldownRemaining(1) == 0 && _skills.GetCooldownRemaining(5) == 0,
            "Damage skills remain automatic while both stuns wait for manual input");
        boss.CentralizedUpdate(boss.WindupRemaining - 0.4f, _hero.transform.position);
        Check(_hero.TryDodge(), "An uninterrupted warning reaches the actual Perfect Dodge window with global Auto enabled");
        _hero.Tick(HeroController.DodgeDuration);
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        _hero.Tick(0.01f);
        Check(_hero.GetComponent<HeroCombat>().IsPerfectCounterattack && boss.InterruptCount == 0 && !boss.LastHeavyAttackHitHero,
            "Selective Auto permits a real perfect backstep and its stronger sword counterattack");

        Reset();
        boss = Boss();
        _skills.SetSkillAutoCastEnabled(1, false);
        BeginWarning(boss);
        _skills.Tick(0);
        Check(boss.InterruptCount == 1 && !boss.IsWindingUp && _skills.GetCooldownRemaining(1) == 0
            && _skills.GetCooldownRemaining(5) > 0, "The other automatic stun still interrupts when only Thunder Strike is held");
        Reset();
        boss = Boss();
        _skills.SetSkillAutoCastEnabled(1, false);
        _skills.SetSkillAutoCastEnabled(5, false);
        BeginWarning(boss);
        Check(_skills.TryCastSkill(1) && boss.InterruptCount == 1 && !boss.IsWindingUp,
            "A held Thunder Strike can still interrupt manually while global Auto stays on");
        Check(_skills.AutoCast && !_skills.IsSkillAutoCastEnabled(1) && !_skills.IsSkillAutoCastEnabled(5),
            "A manual interruption never releases the chosen Auto preferences");
    }

    private static void ValidateQuickInterrupt()
    {
        Reset();
        _skills.SetAutoCast(false);
        Check(_skills.GetReadyBossInterruptSlot() == -1 && !_skills.TryInterruptBoss(1),
            "Farming cannot offer or spend an interrupt without a boss warning");
        var boss = Boss();
        Check(!_skills.CanInterruptBoss(1) && !_skills.TryInterruptBoss(5),
            "A boss outside its windup cannot consume the quick interrupt");
        _skills.SetSkillAutoCastEnabled(1, false);
        _skills.SetSkillAutoCastEnabled(5, false);
        BeginWarning(boss);
        Check(_skills.CanInterruptBoss(1) && _skills.CanInterruptBoss(5) && _skills.GetReadyBossInterruptSlot() == 1,
            "Both ready stuns can be offered regardless of their manual preferences, in stable slot order");
        Check(!_skills.CanInterruptBoss(-1) && !_skills.TryInterruptBoss(6)
            && !_skills.CanInterruptBoss(0) && !_skills.TryInterruptBoss(4),
            "Invalid slots and non-stun skills cannot act as boss interrupts");
        var health = boss.CurrentHp;
        Check(AllCooldownsZero() && boss.InterruptCount == 0 && boss.CurrentHp == health,
            "Inspecting interrupt readiness cannot cast, damage or start cooldowns");
        Set(_skills, "_castLock", 0.2f);
        Check(_skills.GetReadyBossInterruptSlot() == -1 && !_skills.TryInterruptBoss(1) && AllCooldownsZero(),
            "The quick interrupt respects the shared cast lock without spending");
        _skills.Tick(0.2f);
        float distance = Data[1].aoeRadius + 0.2f;
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + distance);
        Check(!_skills.CanInterruptBoss(1) && !_skills.TryInterruptBoss(1) && _skills.GetCooldownRemaining(1) == 0,
            "A ready but out-of-range Thunder Strike cannot spend its cooldown on a distant boss");
        var combat = _hero.GetComponent<HeroCombat>();
        combat.ConfigureStats(_stats.TotalAtk, 0, 1.5f, 2, 1, 0);
        Check(_skills.CanInterruptBoss(1), "Actual equipment AoE bonuses extend the quick interrupt's valid range");
        combat.ConfigureStats(_stats.TotalAtk, 0, 1.5f, 1, 1, 0);
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        int casts = 0;
        Action<int, SkillDataSO> cast = (slot, skill) => casts++;
        _skills.OnSkillCast += cast;
        Check(_skills.TryInterruptBoss(1) && !boss.IsWindingUp && boss.InterruptCount == 1 && casts == 1,
            "The quick interrupt executes one real cast and cancels the actual warning");
        Check(boss.VulnerabilityBonus == 0.35f && boss.VulnerabilityRemaining == 3f
            && Math.Abs((double)((health - boss.CurrentHp) / (_stats.TotalAtk * Data[1].damageMultiplier)) - 1.35) < 0.00001,
            "Quick interruption uses the real skill damage, stun and thirty-five-percent exposure");
        Check(!_skills.TryInterruptBoss(5) && _skills.GetCooldownRemaining(5) == 0 && casts == 1
            && _skills.ManualSkillMask == 34 && !_skills.AutoCast,
            "Repeated input cannot cast the other stun after resolution or alter the saved Auto choices");
        _skills.OnSkillCast -= cast;

        Reset();
        _skills.SetAutoCast(false);
        boss = Boss();
        BeginWarning(boss);
        Get<float[]>(_skills, "_cooldownTimers")[1] = 2f;
        Check(_skills.GetReadyBossInterruptSlot() == 5 && _skills.TryInterruptBoss(5)
            && _skills.GetCooldownRemaining(1) == 2f && _skills.GetCooldownRemaining(5) == Data[5].cooldown,
            "Berserk Roar is the available fallback when Thunder Strike is cooling, preserving the other cooldown");

        Reset();
        boss = Boss();
        BeginWarning(boss);
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + Mathf.Max(Data[1].aoeRadius, Data[5].aoeRadius) + 2);
        var mob = _enemies.SpawnEnemy(BattleLane.Position(_hero.transform.position.x + 1));
        mob.InitializeStats(100000, 1, 0);
        _skills.Tick(0);
        Check(_skills.GetCooldownRemaining(1) == 0 && _skills.GetCooldownRemaining(5) == 0 && boss.InterruptCount == 0
            && _skills.GetCooldownRemaining(0) > 0,
            "Auto cannot waste an interrupt on a nearby mob when the charging boss is out of range; damage rotation continues");

        Reset();
        _skills.SetAutoCast(false);
        boss = Boss();
        BeginWarning(boss);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(_skills.GetReadyBossInterruptSlot() == -1 && !_skills.TryInterruptBoss(1) && AllCooldownsZero(),
            "An already landed impact invalidates quick interruption without a late cooldown charge");
        BeginWarning(boss);
        _stage.TryRetreatFromBoss();
        Check(_skills.GetReadyBossInterruptSlot() == -1 && !_skills.TryInterruptBoss(1),
            "Retreat removes quick interrupt eligibility");
        boss = Boss();
        BeginWarning(boss);
        _hero.TakeDamage(_hero.MaxHp * 100);
        Check(_skills.GetReadyBossInterruptSlot() == -1 && !_skills.TryInterruptBoss(1),
            "Death cannot trigger a quick interrupt");
        _hero.Tick(4);
    }

    private static void ValidatePersistence(SaveSystem save, string path)
    {
        Reset();
        _skills.SetSkillAutoCastEnabled(1, false);
        _skills.SetSkillAutoCastEnabled(5, false);
        _skills.SetAutoCast(false);
        save.SaveGame();
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        Check(data.manualSkillMask == 34 && data.skillAutoCastMode == 1, "Saving records individual preferences separately from global Auto");
        _skills.LoadSkillAutoCastPreferences(0);
        _skills.SetAutoCast(true);
        Check(save.LoadGame() && !_skills.AutoCast && _skills.ManualSkillMask == 34,
            "Reload restores both master mode and individual choices");
        _skills.SetAutoCast(true);
        save.SaveGame();
        _skills.LoadSkillAutoCastPreferences(0);
        Check(save.LoadGame() && _skills.AutoCast && _skills.ManualSkillMask == 34,
            "Auto-enabled saves retain held stuns across repeated loads");
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        foreach (int mask in new[] { -1, int.MinValue, 1 << 20, (1 << 20) | 2, 63, int.MaxValue })
        {
            data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
            data.manualSkillMask = mask;
            File.WriteAllText(path, JsonUtility.ToJson(data));
            Check(save.LoadGame() && _skills.ManualSkillMask == (mask < 0 ? 0 : mask & 63)
                && _stats.Gold == gold && _stats.Diamonds == diamonds,
                "Malformed saved masks default negative values and discard unknown bits without charging currency: " + mask);
        }
        string legacy = Regex.Replace(File.ReadAllText(path), "\\s*\"manualSkillMask\":\\s*\\d+,", "");
        File.WriteAllText(path, legacy);
        Check(save.LoadGame() && _skills.ManualSkillMask == 0 && _skills.AutoCast,
            "Older saves without individual preferences preserve the previous automatic behavior");
        _skills.SetSkillAutoCastEnabled(1, false);
        save.SaveGame();
        save.SaveGame();
        File.WriteAllText(path, "broken json");
        Check(save.LoadGame() && _skills.ManualSkillMask == 2,
            "Corrupted-save backup recovery includes manual skill preferences");
    }

    private static void Reset()
    {
        _stage.LoadProgress(5, 0, false);
        _stats.LoadFromSave(100000, 300, 1, 1, 0, null, null);
        _skills.LoadSkillAutoCastPreferences(0);
        _skills.SetAutoCast(true);
        Set(_skills, "_castLock", 0f);
        Set(_skills, "_nextAutoSlot", 0);
        for (int i = 0; i < Data.Length; i++) _skills.SetSkill(i, Data[i]);
        _hero.ConfigureVitals(10000, 0, 1);
        _hero.Heal(_hero.MaxHp);
        Set(_hero, "_dodgeCooldown", 0f);
        Set(_hero, "_protectionTimer", 0f);
        Set(_hero, "_rushTimer", 0f);
        Call(_hero, "CancelDodge");
        Call(_hero, "ExitBerserk");
    }

    private static EnemyController Boss()
    {
        _stage.LoadProgress(5, 15, false);
        Check(_stage.TryChallengeBoss(), "A real boss encounter starts");
        var boss = _stage.CurrentBoss;
        boss.InitializeStats(1000000, 10, 0);
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        return boss;
    }

    private static void BeginWarning(EnemyController boss)
    {
        Set(boss, "_heavyAttackCooldown", 0f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "A real Ground Slam warning locks onto the leader");
    }

    private static bool AllCooldownsZero()
    {
        for (int i = 0; i < Data.Length; i++) if (_skills.GetCooldownRemaining(i) != 0) return false;
        return true;
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
