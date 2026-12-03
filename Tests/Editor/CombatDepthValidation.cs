using System;
using System.Collections.Generic;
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

// Copy into Assets/Editor of an isolated project with its own productName.
public static class CombatDepthValidation
{
    private static int _assertions;
    private static HeroController _hero;
    private static HeroCombat _combat;
    private static EnemyManager _enemies;
    private static StageManager _stage;
    private static StatManager _stats;
    private static SkillManager _skills;
    private static SaveSystem _save;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Validation Enemies").AddComponent<EnemyManager>();
            _stage = new GameObject("Validation Stage").AddComponent<StageManager>();
            _stage.EnsureSubscribed();
            _hero = new GameObject("Validation Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _combat = _hero.GetComponent<HeroCombat>();
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Validation Stats").AddComponent<StatManager>();
            _stats.SetHeroCombat(_combat);
            _stats.SetDatabase(ScriptableObject.CreateInstance<EquipmentDatabaseSO>());
            _stats.RecalculateStats();
            _skills = new GameObject("Validation Skills").AddComponent<SkillManager>();
            Call(_skills, "Awake");
            _skills.SetAutoCast(false);
            _save = SaveSystem.Instance;
            Set(_save, "_saveFileName", "combat_depth_" + Guid.NewGuid().ToString("N") + ".json");
            var prefab = new GameObject("Validation Enemy");
            prefab.AddComponent<EnemyController>();
            _enemies.SetEnemyPrefab(prefab);
            Set(_stage, "_bossPrefab", prefab);

            ValidateStances();
            ValidateCombo();
            ValidateBossAttacks();
            ValidateAutomaticInterrupts();
            ValidateElites();
            ValidatePersistence();
            _save.DeleteSave();
            Debug.Log($"COMBAT DEPTH VALIDATION PASSED: {_assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateStances()
    {
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
        BigDouble attack = _stats.TotalAtk;
        BigDouble health = _stats.TotalHp;
        _hero.TakeDamage(health * 0.5);
        double ratio = (double)(_hero.CurrentHp / _hero.MaxHp);
        Check(_stats.TrySetCombatStance(CombatStance.Assault), "Assault can be selected");
        Near(_stats.TotalAtk, attack * 1.25, "Assault increases attack");
        Near(_stats.TotalHp, health * 0.9, "Assault trades away health");
        Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Switching preserves the health ratio");
        Check(!_stats.TrySetCombatStance(CombatStance.Guardian), "Stance cooldown cannot be bypassed");
        _stats.TickStanceCooldown(-10);
        Check(_stats.StanceSwitchRemaining == CombatStances.SwitchCooldown, "Negative time cannot bypass the cooldown");
        _stats.TickStanceCooldown(6);
        Check(_stats.TrySetCombatStance(CombatStance.Guardian), "Guardian becomes available after cooldown");
        Near(_stats.TotalAtk, attack * 0.85, "Guardian reduces attack");
        Near(_stats.TotalHp, health * 1.25, "Guardian improves health");
        _hero.Heal(_hero.MaxHp);
        BigDouble before = _hero.CurrentHp;
        _hero.TakeDamage(100);
        Near(before - _hero.CurrentHp, 88, "Guardian actually mitigates damage");
        _stats.TickStanceCooldown(6);
        Check(_stats.TrySetCombatStance(CombatStance.Fury), "Fury can be selected");
        Call(_hero, "ExitBerserk");
        _hero.AddRage(10);
        Near(_hero.RagePercent, 0.15, "Fury increases actual rage gain");
        _stats.TickStanceCooldown(6);
        Check(!_stats.TrySetCombatStance(CombatStance.Fury) && !_stats.TrySetCombatStance((CombatStance)999),
            "Same or invalid stances have no effect");
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, 0, (CombatStance)999);
        Check(_stats.SelectedStance == CombatStance.Balanced, "Unknown saved stances fall back to Balanced");
        Call(_hero, "ExitBerserk");
        _hero.Heal(_hero.MaxHp);
    }

    private static void ValidateCombo()
    {
        _stage.LoadProgress(1, 0, false);
        _combat.ConfigureStats(10, 0, 2, 1, 1, 0);
        var front = _enemies.SpawnEnemy(Vector2.right);
        front.InitializeStats(100000, 1, 0);
        for (int i = 1; i <= 3; i++)
        {
            front.transform.position = Vector2.right;
            BigDouble before = front.CurrentHp;
            Check(_combat.ExecuteCleave(Vector2.right, false, 0, out _) == 1, "Basic swing hits its target");
            Near(before - front.CurrentHp, 10, "Basic swing uses normal damage");
            Check(_combat.ComboHits == i, "Combo counts swings rather than targets");
        }
        var rear = _enemies.SpawnEnemy(Vector2.left);
        rear.InitializeStats(100000, 1, 0);
        front.transform.position = Vector2.right;
        BigDouble frontHp = front.CurrentHp;
        BigDouble rearHp = rear.CurrentHp;
        Check(_combat.ExecuteCleave(Vector2.right, false, 0, out _) == 2, "Fourth swing reaches behind the hero");
        Near(frontHp - front.CurrentHp, 22, "Finisher deals 2.2 times damage");
        Near(rearHp - rear.CurrentHp, 22, "Finisher uses the same multiplier on rear targets");
        Check(_combat.ComboHits == 0 && _combat.ShowingFinisher, "Finisher consumes the combo and shows feedback");
        Near(front.VulnerabilityBonus, 0.2, "Finisher exposes surviving targets");
        Near(_combat.DealDamage(front, 100, false, Vector2.zero), 120, "Skills can exploit the vulnerability window");
        front.CentralizedUpdate(3.1f, _hero.transform.position);
        Near(front.VulnerabilityBonus, 0, "Exposure expires");
        front.transform.position = Vector2.right;
        _combat.ExecuteCleave(Vector2.right, false, 0, out _);
        _combat.TickCooldown(2.6f);
        Check(_combat.ComboHits == 0 && !_combat.ShowingFinisher, "Idle time breaks the chain");
        _enemies.ClearEnemies();
        Check(_combat.ExecuteCleave(Vector2.right, false, 0, out _) == 0 && _combat.ComboHits == 0,
            "Empty swings cannot build a finisher");
        front = _enemies.SpawnEnemy(Vector2.right);
        front.InitializeStats(100000, 1, 0);
        _combat.ExecuteCleave(Vector2.right, false, 0, out _);
        Check(_combat.ComboHits == 1, "A fresh chain begins after a miss");
        Set(_hero, "_protectionTimer", 0f);
        _hero.TakeDamage(_hero.MaxHp * 100);
        Check(_hero.IsDead && _combat.ComboHits == 0, "Death clears the combo");
        Check(_combat.ExecuteCleave(Vector2.right, false, 0, out _) == 0, "A dead hero cannot advance combos");
        Call(_hero, "Respawn");
        Set(_hero, "_protectionTimer", 0f);
    }

    private static void ValidateBossAttacks()
    {
        var boss = StartBoss(2);
        Check(boss.BossAbilityEnabled, "Heavy attacks unlock from stage two");
        Vector2 firstStrikeTarget = _hero.transform.position;
        BeginHeavyAttack(boss);
        Check(Vector2.Distance(boss.HeavyAttackCenter, firstStrikeTarget) < 0.001f,
            "Boss locks the hero's position as the attack starts charging");
        BigDouble before = _hero.CurrentHp;
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        Check(boss.IsWindingUp && _hero.CurrentHp == before, "Windup gives a real reaction window without damage");
        boss.Stun(0);
        Check(boss.IsWindingUp && boss.InterruptCount == 0, "Zero duration stun cannot interrupt");
        boss.Stun(2);
        Check(!boss.IsWindingUp && boss.InterruptCount == 1, "Stun cancels a pending heavy attack");
        Near(boss.VulnerabilityBonus, 0.35, "Interrupt opens a stronger damage window");
        Near(_combat.DealDamage(boss, 100, false, Vector2.zero), 135, "Interrupt bonus affects real combat damage");
        boss.Expose(0.2f, 10);
        Near(boss.VulnerabilityRemaining, 3, "Weaker exposure cannot extend an interrupt reward");
        boss.CentralizedUpdate(0.8f, _hero.transform.position);
        Check(boss.HeavyAttacksExecuted == 0 && _hero.CurrentHp == before, "Interrupted attacks cannot resolve later");
        Set(boss, "_stunTimer", 0f);
        var visuals = _skills.GetComponent<SkillVisuals>() ?? _skills.gameObject.AddComponent<SkillVisuals>();
        Call(visuals, "Awake");
        int pooledPulseCount = visuals.transform.childCount;
        var cameraShake = new GameObject("Validation Camera Shake").AddComponent<CameraShake>();
        Call(cameraShake, "Awake");
        BeginHeavyAttack(boss);
        before = _hero.CurrentHp;
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(boss.HeavyAttacksExecuted == 1 && !boss.IsWindingUp, "Uninterrupted heavy attack resolves once");
        Near(before - _hero.CurrentHp, boss.Atk * EnemyController.HeavyAttackDamageMultiplier, "Heavy attack deals its advertised damage");
        var firstPulse = visuals.transform.Find("Skill Pulse 0").GetComponent<LineRenderer>();
        Check(firstPulse != null && firstPulse.enabled,
            $"Boss impact shows its pooled expanding shockwave (enabled: {firstPulse != null && firstPulse.enabled}; next: {Get<int>(visuals, "_next")}; shared skill manager: {ReferenceEquals(SkillManager.Instance, _skills)}; children: {visuals.transform.childCount})");
        Check(cameraShake.IsShaking, "Boss impact gives the camera a light shake");
        Near(Vector2.Distance(firstPulse.transform.position, boss.HeavyAttackCenter), 0,
            "Boss impact pulse starts at the marked strike point");
        visuals.Tick(0.2f);
        Check(firstPulse.transform.localScale.x > EnemyController.HeavyAttackRadius * 0.15f,
            "Boss impact shockwave expands outward");
        visuals.Tick(BerserkIdle.Skills.SkillVisuals.BossImpactDuration);
        Check(!firstPulse.enabled, "Boss impact shockwave retires after its short visual window");
        before = _hero.CurrentHp;
        boss.CentralizedUpdate(0, _hero.transform.position);
        Check(_hero.CurrentHp == before && boss.HeavyAttacksExecuted == 1, "Heavy attack cannot apply twice");

        BeginHeavyAttack(boss);
        Vector3 position = _hero.transform.position;
        Vector2 lockedCenter = boss.HeavyAttackCenter;
        _hero.transform.position += Vector3.right * 10;
        before = _hero.CurrentHp;
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        Check(boss.IsWindingUp && Vector2.Distance(boss.HeavyAttackCenter, lockedCenter) < 0.001f,
            "Moving during windup does not drag the locked danger area after the hero");
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(_hero.CurrentHp == before, "Dodging outside the locked warning area avoids the heavy attack");
        Check(visuals.transform.childCount == pooledPulseCount
            && visuals.transform.Find("Skill Pulse 1").GetComponent<LineRenderer>().enabled,
            "Missed boss impacts reuse the existing shockwave pool");
        _hero.transform.position = position;
        Set(boss, "_heavyAttackCooldown", 0f);
        BeginHeavyAttack(boss);
        lockedCenter = boss.HeavyAttackCenter;
        _hero.transform.position = (Vector3)(lockedCenter + Vector2.right * (EnemyController.HeavyAttackRadius + 0.5f));
        boss.CentralizedUpdate(boss.WindupDuration - 0.1f, _hero.transform.position);
        Check(boss.IsWindingUp && Vector2.Distance(boss.HeavyAttackCenter, lockedCenter) < 0.001f,
            "The danger area stays at its original position while the hero waits outside it");
        before = _hero.CurrentHp;
        _hero.transform.position = (Vector3)(boss.HeavyAttackCenter + Vector2.right * (EnemyController.HeavyAttackRadius - 0.1f));
        boss.CentralizedUpdate(0.11f, _hero.transform.position);
        Check(before - _hero.CurrentHp == boss.Atk * EnemyController.HeavyAttackDamageMultiplier,
            "Entering the locked danger area before impact still gets hit");
        _hero.transform.position = position;
        boss.InitializeStats(100000, 1, 0);
        boss.TakeDamage(70000, false, Vector2.zero);
        Check(boss.IsEnraged, "Enrage still activates alongside heavy attacks");
        BeginHeavyAttack(boss);
        Near(boss.WindupRemaining, 1.1, "Enraged windup is shorter");
        boss.OnDespawn();
        boss.transform.position = new Vector3(12f, -7f, 0f);
        boss.OnSpawn();
        Check(!boss.IsWindingUp && !boss.BossAbilityEnabled && boss.InterruptCount == 0 && boss.VulnerabilityBonus == 0,
            "Pool reuse clears boss attacks, interrupts and exposure");
        Check(Vector2.Distance(boss.HeavyAttackCenter, boss.Position) < 0.001f,
            "Pool reuse clears the previous encounter's locked strike position");
        boss = StartBoss(1);
        Check(!boss.BossAbilityEnabled, "Stage one remains a simple introductory boss");
    }

    private static void ValidateAutomaticInterrupts()
    {
        var boss = StartBoss(2);
        boss.InitializeStats(100000, 1, 0);
        for (int i = 0; i < SkillManager.MaxSkillSlots; i++) _skills.SetSkill(i, null);
        var thunder = ScriptableObject.CreateInstance<SkillDataSO>();
        thunder.skillType = SkillType.ThunderStrike;
        thunder.aoeRadius = 4;
        thunder.damageMultiplier = 0.1f;
        thunder.stunDuration = 2;
        thunder.cooldown = 10;
        var slam = ScriptableObject.CreateInstance<SkillDataSO>();
        slam.skillType = SkillType.GroundSlam;
        slam.aoeRadius = 4;
        slam.damageMultiplier = 0.1f;
        _skills.SetSkill(0, thunder);
        _skills.SetSkill(1, slam);
        _skills.SetAutoCast(true);
        _skills.Tick(0);
        Check(_skills.IsSkillReady(0) && _skills.GetCooldownRemaining(1) > 0,
            "Auto holds stun while continuing to use damage skills");
        Set(_skills, "_castLock", 0f);
        BeginHeavyAttack(boss);
        _skills.Tick(0);
        Check(!boss.IsWindingUp && boss.InterruptCount == 1 && _skills.GetCooldownRemaining(0) > 0,
            "Auto prioritizes a ready interrupt during windup");
        _skills.SetAutoCast(false);
    }

    private static void ValidateElites()
    {
        _stage.LoadProgress(2, 0, false);
        for (int i = 0; i < 7; i++) Check(!_enemies.SpawnEnemy(Vector2.right * 4).IsElite, "Elites stay locked before stage three");
        _stage.LoadProgress(3, 0, false);
        EnemyController armored = null, frenzied = null, regenerating = null, normal = null;
        for (int i = 1; i <= 21; i++)
        {
            var enemy = _enemies.SpawnEnemy(Vector2.right * 4);
            Check(enemy.IsElite == (i % 7 == 0), "Every seventh spawn is an elite");
            if (!enemy.IsElite) normal = enemy;
            else if (enemy.Affix == EliteAffix.Armored) armored = enemy;
            else if (enemy.Affix == EliteAffix.Frenzied) frenzied = enemy;
            else if (enemy.Affix == EliteAffix.Regenerating) regenerating = enemy;
        }
        Check(armored != null && frenzied != null && regenerating != null, "Elite affixes rotate through three distinct roles");
        Near(armored.MaxHp, normal.MaxHp * 2.2, "Elite health includes stage and elite scaling");
        Near(armored.Atk, normal.Atk * 1.2, "Elite attack includes stage and elite scaling");
        Near(_combat.DealDamage(armored, 100, false, Vector2.zero), 65, "Armor reduces actual incoming damage");
        armored.Expose(0.2f, 3);
        Near(_combat.DealDamage(armored, 100, false, Vector2.zero), 78, "Exposure multiplies armored damage consistently");
        normal.transform.position = frenzied.transform.position = Vector2.right * 10;
        normal.CentralizedUpdate(0.5f, Vector2.zero);
        frenzied.CentralizedUpdate(0.5f, Vector2.zero);
        Check(frenzied.Position.x < normal.Position.x, "Frenzied elite closes distance faster");
        normal.transform.position = frenzied.transform.position = _hero.transform.position;
        Set(normal, "_attackCooldown", 0f);
        Set(frenzied, "_attackCooldown", 0f);
        _hero.Heal(_hero.MaxHp);
        normal.CentralizedUpdate(0, _hero.transform.position);
        frenzied.CentralizedUpdate(0, _hero.transform.position);
        Check(Get<float>(frenzied, "_attackCooldown") < Get<float>(normal, "_attackCooldown"), "Frenzied elite attacks faster");
        Set(regenerating, "_currentHp", regenerating.MaxHp * 0.5);
        BigDouble before = regenerating.CurrentHp;
        regenerating.CentralizedUpdate(1, _hero.transform.position);
        Near(regenerating.CurrentHp - before, regenerating.MaxHp * 0.04, "Regenerating elite restores health");
        regenerating.Expose(0.2f, 1.5f);
        before = regenerating.CurrentHp;
        regenerating.CentralizedUpdate(1, _hero.transform.position);
        Check(regenerating.CurrentHp == before, "Exposure suppresses regeneration");
        regenerating.Stun(2);
        regenerating.CentralizedUpdate(1, _hero.transform.position);
        Check(regenerating.CurrentHp == before, "Stun suppresses regeneration even after exposure expires");
        _hero.Heal(_hero.MaxHp);

        var drops = new GameObject("Validation Drops").AddComponent<DropManager>();
        Call(drops, "Start");
        BigDouble gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        armored.TakeDamage(armored.MaxHp * 100, false, Vector2.zero);
        Near(_stats.Gold - gold, 5 * BigDouble.Pow(1.2, 2) * 4, "Elite kill grants four times regular gold");
        Check(_stats.Diamonds == diamonds + 2, "Elite kill grants two diamonds");
        gold = _stats.Gold;
        armored.TakeDamage(armored.MaxHp * 100, false, Vector2.zero);
        Check(_stats.Gold == gold && _stats.Diamonds == diamonds + 2, "Elite rewards cannot be duplicated by repeated damage");
        armored.OnSpawn();
        Check(!armored.IsElite && armored.Affix == EliteAffix.None && armored.DiamondReward == 0 && armored.DamageTakenMultiplier == 1f,
            "Pooled ordinary mobs do not inherit elite traits or rewards");
        _stage.LoadProgress(3, 0, false);
        Check(!_enemies.SpawnEnemy(Vector2.right).IsElite, "Stage loads reset the elite spawn cadence");
    }

    private static void ValidatePersistence()
    {
        _stats.LoadFromSave(1234, 321, 3, 4, 2, null, null);
        Check(_stats.TrySetCombatStance(CombatStance.Guardian), "A selected stance can be saved");
        _stage.LoadProgress(4, 9, false);
        _save.SaveGame();
        _stats.LoadFromSave(1, 1, 1, 1, 0, null, null);
        Check(_save.LoadGame() && _stats.SelectedStance == CombatStance.Guardian, "Save roundtrip preserves the selected stance");
        Check(_stage.CurrentStage == 4 && _stage.KillsInCurrentWave == 9 && _stats.Gold == 1234,
            "Adding stance persistence preserves existing progress");
        string path = Path.Combine(Application.persistentDataPath, Get<string>(_save, "_saveFileName"));
        string legacy = File.ReadAllText(path);
        legacy = System.Text.RegularExpressions.Regex.Replace(legacy, "\\s*\"combatStance\"\\s*:\\s*\\d+\\s*,", "");
        File.WriteAllText(path, legacy);
        Check(_save.LoadGame() && _stats.SelectedStance == CombatStance.Balanced, "Legacy saves without a stance retain original stats");
    }

    private static EnemyController StartBoss(int stage)
    {
        _stage.LoadProgress(stage, 15, false);
        _hero.Heal(_hero.MaxHp);
        _stage.StartBossFight();
        Check(_stage.CurrentBoss != null, "Boss spawns");
        _stage.CurrentBoss.transform.position = _hero.transform.position + Vector3.right;
        return _stage.CurrentBoss;
    }

    private static void BeginHeavyAttack(EnemyController boss)
    {
        boss.transform.position = _hero.transform.position + Vector3.right;
        Set(boss, "_heavyAttackCooldown", 0f);
        Set(boss, "_attackCooldown", 100f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp && Vector2.Distance(boss.HeavyAttackCenter, _hero.transform.position) < 0.001f,
            "Boss begins charging against a clearly locked player position");
    }

    private static void Near(BigDouble actual, BigDouble expected, string message) =>
        Check(Math.Abs((double)(actual - expected)) < 0.001, message + $" (actual {actual}, expected {expected})");
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _assertions++;
    }
    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field) =>
        (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Call(object target, string method) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
