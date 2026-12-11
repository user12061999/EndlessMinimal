using System;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RegionalEnemyValidation
{
    private static int _assertions;
    private static EnemyManager _enemies;
    private static StageManager _stage;
    private static HeroController _hero;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Regional Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _stage = new GameObject("Regional Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Regional Hero").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _hero.ConfigureVitals(100000000, 0f, 1f);
            _hero.Heal(_hero.MaxHp);

            var goblin = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab");
            var skeleton = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Skeleton.prefab");
            Check(goblin != null && skeleton != null, "Real baked enemy assets are available");
            Check(goblin.GetComponent<EnemyController>().Species == EnemySpecies.Goblin
                && skeleton.GetComponent<EnemyController>().Species == EnemySpecies.Skeleton,
                "Each enemy prefab has an explicit, stable species");

            foreach (int stage in new[] { 1, 11, 21, 31, 41, 51, 91, int.MaxValue })
            {
                ValidateMob(goblin, stage, false);
                ValidateMob(skeleton, stage, true);
            }

            _enemies.SetEnemyPrefab(skeleton);
            _stage.LoadProgress(41, 0, false);
            var sentinel = _enemies.SpawnEnemy(BattleLane.Position(_hero.transform.position.x + 1));
            sentinel.SetEliteAffix(EliteAffix.Armored);
            sentinel.InitializeStats(1000, 1, 1);
            sentinel.TakeDamage(100, false, Vector2.zero);
            Check(Near((double)sentinel.CurrentHp, 1000 - 100 * 0.65 * 0.76),
                "Regional armor and elite armor multiply real delivered damage");
            sentinel.Expose(0.35f, 3f);
            var before = sentinel.CurrentHp;
            sentinel.TakeDamage(100, false, Vector2.zero);
            Check(Near((double)(before - sentinel.CurrentHp), 100 * 0.65 * 0.76 * 1.35),
                "Exposure still applies to the regional and elite damage calculation");
            var tint = sentinel.GetComponent<SpriteRenderer>().color;
            sentinel.SetEliteAffix(EliteAffix.Frenzied);
            Check(sentinel.RegionalVariantName == "TIDE SENTINEL" && sentinel.GetComponent<SpriteRenderer>().color == tint,
                "Changing an elite affix retains the species variant and region palette");
            sentinel.SetBoss(true);
            sentinel.InitializeStats(1000, 1, 1);
            sentinel.ConfigureBossAbility(41);
            Check(!sentinel.HasRegionalVariant && sentinel.RegionalVariantName == "" && sentinel.DamageTakenMultiplier == 1f,
                "Promoting an enemy to a boss clears regional armor and identity");
            _enemies.ClearEnemies();
            _stage.LoadProgress(2, 0, false);
            var fresh = _enemies.SpawnEnemy(BattleLane.Position(2));
            Check(fresh != null && !fresh.HasRegionalVariant && fresh.RegionalVariantName == ""
                && fresh.GetComponent<SpriteRenderer>().color == Color.white && fresh.DamageTakenMultiplier == 1f,
                "Pooled reuse in Frontier removes earlier regional color, name and armor");

            ValidateAttackSpeed(goblin);
            Debug.Log($"REGIONAL ENEMY VALIDATION PASSED: {_assertions} assertions; all five regions, real baked species, scaled stats, damage and armor, elite combinations, faster actual attacks and pool resets.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateMob(GameObject prefab, int stage, bool skeleton)
    {
        if (skeleton && stage == 1) stage = 2;
        _stage.LoadProgress(stage, 0, false);
        _enemies.SetEnemyPrefab(prefab);
        var enemy = _enemies.SpawnEnemy(BattleLane.Position(_hero.transform.position.x + 2));
        var variant = ExpeditionRegions.GetEnemyVariant(stage, skeleton);
        float hpMultiplier = variant.IsValid ? variant.HealthMultiplier : 1f;
        float atkMultiplier = variant.IsValid ? variant.AttackMultiplier : 1f;
        BigDouble expectedHp = 60 * BigDouble.Pow(1.18, stage - 1) * enemy.MobHealthMultiplier * hpMultiplier;
        BigDouble expectedAtk = 8 * BigDouble.Pow(1.12, stage - 1) * enemy.MobAttackMultiplier * atkMultiplier;
        Check(Near((double)(enemy.MaxHp / expectedHp), 1) && Near((double)(enemy.Atk / expectedAtk), 1),
            "Real spawns apply the expected health and attack multipliers at stage " + stage);
        Check(enemy.HasRegionalVariant == variant.IsValid && enemy.RegionalVariantName == (variant.Name ?? ""),
            "The real spawn identifies its region and species at stage " + stage);
        Check(enemy.GoldRewardMultiplier == enemy.MobGoldMultiplier && enemy.DiamondReward == 0 && !enemy.IsElite,
            "Regional variants retain the existing base gold, diamond and elite reward rules");
        Check(enemy.GetComponent<SpriteRenderer>().color == (variant.IsValid ? variant.Tint : Color.white),
            "The region palette is visible on the actual enemy sprite");
    }

    private static void ValidateAttackSpeed(GameObject goblin)
    {
        _stage.LoadProgress(31, 0, false);
        _enemies.SetEnemyPrefab(goblin);
        _hero.transform.position = BattleLane.Position(0);
        _hero.Heal(_hero.MaxHp);
        Set(_hero, "_protectionTimer", 0f);
        var raider = _enemies.SpawnEnemy(BattleLane.Position(BattleLane.MeleeDistance));
        raider.InitializeStats(10000, 10, 0);
        float recovery = 1.2f / 1.22f;
        var health = _hero.CurrentHp;
        raider.CentralizedUpdate(recovery - 0.002f, _hero.transform.position);
        Check(_hero.CurrentHp == health, "The regional raider cannot attack before its shortened interval");
        raider.CentralizedUpdate(0.004f, _hero.transform.position);
        Check(_hero.CurrentHp < health && Near((double)(health - _hero.CurrentHp), 10),
            "The regional raider attacks at its faster interval with unchanged per-hit damage");
        health = _hero.CurrentHp;
        raider.CentralizedUpdate(recovery - 0.003f, _hero.transform.position);
        Check(_hero.CurrentHp == health, "The faster regional interval remains enforced after the first strike");
        raider.CentralizedUpdate(0.004f, _hero.transform.position);
        Check(_hero.CurrentHp < health, "A second real regional melee attack uses the same shortened interval");
    }

    private static bool Near(double actual, double expected) => Math.Abs(actual - expected) < 0.0001;
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); _assertions++; }
    private static void Call(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
