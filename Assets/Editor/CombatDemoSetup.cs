using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEditor.U2D.Sprites;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using BerserkIdle.UI;

namespace BerserkIdle.Editor
{
    /// <summary>Repairs saved runtime leftovers and wires the playable demo's controls.</summary>
    public static class CombatDemoSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/CombatDemo.unity";

        [MenuItem("Berserk Idle/Prepare Combat Demo")]
        private static void PrepareCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                Debug.LogWarning("Open CombatDemo before preparing its gameplay controls.");
                return;
            }
            int removed = Prepare(scene);
            Debug.Log($"[CombatDemo] Ready. Removed {removed} saved runtime objects. Save the scene to keep these changes.");
        }

        public static int Prepare(Scene scene)
        {
            if (!scene.IsValid() || scene.path != ScenePath)
                throw new ArgumentException("Expected the CombatDemo scene.");

            Undo.SetCurrentGroupName("Prepare Combat Demo");
            EquipmentCollectionBuilder.EnsureCollection();
            CombatPresentationBuilder.Ensure();
            CompanionBuilder.EnsurePrefabs();
            ConfigureUIFont();
            int removed = RemoveRuntimeObjects(scene);
            HeroController hero = Find<HeroController>(scene);
            StatManager stats = Find<StatManager>(scene);
            SkillManager skills = Find<SkillManager>(scene);
            EnemyManager enemies = Find<EnemyManager>(scene);
            TrainingTabUI training = Find<TrainingTabUI>(scene);
            BossHealthBarUI boss = Find<BossHealthBarUI>(scene);
            if (hero == null || stats == null || skills == null || enemies == null || training == null || boss == null)
                throw new InvalidOperationException("CombatDemo is missing a required gameplay component.");

            Assign(stats, "_heroCombat", hero.GetComponent<HeroCombat>());
            Assign(stats, "_equipmentView", hero.GetComponent<HeroEquipmentView>());
            Assign(skills, "_hero", hero);
            Assign(skills, "_heroCombat", hero.GetComponent<HeroCombat>());
            var skillData = new SerializedObject(skills);
            var equippedSkills = skillData.FindProperty("_equippedSkills");
            equippedSkills.arraySize = SkillManager.MaxSkillSlots;
            string[] advancedSkills = { "SK_BladeStorm", "SK_BerserkRoar" };
            for (int i = 0; i < advancedSkills.Length; i++)
                if (equippedSkills.GetArrayElementAtIndex(i + 4).objectReferenceValue == null)
                    equippedSkills.GetArrayElementAtIndex(i + 4).objectReferenceValue = AssetDatabase.LoadAssetAtPath<SkillDataSO>(
                        "Assets/_Project/Data/Skills/" + advancedSkills[i] + ".asset");
            skillData.ApplyModifiedProperties();
            Assign(enemies, "_heroTransform", hero.transform);
            var enemyData = new SerializedObject(enemies);
            enemyData.FindProperty("_maxAliveEnemies").intValue = 12;
            enemyData.FindProperty("_spawnInterval").floatValue = 0.85f;
            enemyData.FindProperty("_spawnDistanceMin").floatValue = 6f;
            enemyData.FindProperty("_spawnDistanceMax").floatValue = 8f;
            var enemyPrefabs = enemyData.FindProperty("_enemyPrefabs");
            if (enemyPrefabs.arraySize == 0)
            {
                enemyPrefabs.arraySize = 2;
                enemyPrefabs.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab");
                enemyPrefabs.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Skeleton.prefab");
            }
            enemyData.ApplyModifiedProperties();
            CameraFollow2D follow = Find<CameraFollow2D>(scene);
            if (follow != null)
            {
                Undo.RecordObject(follow, "Frame the side-view battlefield");
                Undo.RecordObject(follow.GetComponent<Camera>(), "Frame the side-view battlefield");
                follow.ConfigureSideView();
                EditorUtility.SetDirty(follow);
                EditorUtility.SetDirty(follow.GetComponent<Camera>());
                Undo.RecordObject(follow.transform, "Position the side-view camera");
                follow.transform.position = new Vector3(hero.transform.position.x + BattleLane.CameraSize * (9f / 16f) * 0.42f,
                    -BattleLane.CameraSize * 0.12f, -10f);
            }
            Undo.RecordObject(hero.transform, "Place the hero on the battle lane");
            hero.transform.position = BattleLane.Position(hero.transform.position.x);
            var battlefield = Find<SideScrollBattlefield>(scene);
            if (battlefield == null)
            {
                var world = new GameObject("SideScroll Battlefield");
                SceneManager.MoveGameObjectToScene(world, scene);
                battlefield = world.AddComponent<SideScrollBattlefield>();
                Undo.RegisterCreatedObjectUndo(world, "Create the side-view landscape");
            }
            battlefield.EnsureEnvironment();
            foreach (var map in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapChunkLooper>(true)))
            {
                Undo.RecordObject(map.gameObject, "Hide the overhead map");
                map.gameObject.SetActive(false);
            }
            ConfigureEnemyFeet("Goblin", 0.11f);
            ConfigureEnemyFeet("Skeleton", 0.18f);
            ConfigureEnemyFeet("Boss", 0.18f);
            ConfigureEnemySize("Goblin", 1.9f, 1.65f);
            ConfigureEnemySize("Skeleton", 1.9f, 1.65f);
            ConfigureEnemySize("Boss", 1.9f, 1.65f);

            InventoryTabUI inventory = Find<InventoryTabUI>(scene);
            if (inventory == null) throw new InvalidOperationException("CombatDemo is missing its inventory UI.");
            SetupInventoryScroll(inventory);
            GachaTabUI gachaTab = Find<GachaTabUI>(scene);
            SetupGachaResultsScroll(gachaTab);

            var trainingData = new SerializedObject(training);
            var templateButton = (Button)trainingData.FindProperty("_atkUpgradeBtn").objectReferenceValue;
            var templateText = (TextMeshProUGUI)trainingData.FindProperty("_atkCostText").objectReferenceValue;
            string[] upgradeFields = { "_atkUpgradeBtn", "_hpUpgradeBtn", "_critUpgradeBtn" };
            for (int i = 0; i < upgradeFields.Length; i++)
            {
                var row = (RectTransform)((Button)trainingData.FindProperty(upgradeFields[i]).objectReferenceValue).transform.parent;
                Undo.RecordObject(row, "Make room for bulk training controls");
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -5 - i * 160);
                row.sizeDelta = new Vector2(980, 140);
            }
            foreach (string field in new[] { "_atkCostText", "_hpCostText", "_critCostText" })
            {
                var costText = (TextMeshProUGUI)trainingData.FindProperty(field).objectReferenceValue;
                costText.enableAutoSizing = true;
                costText.fontSizeMin = 18;
                costText.fontSizeMax = 30;
            }
            Button purchase = ButtonAt(training.transform, "PurchaseMode", templateButton, templateText,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(-5, 5), new Vector2(260, 60));
            Assign(training, "_purchaseModeBtn", purchase);
            Assign(training, "_purchaseModeText", purchase.GetComponentInChildren<TextMeshProUGUI>());
            purchase.GetComponentInChildren<TextMeshProUGUI>().text = "BUY: x1";
            TextMeshProUGUI hint = LabelAt(training.transform, "PurchaseHint", templateText,
                Vector2.zero, Vector2.zero, new Vector2(15, 5), new Vector2(650, 60));
            hint.text = "Choose x1 / x10 / Max\nBuy as many levels as your gold allows";
            hint.alignment = TextAlignmentOptions.Left;
            hint.fontSizeMax = 24;

            SkillBarUI skillBar = Find<SkillBarUI>(scene);
            TextMeshProUGUI feedback = LabelAt(skillBar.transform, "CastFeedback", templateText,
                new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(900, 40));
            feedback.text = "";
            feedback.fontSizeMax = 26;
            Assign(skillBar, "_castFeedbackText", feedback);
            foreach (SkillSlotUI slot in skillBar.GetComponentsInChildren<SkillSlotUI>(true))
            {
                var slotData = new SerializedObject(slot);
                var overlay = (Image)slotData.FindProperty("_cooldownOverlay").objectReferenceValue;
                var cooldown = (TextMeshProUGUI)slotData.FindProperty("_cooldownText").objectReferenceValue;
                var icon = (Image)slotData.FindProperty("_icon").objectReferenceValue;
                foreach (RectTransform rect in new[] { overlay.rectTransform, cooldown.rectTransform, icon.rectTransform })
                {
                    Undo.RecordObject(rect, "Fit skill visuals inside the slot");
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = Vector2.zero;
                }
                Undo.RecordObject(overlay, "Use a radial skill cooldown");
                // A sprite is required: Image draws a full quad when its sprite is null.
                overlay.sprite = templateButton.GetComponent<Image>().sprite;
                overlay.type = Image.Type.Filled;
                overlay.fillMethod = Image.FillMethod.Radial360;
                overlay.fillOrigin = (int)Image.Origin360.Top;
                overlay.fillAmount = 0;
                overlay.color = new Color(0, 0, 0, 0.7f);
                overlay.raycastTarget = false;
                cooldown.raycastTarget = false;
                cooldown.enableAutoSizing = true;
                cooldown.fontSizeMin = 24;
                cooldown.fontSizeMax = 26;
                cooldown.rectTransform.anchorMin = cooldown.rectTransform.anchorMax = new Vector2(0.5f, 0);
                cooldown.rectTransform.pivot = new Vector2(0.5f, 0);
                cooldown.rectTransform.anchoredPosition = new Vector2(0, 2);
                cooldown.rectTransform.sizeDelta = new Vector2(86, 26);
                TextMeshProUGUI label = LabelAt(slot.transform, "SkillName", templateText,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(86, 68));
                label.fontSizeMin = 14;
                label.fontSizeMax = 22;
                label.color = Color.white;
                label.text = "SKILL";
                label.transform.SetAsLastSibling();
                cooldown.transform.SetAsLastSibling();
                Assign(slot, "_skillLabel", label);
            }

            var bossData = new SerializedObject(boss);
            var waveText = (TextMeshProUGUI)bossData.FindProperty("_waveProgressText").objectReferenceValue;
            waveText.rectTransform.anchorMin = new Vector2(0.05f, 0.7f);
            waveText.rectTransform.anchorMax = new Vector2(0.95f, 0.7f);
            waveText.rectTransform.sizeDelta = new Vector2(0, 40);
            waveText.enableAutoSizing = true;
            waveText.fontSizeMin = 18;
            waveText.fontSizeMax = 28;
            var bossName = (TextMeshProUGUI)bossData.FindProperty("_bossNameText").objectReferenceValue;
            bossName.rectTransform.anchorMin = new Vector2(0.02f, 0.7f);
            bossName.rectTransform.anchorMax = new Vector2(0.78f, 0.7f);
            bossName.rectTransform.anchoredPosition = Vector2.zero;
            bossName.rectTransform.sizeDelta = new Vector2(0, 40);
            bossName.enableAutoSizing = true;
            bossName.fontSizeMin = 18;
            bossName.fontSizeMax = 28;
            Transform header = boss.transform.parent;
            Button auto = ButtonAt(header, "AutoBoss", templateButton, templateText,
                new Vector2(0.08f, 1), new Vector2(0, 0.5f), new Vector2(0, -285), new Vector2(330, 50));
            Button challenge = ButtonAt(header, "ChallengeBoss", templateButton, templateText,
                new Vector2(0.92f, 1), new Vector2(1, 0.5f), new Vector2(0, -285), new Vector2(360, 50));
            TextMeshProUGUI encounter = LabelAt(header, "EncounterMessage", waveText,
                new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(940, 58));
            encounter.text = "";
            encounter.fontSizeMax = 29;
            auto.GetComponentInChildren<TextMeshProUGUI>().text = "AUTO BOSS: ON";
            challenge.GetComponentInChildren<TextMeshProUGUI>().text = "PREPARING: 0/15";
            Assign(boss, "_autoBossBtn", auto);
            Assign(boss, "_autoBossText", auto.GetComponentInChildren<TextMeshProUGUI>());
            Assign(boss, "_challengeBossBtn", challenge);
            Assign(boss, "_challengeBossText", challenge.GetComponentInChildren<TextMeshProUGUI>());
            Assign(boss, "_encounterText", encounter);

            // Keep the listener alive while its dialog is hidden.
            OfflineRewardPopupUI offline = Find<OfflineRewardPopupUI>(scene);
            Canvas canvas = Find<UIManager>(scene).GetComponent<Canvas>();
            // Render the HUD through the same camera in Editor and the standalone preview.
            Undo.RecordObject(canvas, "Connect the HUD to the gameplay camera");
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = follow != null ? follow.GetComponent<Camera>() : Find<Camera>(scene);
            canvas.planeDistance = 1f;
            canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, UIManager.HudSortingOrder);
            EditorUtility.SetDirty(canvas);
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                Undo.RecordObject(scaler, "Keep portrait HUD controls separate at every aspect ratio");
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                EditorUtility.SetDirty(scaler);
            }
            if (offline != null && offline.gameObject != canvas.gameObject)
            {
                var listener = Undo.AddComponent<OfflineRewardPopupUI>(canvas.gameObject);
                EditorUtility.CopySerialized(offline, listener);
                Undo.DestroyObjectImmediate(offline);
            }
            foreach (var label in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (label.transform.parent == null || label.transform.parent.name != "Card"
                    || label.transform.parent.parent == null || label.transform.parent.parent.name != "OfflineRewardPopup") continue;
                RectTransform rect = label.rectTransform;
                Undo.RecordObject(rect, "Fit offline rewards inside the dialog");
                rect.anchorMin = new Vector2(0.08f, label.name == "Title" ? 0.72f : label.name == "Duration" ? 0.49f : 0.29f);
                rect.anchorMax = new Vector2(0.92f, label.name == "Title" ? 0.95f : label.name == "Duration" ? 0.69f : 0.48f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.zero;
                label.enableAutoSizing = true;
                label.fontSizeMin = 24;
                label.fontSizeMax = label.name == "Title" ? 40 : 36;
                if (label.name == "Title") label.text = "OFFLINE REWARDS";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return removed;
        }

        private static void SetupInventoryScroll(InventoryTabUI inventory)
        {
            SerializedObject inventoryData = new SerializedObject(inventory);
            Transform itemsContainer = inventoryData.FindProperty("_itemsContainer").objectReferenceValue as Transform;
            if (itemsContainer == null) throw new InvalidOperationException("The inventory item grid is not assigned.");

            var scroll = inventory.GetComponent<ScrollRect>();
            if (scroll == null) scroll = Undo.AddComponent<ScrollRect>(inventory.gameObject);
            Undo.RecordObject(scroll, "Add scrolling to the equipment inventory");
            scroll.content = itemsContainer as RectTransform;
            scroll.viewport = inventory.transform as RectTransform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 34f;

            var mask = inventory.GetComponent<RectMask2D>();
            if (mask == null) Undo.AddComponent<RectMask2D>(inventory.gameObject);

            var grid = itemsContainer.GetComponent<GridLayoutGroup>();
            if (grid == null) throw new InvalidOperationException("The inventory grid is missing its GridLayoutGroup.");
            Undo.RecordObject(grid, "Display equipment in readable full-width rows");
            grid.startAxis = GridLayoutGroup.Axis.Vertical;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 1;
            grid.padding = new RectOffset(18, 18, 92, 16);
            grid.spacing = new Vector2(0f, 14f);
            grid.cellSize = new Vector2(920f, 242f);

            var fitter = itemsContainer.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = Undo.AddComponent<ContentSizeFitter>(itemsContainer.gameObject);
            Undo.RecordObject(fitter, "Fit equipment list to its scroll area");
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform trackRect = inventory.transform.Find("InventoryScrollbar") as RectTransform;
            if (trackRect == null)
            {
                var trackObject = new GameObject("InventoryScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
                Undo.RegisterCreatedObjectUndo(trackObject, "Add an equipment list scrollbar");
                trackObject.layer = inventory.gameObject.layer;
                trackObject.transform.SetParent(inventory.transform, false);
                trackRect = trackObject.GetComponent<RectTransform>();
                trackRect.anchorMin = new Vector2(1f, 0f);
                trackRect.anchorMax = new Vector2(1f, 1f);
                trackRect.pivot = new Vector2(1f, 0.5f);
                trackRect.anchoredPosition = new Vector2(-8f, 0f);
                trackRect.sizeDelta = new Vector2(10f, -20f);

                Image trackImage = trackObject.GetComponent<Image>();
                trackImage.color = new Color(0.06f, 0.06f, 0.08f, 0.38f);
                var handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(handleObject, "Add an equipment scrollbar handle");
                handleObject.layer = inventory.gameObject.layer;
                handleObject.transform.SetParent(trackRect, false);
                RectTransform handleRect = handleObject.GetComponent<RectTransform>();
                handleRect.anchorMin = Vector2.zero;
                handleRect.anchorMax = Vector2.one;
                handleRect.sizeDelta = new Vector2(-4f, -4f);
                Image handleImage = handleObject.GetComponent<Image>();
                handleImage.color = new Color(0.88f, 0.81f, 0.67f, 0.88f);

                Scrollbar bar = trackObject.GetComponent<Scrollbar>();
                bar.handleRect = handleRect;
                bar.targetGraphic = handleImage;
                bar.direction = Scrollbar.Direction.TopToBottom;
                bar.size = 0.22f;
                scroll.verticalScrollbar = bar;
                EditorUtility.SetDirty(bar);
            }
            else
            {
                Scrollbar bar = trackRect.GetComponent<Scrollbar>();
                if (bar != null) scroll.verticalScrollbar = bar;
            }
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var contentRect = itemsContainer as RectTransform;
            if (contentRect != null)
            {
                Undo.RecordObject(contentRect, "Anchor the equipment list to the inventory viewport");
                contentRect.anchorMin = new Vector2(0f, 1f);
                contentRect.anchorMax = new Vector2(1f, 1f);
                contentRect.pivot = new Vector2(0.5f, 1f);
                contentRect.anchoredPosition = Vector2.zero;
                contentRect.sizeDelta = new Vector2(0f, 0f);
            }

            inventoryData.FindProperty("_scrollRect").objectReferenceValue = scroll;
            inventoryData.ApplyModifiedProperties();
        }

        private static void ConfigureEnemyFeet(string enemy, float pivotY)
        {
            var importer = AssetImporter.GetAtPath("Assets/_Project/BakedEnemies/" + enemy + "_Sheet.png") as TextureImporter;
            if (importer == null) return;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var sprites = provider.GetSpriteRects();
            bool changed = false;
            for (int i = 0; i < sprites.Length; i++)
            {
                if (Mathf.Abs(sprites[i].pivot.y - pivotY) < 0.001f) continue;
                sprites[i].alignment = SpriteAlignment.Custom;
                sprites[i].pivot = new Vector2(sprites[i].pivot.x, pivotY);
                changed = true;
            }
            if (!changed) return;
            provider.SetSpriteRects(sprites);
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void ConfigureEnemySize(string enemy, float mobScale, float bossScale)
        {
            string path = "Assets/_Project/BakedEnemies/Enemy_" + enemy + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            var data = new SerializedObject(prefab.GetComponent<EnemyController>());
            data.FindProperty("_visualScale").floatValue = mobScale;
            data.FindProperty("_bossVisualScale").floatValue = bossScale;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SavePrefabAsset(prefab);
        }

        private static void SetupGachaResultsScroll(GachaTabUI gacha)
        {
            if (gacha == null) return;
            SerializedObject gachaData = new SerializedObject(gacha);
            Transform results = gachaData.FindProperty("_resultContainer").objectReferenceValue as Transform;
            if (results == null) throw new InvalidOperationException("The gacha result grid is not assigned.");

            var grid = results.GetComponent<GridLayoutGroup>();
            if (grid == null) throw new InvalidOperationException("The gacha result grid is missing its GridLayoutGroup.");
            Undo.RecordObject(grid, "Fit grouped gacha rewards in the result dialog");
            grid.cellSize = new Vector2(300f, 165f);
            grid.spacing = new Vector2(15f, 15f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
        }

        private static void ConfigureUIFont()
        {
            const string path = "Assets/_Project/Data/VietnameseUI.asset";
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
                font = TMP_FontAsset.CreateFontAsset(source, 64, 8, GlyphRenderMode.SDFAA, 2048, 2048);
                font.name = "VietnameseUI";
                string characters = new string(Enumerable.Range(32, 95).Concat(Enumerable.Range(160, 432))
                    .Concat(Enumerable.Range(0x1E00, 256)).Concat(Enumerable.Range(0x2010, 32))
                    .Select(code => (char)code).ToArray());
                font.TryAddCharacters(characters, out string missing);
                if (!font.HasCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 · — +%/!:"))
                    throw new InvalidOperationException("UI font atlas could not be generated. Run scene preparation with graphics enabled.");
                font.atlasPopulationMode = AtlasPopulationMode.Static;
                AssetDatabase.CreateAsset(font, path);
                AssetDatabase.AddObjectToAsset(font.material, font);
                foreach (Texture2D atlas in font.atlasTextures) AssetDatabase.AddObjectToAsset(atlas, font);
                EditorUtility.SetDirty(font);
            }
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            var data = new SerializedObject(settings);
            data.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            data.ApplyModifiedProperties();
            if (!TMP_Settings.fallbackFontAssets.Contains(font)) TMP_Settings.fallbackFontAssets.Add(font);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static int RemoveRuntimeObjects(Scene scene)
        {
            var candidates = new HashSet<GameObject>();
            UIManager ui = Find<UIManager>(scene);
            var uiData = ui != null ? new SerializedObject(ui) : null;
            var trainingTab = uiData != null ? uiData.FindProperty("_tabTrainingBtn").objectReferenceValue as Button : null;
            foreach (Transform tr in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
            {
                bool poolRoot = tr.name.StartsWith("[Pool] ", StringComparison.Ordinal)
                    && tr.parent != null && tr.parent.GetComponent<PoolManager>() != null;
                bool clone = tr.name.EndsWith("(Clone)", StringComparison.Ordinal)
                    && (tr.GetComponent<EnemyController>() != null || tr.GetComponent<DamagePopup>() != null
                        || tr.GetComponent<GoldCoinDrop>() != null || tr.GetComponent<ItemCardUI>() != null
                        || tr.GetComponent<CompanionController>() != null);
                bool partyPanel = tr.GetComponent<PartyTabUI>() != null;
                bool partyTab = trainingTab != null && tr.parent == trainingTab.transform.parent && tr.name == "TabParty";
                bool goalsPanel = tr.GetComponent<GoalsTabUI>() != null;
                bool goalsTab = trainingTab != null && tr.parent == trainingTab.transform.parent && tr.name == "TabGoals";
                bool itemDetails = tr.GetComponent<EquipmentDetailsUI>() != null;
                bool equipmentLoadouts = tr.GetComponent<EquipmentLoadoutsUI>() != null;
                bool loadoutsButton = tr.name == "InventoryLoadouts" && tr.parent != null && tr.parent.GetComponent<InventoryTabUI>() != null;
                bool adventureGuide = tr.GetComponent<AdventureGuideUI>() != null;
                bool adventureJournal = tr.GetComponent<AdventureJournalUI>() != null;
                bool automaticTraining = tr.name == "AutoTraining" && tr.parent != null && tr.parent.GetComponent<TrainingTabUI>() != null;
                bool skillTraining = tr.GetComponent<SkillTrainingUI>() != null
                    || (tr.name == "SkillTraining" && tr.parent != null && tr.parent.GetComponent<TrainingTabUI>() != null);
                bool qualityFilter = tr.name == "InventoryQualityFilter" && tr.parent != null
                    && tr.parent.GetComponent<InventoryTabUI>() != null;
                bool inventorySearch = (tr.name == "InventoryToolbar" || tr.name == "InventorySearch" || tr.name == "InventoryResetFilters"
                    || tr.name == "InventorySearchSummary" || tr.name == "InventoryEmptyState")
                    && tr.parent != null && tr.parent.GetComponent<InventoryTabUI>() != null;
                bool skillPulse = tr.name.StartsWith("Skill Pulse ", StringComparison.Ordinal) && tr.parent != null
                    && tr.parent.GetComponent<SkillVisuals>() != null && tr.GetComponent<LineRenderer>() != null;
                bool combatEffect = tr.name.StartsWith("EpicFX_", StringComparison.Ordinal) && tr.parent != null
                    && tr.parent.GetComponent<CombatEffects>() != null;
                bool battleFeedback = tr.GetComponent<BattleFeedbackUI>() != null;
                bool audioSettings = tr.GetComponent<AudioSettingsPanelUI>() != null
                    || tr.name == "Combat Audio" && tr.GetComponent<AudioManager>() != null
                    || tr.name == "SettingsButton" && tr.parent != null && tr.parent.GetComponent<TopHeaderUI>() != null;
                bool manualSkillBadge = tr.name == "ManualSkillBadge" && tr.parent != null
                    && tr.parent.GetComponent<SkillSlotUI>() != null;
                bool oldGhost = tr.name == "GhostFrame" && tr.parent == null && tr.GetComponent<SpriteRenderer>() != null;
                if (poolRoot || clone || partyPanel || partyTab || goalsPanel || goalsTab || itemDetails || equipmentLoadouts || loadoutsButton || adventureGuide || adventureJournal || automaticTraining || skillTraining || qualityFilter || inventorySearch || skillPulse || combatEffect || battleFeedback || manualSkillBadge || oldGhost || audioSettings) candidates.Add(tr.gameObject);
            }
            var roots = new List<GameObject>();
            foreach (var candidate in candidates)
            {
                bool parentRemoved = false;
                for (Transform parent = candidate.transform.parent; parent != null; parent = parent.parent)
                    if (candidates.Contains(parent.gameObject)) { parentRemoved = true; break; }
                if (!parentRemoved) roots.Add(candidate);
            }
            int count = candidates.Count;
            foreach (var root in roots) Undo.DestroyObjectImmediate(root);
            return count;
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).FirstOrDefault();

        private static void Assign(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedProperties();
        }

        private static RectTransform RectAt(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var existing = parent.Find(name) as RectTransform;
            var rect = existing != null ? existing : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (existing == null) Undo.RegisterCreatedObjectUndo(rect.gameObject, "Add gameplay control");
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TextMeshProUGUI LabelAt(Transform parent, string name, TextMeshProUGUI template,
            Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = RectAt(parent, name, anchor, pivot, position, size);
            var text = rect.GetComponent<TextMeshProUGUI>() ?? Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            text.font = template.font;
            text.color = template.color;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 18;
            text.fontSizeMax = 28;
            text.raycastTarget = false;
            text.margin = new Vector4(8, 2, 8, 2);
            return text;
        }

        private static Button ButtonAt(Transform parent, string name, Button template, TextMeshProUGUI textTemplate,
            Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = RectAt(parent, name, anchor, pivot, position, size);
            var image = rect.GetComponent<Image>() ?? Undo.AddComponent<Image>(rect.gameObject);
            image.sprite = template.GetComponent<Image>().sprite;
            image.type = Image.Type.Sliced;
            image.color = template.GetComponent<Image>().color;
            var button = rect.GetComponent<Button>() ?? Undo.AddComponent<Button>(rect.gameObject);
            button.targetGraphic = image;
            button.colors = template.colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            TextMeshProUGUI label = LabelAt(rect, "Label", textTemplate, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16, 4));
            label.text = name;
            return button;
        }
    }
}
