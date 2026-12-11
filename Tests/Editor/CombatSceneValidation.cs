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
            var runtimeCompanion = new GameObject("Ranger(Clone)", typeof(CompanionController));
            var runtimePartyPanel = new GameObject("PartyPanel", typeof(RectTransform), typeof(PartyTabUI));
            var savedUI = new SerializedObject(UnityEngine.Object.FindObjectOfType<UIManager>());
            var trainingTab = (Button)savedUI.FindProperty("_tabTrainingBtn").objectReferenceValue;
            var runtimePartyTab = UnityEngine.Object.Instantiate(trainingTab, trainingTab.transform.parent);
            runtimePartyTab.name = "TabParty";
            var runtimeGoalsPanel = new GameObject("GoalsPanel", typeof(RectTransform), typeof(GoalsTabUI));
            var runtimeGoalsTab = UnityEngine.Object.Instantiate(trainingTab, trainingTab.transform.parent);
            runtimeGoalsTab.name = "TabGoals";
            var runtimeItemDetails = new GameObject("EquipmentDetailsPopup", typeof(RectTransform), typeof(EquipmentDetailsUI));
            var runtimeLoadouts = new GameObject("EquipmentLoadoutsPopup", typeof(RectTransform), typeof(EquipmentLoadoutsUI));
            var runtimeLoadoutsButton = new GameObject("InventoryLoadouts", typeof(RectTransform));
            runtimeLoadoutsButton.transform.SetParent(UnityEngine.Object.FindObjectsOfType<InventoryTabUI>(true).First().transform, false);
            var runtimeSearchControls = new[] { "InventoryToolbar", "InventorySearch", "InventoryResetFilters", "InventorySearchSummary", "InventoryEmptyState" }
                .Select(name => new GameObject(name, typeof(RectTransform))).ToArray();
            foreach (var control in runtimeSearchControls)
                control.transform.SetParent(UnityEngine.Object.FindObjectsOfType<InventoryTabUI>(true).First().transform, false);
            var runtimeGuide = new GameObject("AdventureGuide", typeof(RectTransform), typeof(AdventureGuideUI));
            var runtimeJournal = new GameObject("AdventureJournalPopup", typeof(RectTransform), typeof(AdventureJournalUI));
            var runtimeAuto = new GameObject("AutoTraining", typeof(RectTransform));
            runtimeAuto.transform.SetParent(UnityEngine.Object.FindObjectOfType<TrainingTabUI>().transform, false);
            var runtimeSkillTraining = new GameObject("SkillTrainingPopup", typeof(RectTransform), typeof(SkillTrainingUI));
            var runtimeSkillTrainingButton = new GameObject("SkillTraining", typeof(RectTransform));
            runtimeSkillTrainingButton.transform.SetParent(UnityEngine.Object.FindObjectOfType<TrainingTabUI>().transform, false);
            var effectOwner = new GameObject("Saved Effects", typeof(SkillVisuals), typeof(CombatEffects));
            var runtimePulse = new GameObject("Skill Pulse 0", typeof(LineRenderer));
            runtimePulse.transform.SetParent(effectOwner.transform, false);
            var runtimeEpic = new GameObject("EpicFX_Hit", typeof(ParticleSystem));
            runtimeEpic.transform.SetParent(effectOwner.transform, false);
            var runtimeFeedback = new GameObject("BattleFeedback", typeof(RectTransform), typeof(BattleFeedbackUI));
            var runtimeManualBadge = new GameObject("ManualSkillBadge", typeof(RectTransform));
            runtimeManualBadge.transform.SetParent(UnityEngine.Object.FindObjectOfType<SkillSlotUI>().transform, false);
            var runtimeAudio = new GameObject("Combat Audio", typeof(AudioManager));
            var runtimeSettings = new GameObject("AudioSettingsPanel", typeof(RectTransform), typeof(AudioSettingsPanelUI));
            var runtimeSettingsButton = new GameObject("SettingsButton", typeof(RectTransform));
            runtimeSettingsButton.transform.SetParent(UnityEngine.Object.FindObjectOfType<TopHeaderUI>().transform, false);
            var oldGhost = new GameObject("GhostFrame", typeof(SpriteRenderer));
            int removed = CombatDemoSetup.Prepare(scene);
            if (runtimeCompanion != null || runtimePartyPanel != null || runtimePartyTab != null || runtimeGoalsPanel != null
                || runtimeGoalsTab != null || runtimeItemDetails != null || runtimeLoadouts != null || runtimeLoadoutsButton != null
                || runtimeGuide != null || runtimeJournal != null || runtimeAuto != null || runtimeSkillTraining != null || runtimeSkillTrainingButton != null
                || runtimeSearchControls.Any(control => control != null) || runtimePulse != null || runtimeEpic != null || runtimeFeedback != null
                || runtimeManualBadge != null || runtimeAudio != null || runtimeSettings != null || runtimeSettingsButton != null
                || oldGhost != null || removed < 26)
                throw new Exception("Scene preparation must remove saved runtime companions, formation/goals controls, particles, feedback, skill pulses and afterimages.");
            if (effectOwner == null) throw new Exception("Cleaning skill pulses must preserve their owning gameplay object.");
            UnityEngine.Object.DestroyImmediate(effectOwner);
            int secondPass = CombatDemoSetup.Prepare(scene);
            if (secondPass != 0) throw new Exception("Scene preparation must be idempotent.");
            var roots = scene.GetRootGameObjects();
            var objects = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            if (objects.Any(tr => tr.name.EndsWith("(Clone)"))) throw new Exception("Saved gameplay clones remain.");
            if (objects.Any(tr => tr.GetComponent<CompanionController>() != null || tr.GetComponent<PartyTabUI>() != null
                || tr.GetComponent<GoalsTabUI>() != null || tr.GetComponent<EquipmentDetailsUI>() != null || tr.GetComponent<EquipmentLoadoutsUI>() != null || tr.GetComponent<AdventureGuideUI>() != null
                || tr.GetComponent<SkillTrainingUI>() != null || tr.GetComponent<AdventureJournalUI>() != null
                || tr.GetComponent<AudioSettingsPanelUI>() != null || tr.name == "Combat Audio" || tr.name == "SettingsButton"
                || tr.name == "TabParty" || tr.name == "TabGoals"))
                throw new Exception("Runtime formation/goals objects must be recreated once on play, not stored in the scene.");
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
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize
                || scaler.screenMatchMode != CanvasScaler.ScreenMatchMode.Expand)
                throw new Exception("The portrait HUD must retain enough logical space for fixed-height controls in short Game views.");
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
                    .Any(item => string.IsNullOrEmpty(item.VisualRootPath) || item.VisualRootPath.StartsWith("Rider/", StringComparison.Ordinal)
                        || item.VisualParts.Length == 0
                        || item.VisualParts.Any(part => part == null || string.IsNullOrEmpty(part.rendererPath)
                            || part.rendererPath.StartsWith("Rider/", StringComparison.Ordinal))))
                throw new Exception("The full equipment library must contain every sprite variant with a working character visual.");
            string[] rootCategories = { "helmet", "armor", "shield", "offhand", "mount" };
            foreach (string category in rootCategories)
                if (!equipmentDatabase.items.Any(item => item.itemId.StartsWith("collection_" + category + "_", StringComparison.Ordinal)))
                    throw new Exception("Root-relative equipment category was skipped: " + category);
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                var companion = Resources.Load<CompanionController>("Party/" + role);
                if (companion == null) throw new Exception("Missing deployable companion prefab: " + role);
                RequireReference(companion, "_weapon");
                RequireReference(companion, "_headgear");
                RequireReference(companion, "_outfit");
                RequireReference(companion, "_animator");
                var animator = companion.GetComponentInChildren<Animator>();
                if (animator == null || animator.runtimeAnimatorController == null
                    || companion.GetComponent<BerserkIdle.Equipment.HeroEquipmentView>() == null)
                    throw new Exception("Companion needs an animated equipment view: " + role);
            }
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
            if (!TMP_Settings.defaultFontAsset.HasCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 · — +%/!:"))
                throw new Exception("English UI font coverage is incomplete.");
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
