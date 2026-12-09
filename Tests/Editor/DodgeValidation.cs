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
            save.DeleteSave();
            Debug.Log($"DODGE VALIDATION PASSED: {_assertions} assertions; manual backstep, real impact avoidance, sword counterattacks and expiry, hold/recovery, cooldowns, interruptions, retreat and death.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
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
