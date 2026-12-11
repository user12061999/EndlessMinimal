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

public static class RegionalBossValidation
{
    private static int _assertions;
    private static EnemyManager _enemies;
    private static StageManager _stage;
    private static HeroController _hero;
    private static SaveSystem _save;
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Regional Boss Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _stage = new GameObject("Regional Boss Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            Set(_stage, "_bossPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Boss.prefab"));
            _hero = new GameObject("Regional Boss Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            var stats = new GameObject("Regional Boss Stats").AddComponent<StatManager>();
            Call(stats, "Awake");
            stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _save = SaveSystem.Instance;
            Set(_save, "_saveFileName", "regional_boss_" + Guid.NewGuid().ToString("N") + ".json");
            foreach (int stage in new[] { 2, 11, 21, 31, 41, 51, 91 }) ValidateRegion(stage);
            ValidateDamageAndSlow();
            ValidateDodgeAndInterrupt();
            ValidateCleanup();
            _save.DeleteSave();
            Debug.Log($"REGIONAL BOSS VALIDATION PASSED: {_assertions} assertions; five boss identities, true ground damage and slows, real dodge and stun counterplay, expiry, rewards, saves and pooled cleanup.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static EnemyController Start(int stage)
    {
        _stage.LoadProgress(stage, 15, false);
        Call(_hero, "Respawn");
        _hero.ConfigureVitals(100000, 0, 1);
        _hero.Heal(_hero.MaxHp);
        Set(_hero, "_protectionTimer", 0f);
        Set(_hero, "_dodgeCooldown", 0f);
        _hero.transform.position = BattleLane.Position(0);
        Check(_stage.TryChallengeBoss(), "Actual encounter starts: " + stage);
        var boss = _stage.CurrentBoss;
        boss.InitializeStats(100000, 100, 0);
        boss.transform.position = BattleLane.Position(1);
        return boss;
    }

    private static void Windup(EnemyController boss)
    {
        Set(boss, "_heavyAttackCooldown", 0f);
        Set(boss, "_attackCooldown", 100f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp && !boss.HasGroundHazard, "A fresh regional attack starts with a warning and no early ground effect");
    }
    private static void Impact(EnemyController boss)
    {
        Windup(boss);
        boss.CentralizedUpdate(2, _hero.transform.position);
        Set(boss, "_attackCooldown", 100f);
    }

    private static void ValidateRegion(int stage)
    {
        var boss = Start(stage);
        var profile = RegionalBosses.AtStage(stage);
        Check(boss.BossName == profile.Name && boss.HeavyAttackName == profile.AttackName && boss.Trait == BossTraits.AtStage(stage),
            "Saved stage selects the regional identity independently from its trait");
        Check(boss.GetComponent<SpriteRenderer>().color == profile.Color && !boss.HasRegionalVariant,
            "The actual boss uses its palette without inheriting normal mob armor");
        float scale = (float)typeof(EnemyController).GetField("_bossVisualScale", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss);
        Near(boss.transform.localScale.x, scale * profile.Scale, "The regional silhouette uses the configured boss scale");
        Impact(boss);
        Check(boss.HasGroundHazard == (profile.HazardDuration > 0), "Only regions with ground mechanics create a lingering effect");
        if (boss.HasGroundHazard)
        {
            var view = boss.GetComponent<EnemyIntentView>();
            if (view == null)
            {
                view = boss.gameObject.AddComponent<EnemyIntentView>();
            }
            var hazardField = typeof(EnemyIntentView).GetField("_hazardRing", BindingFlags.Instance | BindingFlags.NonPublic);
            var groundRing = (LineRenderer)hazardField.GetValue(view);
            if (groundRing == null)
            {
                Call(view, "Awake");
                groundRing = (LineRenderer)hazardField.GetValue(view);
            }
            Check(view != null && groundRing != null, "The regional boss creates its bounded telegraph renderer");
            view.Refresh(boss, _hero.transform.position);
            float smallest = float.MaxValue, largest = 0;
            for (int i = 0; i < groundRing.positionCount; i++)
            {
                Vector3 point = groundRing.GetPosition(i);
                float dx = point.x - boss.HazardCenter.x;
                float dy = (point.y - BattleLane.GroundY) / 0.08f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                smallest = Mathf.Min(smallest, radius);
                largest = Mathf.Max(largest, radius);
            }
            Color actualColor = groundRing.startColor;
            // LineRenderer stores colors with byte precision, so compare within one quantization step.
            bool matchingColor = Mathf.Abs(actualColor.r - profile.Color.r) < 0.005f
                && Mathf.Abs(actualColor.g - profile.Color.g) < 0.005f
                && Mathf.Abs(actualColor.b - profile.Color.b) < 0.005f;
            Check(largest - smallest > 0.02f && groundRing.enabled && matchingColor,
                $"Each regional ground telegraph renders a distinct, region-colored outline: {profile.HazardShape}, variation {largest - smallest:F3}, color {groundRing.startColor} vs {profile.Color}, enabled {groundRing.enabled}");
            Vector2 center = boss.HazardCenter;
            _hero.transform.position = BattleLane.Position(10);
            var health = _hero.CurrentHp;
            boss.CentralizedUpdate(0.5f, _hero.transform.position);
            Check(boss.HazardCenter == center && _hero.CurrentHp == health, "Ground stays locked and cannot damage a safe hero");
            boss.CentralizedUpdate(10, _hero.transform.position);
            Check(!boss.HasGroundHazard && boss.HazardRemaining == 0, "The ground effect expires on a long frame");
        }
    }

    private static void ValidateDamageAndSlow()
    {
        var boss = Start(31);
        Impact(boss);
        BigDouble hp = _hero.CurrentHp;
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        Near((double)(hp - _hero.CurrentHp), 22.5, "Fire deals boss-ATK damage over elapsed time");
        Set(_hero, "_protectionTimer", 10f);
        hp = _hero.CurrentHp;
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        Check(_hero.CurrentHp == hp, "Ground damage respects respawn protection");
        boss.Stun(2);
        Check(!boss.HasGroundHazard, "A stun dispels burning ground");
        boss = Start(41);
        Impact(boss);
        hp = _hero.CurrentHp;
        Near(_hero.GroundMovementMultiplier, 0.7, "Undertow slows real hero movement");
        boss.CentralizedUpdate(1, _hero.transform.position);
        Near((double)(hp - _hero.CurrentHp), 20, "Undertow applies its distinct damage rate");
        boss = Start(21);
        Impact(boss);
        Near(_hero.GroundMovementMultiplier, 0.65, "Frozen ground slows movement by thirty-five percent");
        Near(_hero.AttackSpeedMultiplier, 0.8, "Frozen ground slows committed sword animations");
        var combat = _hero.GetComponent<HeroCombat>();
        combat.ResetCooldown();
        combat.TickCooldown(combat.AttackInterval);
        Check(!combat.CanAttack(), "Frozen ground extends the actual sword cooldown");
        combat.TickCooldown(0.14f);
        Check(combat.CanAttack(), "The slower sword cooldown eventually recovers");
        _hero.transform.position = BattleLane.Position(10);
        Near(_hero.GroundMovementMultiplier, 1, "Leaving frost restores movement immediately");
        Near(_hero.AttackSpeedMultiplier, 1, "Leaving frost restores attack speed immediately");
        boss = Start(11);
        Impact(boss);
        Near(_hero.AttackSpeedMultiplier, 0.75, "Shadow Veil has its own attack-speed penalty");
        Near(_hero.GroundMovementMultiplier, 1, "Shadow Veil does not invent a movement penalty");
    }

    private static void ValidateDodgeAndInterrupt()
    {
        var boss = Start(31);
        Windup(boss);
        boss.CentralizedUpdate(boss.WindupRemaining - 0.45f, _hero.transform.position);
        Check(_hero.TryDodge(), "A regional warning supports the real Perfect Dodge");
        _hero.Tick(HeroController.DodgeDuration);
        var hp = _hero.CurrentHp;
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        _hero.Tick(0.01f);
        Check(!boss.LastHeavyAttackHitHero && _hero.CurrentHp >= hp && _hero.GetComponent<HeroCombat>().IsPerfectCounterattack,
            "A real regional dodge avoids impact and earns the existing perfect counter");
        float x = _hero.transform.position.x;
        _hero.Tick(0.5f);
        Check(_hero.transform.position.x == x && !boss.IsInsideGroundHazard(_hero.transform.position),
            "Automatic approach waits outside the remaining fire after a successful dodge");
        boss.Stun(2);
        _hero.Tick(0.1f);
        Check(_hero.transform.position.x > x && !boss.HasGroundHazard, "Combat resumes as soon as a stun clears the ground");
        boss = Start(21);
        Windup(boss);
        var skills = new GameObject("Regional Interrupts").AddComponent<SkillManager>();
        Call(skills, "Awake");
        skills.SetAutoCast(false);
        skills.SetSkill(0, AssetDatabase.LoadAssetAtPath<SkillDataSO>("Assets/_Project/Data/Skills/SK_Thunder.asset"));
        Check(skills.TryInterruptBoss(0) && boss.InterruptCount == 1 && !boss.HasGroundHazard, "A real skill interrupts the regional attack");
        boss.CentralizedUpdate(2, _hero.transform.position);
        Check(!boss.HasGroundHazard && boss.HeavyAttacksExecuted == 0, "An interrupted regional warning cannot leave a delayed hazard");
        boss = Start(31);
        Impact(boss);
        skills.SetSkill(0, skills.EquippedSkills[0]);
        Set(skills, "_castLock", 0f);
        Check(skills.TryDispelBossGround(0) && !boss.HasGroundHazard && skills.GetCooldownRemaining(0) > 0,
            "A real ready stun dispels ground through its normal cast and cooldown");
        boss = Start(41);
        Impact(boss);
        skills.SetSkill(0, skills.EquippedSkills[0]);
        Set(skills, "_castLock", 0f);
        skills.SetAutoCast(true);
        skills.Tick(0);
        Check(!boss.HasGroundHazard, "Selected automatic stuns clear ground effects when the hero is inside and the boss is in range");
    }

    private static void ValidateCleanup()
    {
        foreach (string outcome in new[] { "retreat", "timeout", "death", "victory" })
        {
            var boss = Start(31);
            Impact(boss);
            var stats = StatManager.Instance;
            var gold = stats.Gold;
            int diamonds = stats.Diamonds;
            if (outcome == "retreat") _stage.TryRetreatFromBoss();
            else if (outcome == "timeout") _stage.Tick(31);
            else if (outcome == "death") _hero.TakeDamage(_hero.MaxHp * 100);
            else boss.TakeDamage(boss.MaxHp * 100, false, Vector2.zero);
            Check(!boss.HasGroundHazard && _hero.GroundMovementMultiplier == 1, "Encounter cleanup removes ground effects: " + outcome);
            Check(stats.Gold == gold + (outcome == "victory" ? ExpeditionEconomy.BossGold(31) : BigDouble.Zero)
                && stats.Diamonds == diamonds + (outcome == "victory" ? 175 : 0), "Only victory pays the shared rewards: " + outcome);
            boss.OnDespawn(); boss.OnSpawn();
            Check(!boss.HasGroundHazard && boss.RegionalBoss.Name == null && boss.GetComponent<SpriteRenderer>().color == Color.white,
                "Pool reuse clears region identity and effects: " + outcome);
        }
        _stage.LoadProgress(41, 15, false);
        _save.SaveGame();
        _stage.LoadProgress(1, 0, false);
        Check(_save.LoadGame() && _stage.TryChallengeBoss() && _stage.CurrentBoss.BossName == "TIDE GUARDIAN",
            "An existing stage save restores the new regional boss without additional save fields");
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); _assertions++; }
    private static void Near(double actual, double expected, string message) => Check(Math.Abs(actual - expected) < 0.0001, message + $" ({actual} / {expected})");
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
