using System;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DodgeValidation
{
    private static int _assertions;
    private static HeroController _hero;
    private static EnemyManager _enemies;
    private static StageManager _stage;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Dodge Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _enemies.SetEnemyPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab"));
            _stage = new GameObject("Dodge Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Dodge Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            var stats = new GameObject("Dodge Stats").AddComponent<StatManager>();
            Call(stats, "Awake");
            stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            stats.LoadFromSave(10000, 300, 1, 1, 0, null, null);
            var save = SaveSystem.Instance;
            Set(save, "_saveFileName", "dodge_validation_" + Guid.NewGuid().ToString("N") + ".json");
            _stage.LoadProgress(1, 0, false);
            Check(!_hero.CanDodge && !_hero.TryDodge() && _hero.DodgeRemaining == 0,
                "Farming cannot spend a boss dodge cooldown");
            var boss = StartBoss();
            Check(!_hero.TryDodge() && _hero.DodgeRemaining == 0, "A boss without a warning cannot consume a dodge");
            BeginHeavy(boss);
            var center = boss.HeavyAttackCenter;
            Set(_hero.GetComponent<HeroCombat>(), "_comboHits", 3);
            Set(_hero, "_attackTimer", 0.2f);
            Check(_hero.CanDodge && _hero.TryDodge() && _hero.IsDodging && _hero.CurrentState == HeroState.Dodge,
                "A charging boss enables a real manual backstep");
            Check(_hero.GetComponent<HeroCombat>().ComboHits == 0,
                "Dodging cancels the committed swing and combo rather than granting a free extra attack");
            Check(!_hero.TryDodge() && _hero.DodgeRemaining == HeroController.DodgeCooldown,
                "Repeated input cannot restart movement or bypass the dodge cooldown");
            BigDouble beforeHit = _hero.CurrentHp;
            _hero.TakeDamage(1);
            Check(Math.Abs((double)(_hero.CurrentHp - (beforeHit - 1))) < 0.00001,
                "Dodge relies on leaving the danger area and does not grant hidden invulnerability");
            _hero.Tick(HeroController.DodgeDuration);
            Check(_hero.transform.position.x < center.x - EnemyController.HeavyAttackRadius
                && Mathf.Abs(_hero.transform.position.y - BattleLane.GroundY) < 0.00001f,
                "The backstep moves beyond the locked warning while staying on the shared ground");
            float safeX = _hero.transform.position.x;
            _hero.Tick(0.5f);
            Check(_hero.IsDodging && Mathf.Abs(_hero.transform.position.x - safeX) < 0.00001f,
                "Automatic seeking cannot run back into the warning before impact");
            var beforeImpact = _hero.CurrentHp;
            boss.CentralizedUpdate(2, _hero.transform.position);
            Check(boss.HeavyAttacksExecuted == 1 && boss.InterruptCount == 0 && _hero.CurrentHp == beforeImpact
                && boss.HeavyAttackCenter == center,
                "A real Ground Slam resolves at its original location and misses the safely dodged hero");
            _hero.Tick(0.1f);
            Check(!_hero.IsDodging && _hero.transform.position.x > safeX,
                "The hero resumes the automatic combat loop after impact");
            var combat = _hero.GetComponent<HeroCombat>();
            Check(combat.CounterattackRemaining == HeroCombat.CounterattackDuration,
                "Avoiding an actual impact arms a four-second counterattack window");
            combat.ConfigureStats(10, 0, 1.5f, 1, 1, 0);
            boss.InitializeStats(10000, 1, 0);
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 10);
            Check(combat.ExecuteCleave(Vector2.right, false, 0, out _) == 0
                && combat.CounterattackRemaining > 0,
                "A sword swing that misses preserves the counterattack for the next actual hit");
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            BigDouble targetHp = boss.CurrentHp;
            combat.DealDamage(boss, 10, false, Vector2.zero);
            Check(Math.Abs((double)(targetHp - boss.CurrentHp) - 10) < 0.001 && combat.CounterattackRemaining > 0,
                "Direct skill-style damage neither consumes nor benefits from a sword counterattack");
            targetHp = boss.CurrentHp;
            Check(combat.ExecuteCleave(Vector2.right, false, 0, out _) == 1
                && Math.Abs((double)(targetHp - boss.CurrentHp) - 15) < 0.001 && combat.CounterattackRemaining == 0,
                "The next actual sword hit deals fifty percent more damage and consumes the bonus once");
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            targetHp = boss.CurrentHp;
            combat.ExecuteCleave(Vector2.right, false, 0, out _);
            Check(Math.Abs((double)(targetHp - boss.CurrentHp) - 10) < 0.001,
                "Repeated sword attacks cannot retain the consumed counterattack bonus");
            boss = StartBoss();
            BeginHeavy(boss);
            float remaining = _hero.DodgeRemaining;
            Check(!_hero.TryDodge() && _hero.DodgeRemaining == remaining,
                "A new encounter does not reset the player's dodge cooldown");
            _hero.Tick(HeroController.DodgeCooldown);
            boss = StartBoss();
            BeginHeavy(boss);
            Check(_hero.TryDodge(), "The dodge becomes available after its cooldown expires");
            _stage.TryRetreatFromBoss();
            _hero.Tick(0.01f);
            Check(!_hero.IsDodging && _hero.DodgeRemaining > 0,
                "Retreat cancels the movement/hold state while retaining the cooldown");
            Check(combat.CounterattackRemaining == 0, "Retreat cannot grant a counterattack without a real impact");
            _hero.Tick(HeroController.DodgeCooldown);
            boss = StartBoss();
            BeginHeavy(boss);
            Check(_hero.TryDodge(), "A real warning allows another dodge before testing interruptions");
            _hero.Tick(HeroController.DodgeDuration);
            boss.Stun(2);
            _hero.Tick(0.01f);
            Check(combat.CounterattackRemaining == 0, "An interrupted warning cannot award a successful-impact counterattack");
            _hero.Tick(HeroController.DodgeCooldown);
            boss = StartBoss();
            BeginHeavy(boss);
            _hero.TryDodge();
            _hero.Tick(HeroController.DodgeDuration);
            boss.CentralizedUpdate(2, _hero.transform.position);
            _hero.Tick(0.01f);
            Check(combat.CounterattackRemaining > 0, "A later real avoided impact earns its own counterattack");
            Set(combat, "_comboHits", 1);
            Set(combat, "_comboTimer", 0.1f);
            combat.TickCooldown(0.2f);
            Check(combat.ComboHits == 0 && combat.CounterattackRemaining > 0,
                "Combo expiry cannot erase the independent four-second counterattack window");
            combat.TickCooldown(HeroCombat.CounterattackDuration + 0.01f);
            Check(combat.CounterattackRemaining == 0, "An unused counterattack expires after four seconds");
            _hero.Tick(HeroController.DodgeCooldown);
            boss = StartBoss();
            BeginHeavy(boss);
            Check(_hero.TryDodge(), "Another real warning can be dodged after recovery");
            _hero.TakeDamage(_hero.MaxHp * 100);
            Check(_hero.IsDead && !_hero.IsDodging && !_hero.TryDodge(), "Death cancels dodge and prevents dead movement");
            float deadX = _hero.transform.position.x;
            _hero.Tick(0.1f);
            Check(_hero.transform.position.x == deadX && _hero.DodgeRemaining > 0,
                "A dead hero remains stationary and retains the cooldown");
            Call(_hero, "Respawn");
            Check(!_hero.CanDodge && _hero.DodgeRemaining > 0, "Respawning does not reset dodge or create a warning to evade");
            ValidatePerfectDodges();
            save.DeleteSave();
            Debug.Log($"DODGE VALIDATION PASSED: {_assertions} assertions; normal/perfect timing, real impact avoidance, single-use sword counterattacks, late hits, enrage, interruptions, cooldowns, retreat and death.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePerfectDodges()
    {
        var combat = _hero.GetComponent<HeroCombat>();
        _hero.ConfigureVitals(10000, 0, 1);
        _hero.Heal(_hero.MaxHp);
        Set(_hero, "_protectionTimer", 0f);
        Set(_hero, "_regenerationPerSecond", 0f);
        combat.ConfigureStats(10, 0, 1.5f, 1, 1, 0);
        float[] timings = { 0.501f, 0.5f, 0.25f, 0.5f };
        for (int i = 0; i < timings.Length; i++)
        {
            Set(_hero, "_dodgeCooldown", 0f);
            var boss = StartBoss();
            boss.InitializeStats(10000, 10, 0);
            if (i == 3) boss.TakeDamage(7000, false, Vector2.zero);
            BeginHeavy(boss);
            Check(Mathf.Abs(boss.ActiveWindupDuration - (i == 3 ? 1.1f : 1.6f)) < 0.0001f,
                "The timing meter uses the actual normal or enraged warning duration");
            boss.CentralizedUpdate(boss.WindupRemaining - timings[i], _hero.transform.position);
            bool perfect = i > 0;
            Check(boss.IsPerfectDodgeWindow == perfect,
                "The gold window begins at 0.5 seconds, with a normal dodge immediately before it");
            Check(_hero.TryDodge(), "A real warning permits the timed manual dodge");
            _hero.Tick(HeroController.DodgeDuration);
            var health = _hero.CurrentHp;
            boss.CentralizedUpdate(boss.WindupRemaining + 0.01f, _hero.transform.position);
            _hero.Tick(0.01f);
            Check(_hero.CurrentHp == health && boss.HeavyAttacksExecuted == 1 && !boss.LastHeavyAttackHitHero,
                "Normal and enraged timed dodges must actually escape the locked impact");
            Check(combat.IsPerfectCounterattack == perfect && combat.CounterattackRemaining == HeroCombat.CounterattackDuration,
                "Only a successful dodge started inside the gold window earns a perfect counterattack");
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 10);
            Check(combat.ExecuteCleave(Vector2.right, false, 0, out _) == 0 && combat.CounterattackRemaining > 0,
                "Missing a sword swing preserves the earned counterattack tier");
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            var hp = boss.CurrentHp;
            combat.DealDamage(boss, 10, false, Vector2.zero);
            Check(Math.Abs((double)(hp - boss.CurrentHp) - 10) < 0.001 && combat.CounterattackRemaining > 0,
                "Skill-style damage keeps its normal power and does not consume either counterattack tier");
            hp = boss.CurrentHp;
            combat.ExecuteCleave(Vector2.right, false, 0, out _);
            Check(Math.Abs((double)(hp - boss.CurrentHp) - (perfect ? 20 : 15)) < 0.001
                && combat.CounterattackRemaining == 0 && !combat.IsPerfectCounterattack && combat.ActiveCounterattackMultiplier == 1,
                "The actual sword hit receives exactly +50% or +100%, then consumes the bonus");
        }

        Set(_hero, "_dodgeCooldown", 0f);
        var changingBoss = StartBoss();
        changingBoss.InitializeStats(10000, 10, 0);
        BeginHeavy(changingBoss);
        changingBoss.CentralizedUpdate(0.2f, _hero.transform.position);
        float remaining = changingBoss.WindupRemaining;
        changingBoss.TakeDamage(7000, false, Vector2.zero);
        Check(changingBoss.IsEnraged && Mathf.Abs(changingBoss.ActiveWindupDuration - 1.6f) < 0.0001f
            && changingBoss.WindupRemaining == remaining,
            "Enraging during a charge cannot resize its timing track or change an already committed impact time");
        Check(_hero.TryDodge(), "An early dodge can begin before the gold window");
        _hero.Tick(HeroController.DodgeDuration);
        changingBoss.CentralizedUpdate(remaining + 0.01f, _hero.transform.position);
        _hero.Tick(0.01f);
        Check(combat.CounterattackRemaining > 0 && !combat.IsPerfectCounterattack,
            "Waiting safely through the gold window cannot upgrade an earlier dodge to perfect");

        Set(_hero, "_dodgeCooldown", 0f);
        var lateBoss = StartBoss();
        lateBoss.InitializeStats(10000, 10, 0);
        BeginHeavy(lateBoss);
        lateBoss.CentralizedUpdate(lateBoss.WindupRemaining - 0.03f, _hero.transform.position);
        Check(_hero.TryDodge(), "A last-moment dodge may start but grants no invulnerability");
        _hero.Tick(0.01f);
        var beforeLateHit = _hero.CurrentHp;
        lateBoss.CentralizedUpdate(0.04f, _hero.transform.position);
        _hero.Tick(HeroController.DodgeDuration);
        _hero.Tick(0.01f);
        Check(lateBoss.LastHeavyAttackHitHero && _hero.CurrentHp < beforeLateHit && combat.CounterattackRemaining == 0,
            "A dodge started too late takes the real impact and cannot grant a perfect reward");

        Set(_hero, "_dodgeCooldown", 0f);
        var interruptedBoss = StartBoss();
        BeginHeavy(interruptedBoss);
        interruptedBoss.CentralizedUpdate(interruptedBoss.WindupRemaining - 0.3f, _hero.transform.position);
        _hero.TryDodge();
        _hero.Tick(HeroController.DodgeDuration);
        interruptedBoss.Stun(2);
        _hero.Tick(0.01f);
        Check(!interruptedBoss.IsPerfectDodgeWindow && combat.CounterattackRemaining == 0,
            "An interrupted gold-window warning cannot pay a perfect counterattack without an impact");
    }

    private static EnemyController StartBoss()
    {
        _stage.LoadProgress(2, 15, false);
        Check(_stage.TryChallengeBoss(), "A real boss encounter starts for dodge validation");
        var boss = _stage.CurrentBoss;
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        return boss;
    }

    private static void BeginHeavy(EnemyController boss)
    {
        Set(boss, "_heavyAttackCooldown", 0f);
        Set(boss, "_attackCooldown", 100f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "The boss locks a real Ground Slam warning");
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
}
