using System;
using System.Reflection;
using BerserkIdle.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run in the isolated validation project, alongside the existing combat checks.
public static class SideScrollValidation
{
    private static int _assertions;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var enemies = new GameObject("Lane Enemies").AddComponent<EnemyManager>();
            Call(enemies, "Awake");
            var stage = new GameObject("Lane Stage").AddComponent<StageManager>();
            Call(stage, "Awake");
            var hero = new GameObject("Lane Hero").AddComponent<HeroController>();
            Call(hero, "Awake");
            enemies.SetHeroTransform(hero.transform);
            var prefab = new GameObject("Lane Enemy");
            prefab.AddComponent<EnemyController>();
            enemies.SetEnemyPrefab(prefab);
            Set(stage, "_bossPrefab", prefab);
            stage.LoadProgress(1, 0, false);

            hero.transform.position = new Vector3(0f, 5f, 0f);
            hero.Tick(0.25f);
            Check(hero.transform.position.x > 0f && hero.transform.position.y == BattleLane.GroundY,
                "The hero marches right on the ground while the lane is empty");
            float heroX = hero.transform.position.x;
            hero.Tick(-1f);
            Check(hero.transform.position.x == heroX, "Negative time cannot move the march backwards");
            enemies.Tick(1f);
            Check(enemies.AliveEnemyCount == 1 && enemies.ActiveEnemies[0].Position.x >= heroX + 6f,
                "Automatic waves enter ahead of the hero");
            Check(enemies.ActiveEnemies[0].Position.y == BattleLane.GroundY, "Automatic waves stand on the same ground");

            var enemy = enemies.ActiveEnemies[0];
            float enemyX = enemy.Position.x;
            enemy.CentralizedUpdate(0.25f, new Vector2(heroX, 8f));
            Check(enemy.Position.x < enemyX && enemy.Position.y == BattleLane.GroundY,
                "Enemy pursuit moves horizontally even when given an off-lane target position");
            hero.Tick(5f);
            Check(hero.transform.position.x <= enemy.Position.x - hero.GetComponent<HeroCombat>().AttackRange + 0.001f,
                "A long dash stops at melee range instead of crossing through its target");
            enemy.TakeDamage(1, false, Vector2.up);
            Check(enemy.Position.y == BattleLane.GroundY, "Vertical knockback cannot lift a living enemy off the lane");

            var second = enemies.SpawnEnemy(new Vector2(enemy.Position.x + 0.05f, 20f));
            enemies.Tick(0f);
            Check(second.Position.y == BattleLane.GroundY && second.Position.x - enemy.Position.x >= BattleLane.EnemySpacing - 0.001f,
                "Enemies form a spaced queue instead of stacking inside each other");
            enemies.ClearEnemies();
            stage.LoadProgress(2, 15, false);
            Check(stage.TryChallengeBoss(), "A completed side-view wave can start its boss encounter");
            Check(stage.CurrentBoss.Position.x > hero.transform.position.x && stage.CurrentBoss.Position.y == BattleLane.GroundY,
                "The boss enters from the right on the battle lane");

            var cameraObject = new GameObject("Lane Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.aspect = 9f / 16f;
            var follow = cameraObject.AddComponent<CameraFollow2D>();
            follow.Target = hero.transform;
            follow.ConfigureSideView();
            follow.SnapToTarget();
            Vector3 viewport = camera.WorldToViewportPoint(hero.transform.position);
            Check(viewport.x > 0.25f && viewport.x < 0.35f && viewport.y > 0.53f && viewport.y < 0.59f,
                "Portrait framing places the hero left of center with the ground above the skill bar");
            var world = new GameObject("Lane Scenery").AddComponent<SideScrollBattlefield>();
            world.EnsureEnvironment();
            int sceneryCount = world.GetComponentsInChildren<SpriteRenderer>().Length;
            Check(world.LayerCount == 4 && sceneryCount == 12, "All four scenery layers have three reusable tiles");
            world.UpdateLayers(10000f);
            Check(world.GetComponentsInChildren<SpriteRenderer>().Length == sceneryCount,
                "Long-distance scrolling reuses the scenery instead of creating new objects");
            Bounds ground = default;
            bool first = true;
            foreach (var renderer in world.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.name.StartsWith("Ground", StringComparison.Ordinal)) continue;
                if (first) { ground = renderer.bounds; first = false; }
                else ground.Encapsulate(renderer.bounds);
            }
            Check(ground.min.x < 9994f && ground.max.x > 10006f && Mathf.Abs(ground.max.y - BattleLane.GroundY) < 0.001f,
                "Recycled terrain still covers the viewport and meets the actors' ground line");
            ValidateRegions(world, stage, sceneryCount);
            Debug.Log($"SIDE SCROLL VALIDATION PASSED: {_assertions} assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateRegions(SideScrollBattlefield world, StageManager stage, int sceneryCount)
    {
        Check(ExpeditionRegions.RegionIndex(int.MinValue) == 0 && ExpeditionRegions.RegionIndex(0) == 0,
            "Invalid stages use the first expedition region");
        Check(ExpeditionRegions.RegionIndex(1) == 0 && ExpeditionRegions.RegionIndex(10) == 0
            && ExpeditionRegions.RegionIndex(11) == 1 && ExpeditionRegions.RegionIndex(20) == 1
            && ExpeditionRegions.RegionIndex(21) == 2 && ExpeditionRegions.RegionIndex(30) == 2
            && ExpeditionRegions.RegionIndex(31) == 3 && ExpeditionRegions.RegionIndex(40) == 3
            && ExpeditionRegions.RegionIndex(41) == 4 && ExpeditionRegions.RegionIndex(50) == 4
            && ExpeditionRegions.RegionIndex(51) == 0,
            "Regions change every ten stages and repeat after all five regions");
        Check(ExpeditionRegions.StageTitle(0) == "STAGE 1 — FRONTIER FOREST"
            && ExpeditionRegions.StageTitle(11) == "STAGE 11 — DUSK FOREST"
            && ExpeditionRegions.StageTitle(21) == "STAGE 21 — FROSTLANDS"
            && ExpeditionRegions.StageTitle(31) == "STAGE 31 — ASHEN BADLANDS"
            && ExpeditionRegions.StageTitle(41) == "STAGE 41 — SUNKEN RUINS",
            "Region titles describe the actual stage with a valid fallback");

        stage.LoadProgress(11, 0, false);
        Call(world, "Start");
        CheckRegion(world, 11, "Scenery initializes from an already restored stage");
        stage.LoadProgress(21, 0, false);
        CheckRegion(world, 21, "Stage events update every scenery layer to the next region");
        world.UpdateLayers(25000f);
        world.EnsureEnvironment();
        CheckRegion(world, 21, "Recycled scenery keeps its region after scrolling and repeated setup");
        stage.LoadProgress(31, 0, false);
        CheckRegion(world, 31, "Ashen Badlands uses its own four-layer landscape");
        stage.LoadProgress(41, 0, false);
        CheckRegion(world, 41, "Sunken Ruins uses its own four-layer landscape");
        world.UpdateLayers(60000f);
        CheckRegion(world, 41, "The new region survives long-distance tile recycling");
        stage.LoadProgress(51, 0, false);
        CheckRegion(world, 51, "Returning to the first region restores its original palette");
        Check(world.GetComponentsInChildren<SpriteRenderer>().Length == sceneryCount,
            "Region transitions reuse the existing scenery tiles");
    }

    private static void CheckRegion(SideScrollBattlefield world, int stage, string message)
    {
        ExpeditionRegion region = ExpeditionRegions.Get(stage);
        foreach (var tile in world.GetComponentsInChildren<SpriteRenderer>())
        {
            Color expected = tile.sprite.name == "Sky" ? region.Sky : tile.sprite.name == "Mountains" ? region.Mountains
                : tile.sprite.name == "Forest" ? region.Forest : region.Ground;
            Check(tile.color == expected && tile.sprite == Resources.Load<Sprite>(region.SceneryFolder + tile.sprite.name),
                message + ": " + tile.name);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _assertions++;
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
