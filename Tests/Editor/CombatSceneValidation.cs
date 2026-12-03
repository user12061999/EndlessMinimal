using System;
using System.Linq;
using BerserkIdle.Combat;
using BerserkIdle.Editor;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using BerserkIdle.UI;
using BerserkIdle.Animation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class CombatSceneValidation
{
    public static void Run()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath);
            int removed = CombatDemoSetup.Prepare(scene);
            int secondPass = CombatDemoSetup.Prepare(scene);
            if (secondPass != 0) throw new Exception("Scene preparation must be idempotent.");
            var roots = scene.GetRootGameObjects();
            var objects = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            if (objects.Any(tr => tr.name.EndsWith("(Clone)"))) throw new Exception("Saved gameplay clones remain.");
            foreach (var tr in objects)
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) > 0)
                    throw new Exception("Missing script: " + tr.name);

            var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
            var stats = UnityEngine.Object.FindObjectOfType<StatManager>();
            var skills = UnityEngine.Object.FindObjectOfType<SkillManager>();
            RequireReference(stats, "_heroCombat", hero.GetComponent<HeroCombat>());
            RequireReference(skills, "_hero", hero);
            var training = objects.Select(tr => tr.GetComponent<TrainingTabUI>()).First(item => item != null);
            RequireReference(training, "_purchaseModeBtn");
            var boss = UnityEngine.Object.FindObjectOfType<BossHealthBarUI>();
            RequireReference(boss, "_autoBossBtn");
            RequireReference(boss, "_challengeBossBtn");
            RequireReference(boss, "_encounterText");
            var offline = objects.Select(tr => tr.GetComponent<OfflineRewardPopupUI>()).First(item => item != null);
            if (offline.GetComponent<Canvas>() == null) throw new Exception("Offline listener must survive hiding its dialog.");
            var canvas = offline.GetComponent<Canvas>();
            if (canvas.renderMode != RenderMode.ScreenSpaceCamera || canvas.worldCamera == null)
                throw new Exception("HUD must render through the gameplay camera in the standalone preview.");
            if (canvas.sortingOrder < UIManager.HudSortingOrder)
                throw new Exception("HUD dialogs must render above world-space health bars and effects.");
            var cameraFollow = UnityEngine.Object.FindObjectOfType<CameraFollow2D>();
            if (cameraFollow == null || !cameraFollow.GetComponent<Camera>().orthographic
                || Mathf.Abs(cameraFollow.GetComponent<Camera>().orthographicSize - BattleLane.CameraSize) > 0.01f)
                throw new Exception("The portrait camera must frame the side-view battle lane.");
            var battlefield = UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>();
            if (battlefield == null || battlefield.LayerCount != 4 || battlefield.GetComponentsInChildren<SpriteRenderer>().Length != 12)
                throw new Exception("The side-view battlefield needs four reusable scenery layers.");
            if (Mathf.Abs(hero.transform.position.y - BattleLane.GroundY) > 0.001f
                || UnityEngine.Object.FindObjectsOfType<MapChunkLooper>().Any(map => map.gameObject.activeInHierarchy))
                throw new Exception("The hero must stand on the side-view ground with the overhead map hidden.");
            if (new SerializedObject(hero).FindProperty("_visualScale").floatValue > 0.7f
                || new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab")
                    .GetComponent<EnemyController>()).FindProperty("_visualScale").floatValue < 1.4f
                || new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Boss.prefab")
                    .GetComponent<EnemyController>()).FindProperty("_bossVisualScale").floatValue > 1.8f)
                throw new Exception("Hero and mob sizes should be balanced without inflating the boss.");
            var inventory = objects.Select(tr => tr.GetComponent<InventoryTabUI>()).First(item => item != null);
            var inventoryScroll = inventory != null ? inventory.GetComponent<ScrollRect>() : null;
            var itemContent = inventory != null ? GetTransform(inventory, "_itemsContainer") : null;
            var inventoryGrid = itemContent != null ? itemContent.GetComponent<GridLayoutGroup>() : null;
            if (inventoryScroll == null || !inventoryScroll.vertical || inventoryScroll.horizontal
                || inventoryScroll.viewport != inventory.transform || inventoryScroll.content != itemContent
                || inventoryScroll.verticalScrollbar == null
                || inventory.GetComponent<RectMask2D>() == null
                || inventoryGrid == null || inventoryGrid.constraint != GridLayoutGroup.Constraint.FixedColumnCount
                || inventoryGrid.constraintCount != 1
                || itemContent.GetComponent<ContentSizeFitter>() == null)
                throw new Exception($"Equipment inventory setup is incomplete: scroll={inventoryScroll != null}, "
                    + $"vertical={inventoryScroll != null && inventoryScroll.vertical}, "
                    + $"horizontal={inventoryScroll != null && inventoryScroll.horizontal}, "
                    + $"viewport={inventoryScroll != null && inventoryScroll.viewport == inventory.transform}, "
                    + $"content={inventoryScroll != null && inventoryScroll.content == itemContent}, "
                    + $"scrollbar={inventoryScroll != null && inventoryScroll.verticalScrollbar != null}, "
                    + $"mask={inventory != null && inventory.GetComponent<RectMask2D>() != null}, "
                    + $"grid={inventoryGrid != null} constraint={inventoryGrid?.constraint} columns={inventoryGrid?.constraintCount}, "
                    + $"fitter={itemContent != null && itemContent.GetComponent<ContentSizeFitter>() != null}.");
            var equipmentDatabase = AssetDatabase.LoadAssetAtPath<BerserkIdle.Equipment.EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
            if (equipmentDatabase == null || equipmentDatabase.items.Count < 300
                || equipmentDatabase.items.Any(item => item == null || string.IsNullOrEmpty(item.itemId))
                || equipmentDatabase.items.Select(item => item.itemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != equipmentDatabase.items.Count
                || equipmentDatabase.items.Where(item => item.itemId.StartsWith("collection_", StringComparison.Ordinal))
                    .Any(item => string.IsNullOrEmpty(item.visualRootPath) || item.visualRootPath.StartsWith("Rider/", StringComparison.Ordinal)
                        || item.visualParts == null || item.visualParts.Length == 0
                        || item.visualParts.Any(part => part == null || string.IsNullOrEmpty(part.rendererPath)
                            || part.rendererPath.StartsWith("Rider/", StringComparison.Ordinal))))
                throw new Exception("The full equipment library must contain every sprite variant with a working character visual.");
            string[] rootCategories = { "helmet", "armor", "shield", "offhand", "mount" };
            foreach (string category in rootCategories)
                if (!equipmentDatabase.items.Any(item => item.itemId.StartsWith("collection_" + category + "_", StringComparison.Ordinal)))
                    throw new Exception("Root-relative equipment category was skipped: " + category);
            var cardPrefab = AssetDatabase.LoadAssetAtPath<ItemCardUI>("Assets/_Project/Prefabs/ItemCard.prefab");
            if (cardPrefab == null || GetTransform(cardPrefab, "_nameText").GetComponent<RectTransform>().rect.width < 400f
                || GetTransform(cardPrefab, "_statText").GetComponent<RectTransform>().rect.height < 100f)
                throw new Exception("Equipment cards need distinct, readable title and stat areas.");
            if (objects.Count(tr => tr.name == "PurchaseMode") != 1) throw new Exception("Duplicate purchase controls.");
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/BakedEnemies" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var animator = prefab.GetComponent<SimpleSpriteAnimator>();
                if (animator == null || animator.AnimationData == null) throw new Exception(prefab.name + " has no animation data.");
                foreach (string clip in new[] { "Walk", "Attack", "Dead1" })
                    if (!animator.AnimationData.TryGetClip(clip, out var animation) || animation.frames.Length == 0 || animation.frames.Any(frame => frame == null))
                        throw new Exception(prefab.name + " is missing animation frames for " + clip);
            }
            foreach (string enemy in new[] { "Goblin", "Skeleton", "Boss" })
            {
                var firstWalk = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/BakedEnemies/" + enemy + "_Sheet.png")
                    .OfType<Sprite>().First(sprite => sprite.name == enemy + "_Walk_0");
                float expectedPivot = enemy == "Goblin" ? 0.11f : 0.18f;
                if (Mathf.Abs(firstWalk.pivot.y / firstWalk.rect.height - expectedPivot) > 0.001f)
                    throw new Exception(enemy + " must use its visible feet as the side-view ground pivot.");
            }
            if (!TMP_Settings.defaultFontAsset.HasCharacters("Tiếng Việt: NÂNG CẤP, HẾT GIỜ, thử lại, hồi sinh, ĐÃ TỐI ĐA"))
                throw new Exception("Vietnamese font coverage is incomplete.");
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"SCENE VALIDATION PASSED: removed {removed} runtime objects; controls wired; repeated setup stable.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static Transform GetTransform(UnityEngine.Object target, string field)
    {
        UnityEngine.Object value = new SerializedObject(target).FindProperty(field).objectReferenceValue;
        if (value is Component component) return component.transform;
        if (value is GameObject gameObject) return gameObject.transform;
        return null;
    }

    private static void RequireReference(UnityEngine.Object target, string field, UnityEngine.Object expected = null)
    {
        var value = new SerializedObject(target).FindProperty(field).objectReferenceValue;
        if (value == null || (expected != null && value != expected)) throw new Exception(target.name + "." + field + " is not wired.");
    }
}
