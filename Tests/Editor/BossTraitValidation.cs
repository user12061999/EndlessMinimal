using System;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BossTraitValidation
{
    private static int _assertions;
    private static EnemyManager _enemies;
    private static StageManager _stage;
    private static HeroController _hero;
    private static HeroCombat _combat;
    private static StatManager _stats;
    private static SkillManager _skills;
    private static SaveSystem _save;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Trait Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Trait Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            Set(_stage, "_bossPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Boss.prefab"));
            _hero = new GameObject("Trait Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _combat = _hero.GetComponent<HeroCombat>();
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Trait Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_combat);
            _skills = new GameObject("Trait Skills").AddComponent<SkillManager>();
            Call(_skills, "Awake");
            _skills.SetAutoCast(false);
            _save = SaveSystem.Instance;
            Set(_save, "_saveFileName", "boss_traits_" + Guid.NewGuid().ToString("N") + ".json");
            ValidateStages();
            ValidateBulwark();
            ValidateBlooddrinker();
            ValidateRavager();
            ValidateLifecycle();
            _save.DeleteSave();
            Debug.Log($"BOSS TRAIT VALIDATION PASSED: {_assertions} assertions; stage rotation, real guard breaks, skills and companion damage, conditional Slam healing, faster attacks, unchanged warnings, rewards, pool reuse and saved stages.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateStages()
    {
        Check(BossTraits.AtStage(int.MinValue) == BossTrait.None && BossTraits.AtStage(0) == BossTrait.None,
            "Invalid and introductory stages cannot activate a boss trait");
        for (int stage = 1; stage <= 11; stage++)
        {
            var boss = StartBoss(stage);
            BossTrait expected = stage < 6 ? BossTrait.None : stage % 3 == 0 ? BossTrait.Bulwark
                : stage % 3 == 1 ? BossTrait.Blooddrinker : BossTrait.Ravager;
            Check(boss.Trait == expected && !boss.IsElite && boss.Affix == EliteAffix.None,
                "Real encounters follow the stage-six three-boss rotation without elite modifiers: " + stage);
            Check(boss.BossAbilityEnabled == (stage >= 2), "Existing Ground Slam unlocks remain intact: " + stage);
        }
        Check(BossTraits.AtStage(int.MaxValue) == BossTrait.Blooddrinker,
            "The trait rotation remains bounded at the largest saved stage");
    }

    private static void ValidateBulwark()
    {
        var boss = StartBoss(6);
        Check(boss.IsGuarded, "Bulwark starts with its armor active");
        BigDouble health = boss.CurrentHp;
        Near(_combat.DealDamage(boss, 100, false, Vector2.zero), 70, "HeroCombat reports armor-adjusted damage");
        Near(health - boss.CurrentHp, 70, "Bulwark reduces actual incoming damage by thirty percent");
        boss.Stun(0);
        boss.Expose(0, 3);
        Check(boss.IsGuarded, "Ineffective stuns and exposure cannot remove the guard");
        boss.Stun(2);
        Check(!boss.IsGuarded && boss.GuardBreakRemaining > 0f && boss.VulnerabilityBonus == 0,
            "A normal stun opens the guard without inventing an interrupt bonus");
        Near(_combat.DealDamage(boss, 100, false, Vector2.zero), 100, "Damage skills exploit the unarmored stun window");
        boss.CentralizedUpdate(0.71f, _hero.transform.position);
        Check(boss.IsGuarded && boss.GuardBreakRemaining == 0, "The guard returns when its real stun expires");
        boss.Expose(0.2f, 3);
        Near(_combat.DealDamage(boss, 100, false, Vector2.zero), 120, "Finisher exposure removes armor and applies the twenty-percent bonus");
        boss.CentralizedUpdate(3.01f, _hero.transform.position);
        Check(boss.IsGuarded, "The guard returns when exposure expires");
        boss = StartBoss(6);
        for (int swing = 0; swing < 4; swing++)
        {
            boss.transform.position = BattleLane.Position(1);
            health = boss.CurrentHp;
            Check(_combat.ExecuteCleave(Vector2.right, false, 0, out _) == 1, "A real combo swing hits the guarded boss");
            Near(health - boss.CurrentHp, swing == 3 ? 154 : 70, "The finisher hit respects current armor before opening the guard");
        }
        Check(!boss.IsGuarded && boss.VulnerabilityBonus > 0 && _combat.ComboHits == 0,
            "An actual four-hit finisher opens the armor for subsequent burst damage");
        Near(_combat.DealDamage(boss, 100, false, Vector2.zero), 120, "A real follow-up hit benefits from the finisher guard break");

        boss = StartBoss(6);
        var party = _hero.GetComponent<PartyManager>() ?? _hero.gameObject.AddComponent<PartyManager>();
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, companionLevels: new[] { 1, 0, 0 }, deployedCompanions: 1);
        party.Initialize(_hero, _stats);
        var ranger = party.GetCompanion(CompanionRole.Ranger);
        Set(ranger, "_cooldown", 0f);
        health = boss.CurrentHp;
        ranger.Tick(0.01f);
        ranger.Tick(0.3f);
        Near(health - boss.CurrentHp, _stats.TotalAtk * 0.45f * 0.7f,
            "Real Ranger projectiles use the same guarded damage path as the leader");
        boss.Expose(0.2f, 3);
        health = boss.CurrentHp;
        ranger.Tick(1.3f);
        ranger.Tick(0.3f);
        Near(health - boss.CurrentHp, _stats.TotalAtk * 0.45f * 1.2f,
            "Companion attacks exploit the same exposed unarmored window");
        _stats.SetCompanionDeployed(CompanionRole.Ranger, false);

        boss = StartBoss(6);
        var thunder = AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_Thunder.asset");
        _skills.SetSkill(0, thunder);
        Set(_skills, "_castLock", 0f);
        BeginHeavy(boss);
        health = boss.CurrentHp;
        Check(_skills.TryCastSkill(0) && !boss.IsWindingUp && !boss.IsGuarded && boss.InterruptCount == 1,
            "The real Thunder Strike both interrupts a warning and breaks Bulwark armor");
        Near(health - boss.CurrentHp, _combat.BaseAtk * thunder.damageMultiplier * 1.35f,
            "The interrupting skill itself benefits from the newly opened guard and exposure");
        boss.CentralizedUpdate(3.01f, _hero.transform.position);
        Check(boss.IsGuarded, "Interrupt exposure cannot remove armor permanently");
    }

    private static void ValidateBlooddrinker()
    {
        var boss = StartBoss(7);
        boss.TakeDamage(4000, false, Vector2.zero);
        BigDouble health = boss.CurrentHp, heroHealth = _hero.CurrentHp;
        BeginHeavy(boss);
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        Check(boss.CurrentHp == health && boss.SlamHeals == 0, "A charging Blooddrinker cannot heal before impact");
        boss.CentralizedUpdate(2, _hero.transform.position);
        Near(heroHealth - _hero.CurrentHp, 10 * EnemyController.HeavyAttackDamageMultiplier, "Blooddrinker preserves actual Ground Slam damage");
        Near(boss.CurrentHp - health, 500, "A successful Ground Slam heals five percent of the boss's maximum HP");
        Check(boss.SlamHeals == 1 && boss.SlamHealRemaining > 0, "One real heal activates a temporary drain callout");
        health = boss.CurrentHp;
        boss.CentralizedUpdate(0, _hero.transform.position);
        Check(boss.CurrentHp == health && boss.SlamHeals == 1, "An impact cannot grant a second heal on the next tick");
        boss.CentralizedUpdate(1.51f, _hero.transform.position);
        Check(boss.SlamHealRemaining == 0, "Drain feedback expires through the centralized enemy loop");
        boss = StartBoss(7);
        boss.TakeDamage(100, false, Vector2.zero);
        BeginHeavy(boss);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(boss.CurrentHp == boss.MaxHp && boss.SlamHeals == 1, "Slam healing is capped at maximum HP");
        BeginHeavy(boss);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(boss.SlamHeals == 1, "A full-health hit cannot create a fake heal event");

        boss = StartBoss(7);
        boss.TakeDamage(4000, false, Vector2.zero);
        health = boss.CurrentHp;
        Set(boss, "_attackCooldown", 0f);
        boss.CentralizedUpdate(0, _hero.transform.position);
        Check(boss.CurrentHp == health && boss.SlamHeals == 0, "Ordinary melee attacks cannot trigger Slam healing");
        BeginHeavy(boss);
        Set(_hero, "_protectionTimer", 10f);
        heroHealth = _hero.CurrentHp;
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(_hero.CurrentHp == heroHealth && boss.CurrentHp == health && boss.SlamHeals == 0,
            "An impact blocked by respawn protection cannot heal the boss");
        Set(_hero, "_protectionTimer", 0f);
        BeginHeavy(boss);
        Set(_hero, "_dodgeCooldown", 0f);
        Check(_hero.TryDodge(), "Blooddrinker warnings support the actual manual dodge");
        _hero.Tick(HeroController.DodgeDuration);
        heroHealth = _hero.CurrentHp;
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(_hero.CurrentHp == heroHealth && boss.CurrentHp == health && boss.SlamHeals == 0,
            "A real dodge prevents both Ground Slam damage and boss healing");

        boss = StartBoss(7);
        boss.TakeDamage(4000, false, Vector2.zero);
        health = boss.CurrentHp;
        BeginHeavy(boss);
        boss.Stun(2);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(boss.CurrentHp == health && boss.SlamHeals == 0 && boss.HeavyAttacksExecuted == 0,
            "Interrupted attacks cannot heal later");
        boss = StartBoss(7);
        boss.TakeDamage(4000, false, Vector2.zero);
        BeginHeavy(boss);
        _hero.TakeDamage(_hero.CurrentHp - 1);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(_hero.IsDead && _stage.State == StageState.FarmingMobs && !boss.gameObject.activeSelf
            && boss.SlamHeals == 0 && boss.SlamHealRemaining == 0,
            "A lethal hit cannot heal a despawned boss after defeat callbacks");
        boss = StartBoss(7);
        boss.InitializeStats(new BigDouble(1, 500), 10, 0);
        boss.TakeDamage(new BigDouble(4, 499), false, Vector2.zero);
        BeginHeavy(boss);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Near(boss.CurrentHp / boss.MaxHp, 0.65, "Boss healing preserves idle-game values beyond double range");
    }

    private static void ValidateRavager()
    {
        var boss = StartBoss(8);
        Near(Get<float>(boss, "_heavyAttackCooldown"), 3.2, "Ravager's first Slam recovery is twenty percent shorter");
        Set(boss, "_heavyAttackCooldown", 100f);
        Set(boss, "_attackCooldown", 0f);
        BigDouble heroHealth = _hero.CurrentHp;
        boss.CentralizedUpdate(0, _hero.transform.position);
        Near(heroHealth - _hero.CurrentHp, 10, "Ravager melee still deals its normal individual damage");
        Near(Get<float>(boss, "_attackCooldown"), Get<float>(boss, "_attackInterval") / 1.25,
            "Ravager's real melee interval applies the twenty-five-percent attack speed bonus");
        heroHealth = _hero.CurrentHp;
        boss.CentralizedUpdate(Get<float>(boss, "_attackCooldown") - 0.01f, _hero.transform.position);
        Check(_hero.CurrentHp == heroHealth, "Ravager cannot attack before its shortened cooldown finishes");
        boss.CentralizedUpdate(0.02f, _hero.transform.position);
        Near(heroHealth - _hero.CurrentHp, 10, "Ravager attacks again when its real cooldown expires");
        BeginHeavy(boss);
        Near(boss.WindupRemaining, 1.6, "Ravager retains the full normal warning duration");
        boss.CentralizedUpdate(2, _hero.transform.position);
        Near(Get<float>(boss, "_heavyAttackCooldown"), 5.6, "Ravager shortens the post-impact Slam recovery");
        BeginHeavy(boss);
        boss.Stun(2);
        Near(Get<float>(boss, "_heavyAttackCooldown"), 5.6, "Interrupting a Ravager uses the same faster recovery");
        boss = StartBoss(8);
        boss.TakeDamage(7000, false, Vector2.zero);
        Check(boss.IsEnraged, "Ravager retains the existing low-health enrage phase");
        Set(boss, "_heavyAttackCooldown", 100f);
        Set(boss, "_attackCooldown", 0f);
        boss.CentralizedUpdate(0, _hero.transform.position);
        Near(Get<float>(boss, "_attackCooldown"), Get<float>(boss, "_attackInterval") / (1.25 * 1.5),
            "Ravager attack speed composes with enrage without changing damage");
        BeginHeavy(boss);
        Near(boss.WindupRemaining, 1.1, "Enraged Ravager keeps the established shortened warning");
        boss.CentralizedUpdate(2, _hero.transform.position);
        Near(Get<float>(boss, "_heavyAttackCooldown"), 4.4, "Enraged Slam recovery applies the same twenty-percent reduction");
        heroHealth = _hero.CurrentHp;
        boss.CentralizedUpdate(-10, _hero.transform.position);
        Check(_hero.CurrentHp == heroHealth && Get<float>(boss, "_heavyAttackCooldown") > 0,
            "Negative time cannot bypass Ravager cooldowns");
    }

    private static void ValidateLifecycle()
    {
        foreach (int stage in new[] { 6, 7, 8 })
        {
            var boss = StartBoss(stage);
            BossTrait expected = boss.Trait;
            BigDouble gold = _stats.Gold;
            int diamonds = _stats.Diamonds, bossKills = _stats.GetGoalProgress(ExpeditionGoal.Bosses);
            boss.TakeDamage(boss.MaxHp * 100, false, Vector2.zero);
            Check(_stage.CurrentStage == stage + 1 && _stage.State == StageState.FarmingMobs
                && _stats.Gold == gold + ExpeditionEconomy.BossGold(stage)
                && _stats.Diamonds == diamonds + 20 + stage * 5
                && _stats.GetGoalProgress(ExpeditionGoal.Bosses) == bossKills + 1,
                "Trait victories use the shared economy reward and progression transaction: " + expected);
            boss.OnDespawn();
            boss.OnSpawn();
            Check(boss.Trait == BossTrait.None && !boss.IsGuarded && boss.DamageTakenMultiplier == 1
                && boss.SlamHealRemaining == 0 && boss.SlamHeals == 0 && !boss.BossAbilityEnabled,
                "Pooled mobs cannot inherit trait modifiers or drain feedback: " + expected);
            boss.SetBoss(false);
            boss.ConfigureBossAbility(stage);
            Check(boss.Trait == BossTrait.None, "Configuring an ordinary mob cannot grant a boss trait");
            _stage.LoadProgress(stage, 15, false);
            _save.SaveGame();
            _stage.LoadProgress(1, 0, false);
            Check(_save.LoadGame() && _stage.CurrentStage == stage && _stage.TryChallengeBoss()
                && _stage.CurrentBoss.Trait == expected, "Saved stages restore their deterministic boss type: " + expected);
            gold = _stats.Gold;
            diamonds = _stats.Diamonds;
            boss = _stage.CurrentBoss;
            Check(_stage.TryRetreatFromBoss() && !boss.gameObject.activeSelf && boss.Trait == BossTrait.None
                && _stats.Gold == gold && _stats.Diamonds == diamonds, "Retreat cleans up traits without rewards: " + expected);
            _stage.LoadProgress(stage, 15, false);
            _stage.TryChallengeBoss();
            _stage.Tick(31);
            Check(_stage.State == StageState.FarmingMobs && _stage.LastDefeatReason == "timeout"
                && _stats.Gold == gold && _stats.Diamonds == diamonds, "Trait timeouts preserve normal defeat recovery: " + expected);
        }
    }

    private static EnemyController StartBoss(int stage)
    {
        _stage.LoadProgress(stage, 15, false);
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
        Call(_hero, "Respawn");
        _hero.ConfigureVitals(100000, 0, 1);
        Set(_hero, "_protectionTimer", 0f);
        _hero.transform.position = BattleLane.Position(0);
        _combat.ConfigureStats(100, 0, 1.5f, 1, 1, 0);
        _skills.SetAutoCast(false);
        Check(_stage.TryChallengeBoss(), "A real boss starts at stage " + stage);
        var boss = _stage.CurrentBoss;
        boss.transform.position = BattleLane.Position(1);
        boss.InitializeStats(10000, 10, 0);
        return boss;
    }

    private static void BeginHeavy(EnemyController boss)
    {
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        Set(boss, "_heavyAttackCooldown", 0f);
        Set(boss, "_attackCooldown", 100f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "The trait boss begins a real locked Ground Slam warning");
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Near(BigDouble actual, BigDouble expected, string message) =>
        Check(Math.Abs((double)(actual - expected)) <= Math.Max(0.00001, Math.Abs((double)expected) * 0.000001), message + $" (actual {actual}, expected {expected})");
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
