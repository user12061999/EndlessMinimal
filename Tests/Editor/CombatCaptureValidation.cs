using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Editor;
using BerserkIdle.Save;
using BerserkIdle.UI;
using BerserkIdle.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;

[InitializeOnLoad]
public static class CombatCaptureValidation
{
    private const string RunningKey = "BerserkIdle.CaptureValidation.Running";
    private static int _phase;
    private static int _waitFrame;
    private static double _deadline;

    static CombatCaptureValidation() => EditorApplication.update += Update;

    public static void Run()
    {
        EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath);
        var save = new SerializedObject(UnityEngine.Object.FindObjectOfType<SaveSystem>());
        save.FindProperty("_saveFileName").stringValue = "capture_validation_" + Guid.NewGuid().ToString("N") + ".json";
        save.ApplyModifiedPropertiesWithoutUndo();
        SessionState.SetBool(RunningKey, true);
        EditorApplication.isPlaying = true;
    }

    private static void Update()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        try
        {
            if (_deadline == 0) _deadline = EditorApplication.timeSinceStartup + 90;
            if (EditorApplication.timeSinceStartup > _deadline) throw new Exception("Capture validation timed out.");
            if (!EditorApplication.isPlaying || Time.frameCount < 8 || Time.frameCount < _waitFrame) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new Exception("Capture requires graphics enabled.");
            if (_phase == 0)
            {
                Time.timeScale = 0;
                SkillManager.Instance.SetAutoCast(false);
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                EnemyManager.Instance.ClearEnemies();
                for (int i = 0; i < 3; i++)
                {
                    var enemy = EnemyManager.Instance.SpawnEnemy(new Vector2(hero.transform.position.x + 3.2f + i * 1.6f, BattleLane.GroundY));
                    enemy.CentralizedUpdate(0.05f, hero.transform.position);
                }
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                UnityEngine.Object.FindObjectOfType<TrainingTabUI>().CyclePurchaseMode();
                _phase = 1;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 1)
            {
                CheckStanceLayout();
                Capture("combat-training.png");
                Capture("combat-side-scroll.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Inventory);
                _phase = 2;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 2)
            {
                Capture("combat-inventory.png");
                UnityEngine.Object.FindObjectOfType<InventoryTabUI>().GetComponent<ScrollRect>().verticalNormalizedPosition = 0f;
                _phase = 3;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 3)
            {
                Capture("combat-inventory-bottom.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Gacha);
                _phase = 4;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 4)
            {
                Capture("combat-gacha.png");
                var gacha = new SerializedObject(UnityEngine.Object.FindObjectOfType<GachaTabUI>());
                ((Button)gacha.FindProperty("_pull10Btn").objectReferenceValue).onClick.Invoke();
                _phase = 5;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 5)
            {
                var gacha = new SerializedObject(UnityEngine.Object.FindObjectOfType<GachaTabUI>());
                var results = (GameObject)gacha.FindProperty("_resultPanel").objectReferenceValue;
                Canvas.ForceUpdateCanvases();
                foreach (var label in results.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    label.ForceMeshUpdate();
                    if (label.isTextOverflowing)
                        throw new Exception("Gacha result text overflows: " + label.name + " / " + label.text);
                }
                Capture("combat-gacha-results.png");
                UnityEngine.Object.FindObjectOfType<GachaTabUI>().CloseResultPanel();
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                StageManager stage = StageManager.Instance;
                stage.LoadProgress(1, 15, false);
                stage.TryChallengeBoss();
                SkillManager.Instance.SetAutoCast(false);
                UnityEngine.Object.FindObjectOfType<HeroController>().enabled = false;
                stage.CurrentBoss.transform.position = UnityEngine.Object.FindObjectOfType<HeroController>().transform.position + Vector3.right * 1.8f;
                stage.CurrentBoss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                _phase = 6;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 6)
            {
                Capture("combat-boss.png");
                var skills = SkillManager.Instance;
                skills.SetSkill(0, skills.EquippedSkills[0]);
                if (!skills.TryCastSkill(0)) throw new Exception("Cannot capture the skill effect.");
                skills.GetComponent<SkillVisuals>().Tick(0.15f);
                StageManager.Instance.CurrentBoss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                Canvas.ForceUpdateCanvases();
                Capture("combat-skill.png");
                var boss = StageManager.Instance.CurrentBoss;
                boss.TakeDamage(boss.MaxHp * 0.55, false, Vector2.right);
                boss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                _phase = 7;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 7)
            {
                Capture("combat-enrage.png");
                StageManager.Instance.LoadProgress(3, 0, false);
                ClearCombatCosmetics();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                int eliteIndex = 0;
                for (int i = 0; i < 21; i++)
                {
                    var enemy = EnemyManager.Instance.SpawnEnemy(new Vector2(hero.transform.position.x + 40f, BattleLane.GroundY));
                    if (enemy.IsElite)
                    {
                        enemy.transform.position = BattleLane.Position(hero.transform.position.x + 2.2f + eliteIndex++ * 1.8f);
                        enemy.CentralizedUpdate(0f, hero.transform.position);
                    }
                    else BerserkIdle.Core.PoolManager.Instance.Despawn(enemy.gameObject);
                }
                _phase = 8;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 8)
            {
                Capture("combat-elites.png");
                StageManager.Instance.LoadProgress(2, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                boss.transform.position = hero.transform.position + Vector3.right * 1.2f;
                typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
                boss.CentralizedUpdate(0.01f, hero.transform.position);
                boss.CentralizedUpdate(0f, hero.transform.position);
                boss.CentralizedUpdate(1f, hero.transform.position);
                _phase = 9;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 9)
            {
                var boss = StageManager.Instance.CurrentBoss;
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                CheckVisibleSprite(boss.GetComponent<SpriteRenderer>().sprite);
                CheckBossTelegraph(boss, hero);
                Capture("combat-boss-windup.png");
                boss.Stun(2);
                boss.CentralizedUpdate(0f, hero.transform.position);
                _phase = 10;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 10)
            {
                Capture("combat-boss-interrupted.png");
                StageManager.Instance.LoadProgress(2, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var boss = StageManager.Instance.CurrentBoss;
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                boss.transform.position = hero.transform.position + Vector3.right * 1.2f;
                typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
                boss.CentralizedUpdate(0.01f, hero.transform.position);
                Vector2 strikeCenter = boss.HeavyAttackCenter;
                boss.CentralizedUpdate(boss.WindupDuration + 0.01f, hero.transform.position);
                if (boss.HeavyAttacksExecuted != 1 || boss.InterruptCount != 0)
                    throw new Exception("Impact capture must show a fresh, uninterrupted heavy attack.");
                boss.CentralizedUpdate(0f, hero.transform.position);
                var visuals = SkillManager.Instance.GetComponent<SkillVisuals>();
                visuals.Tick(0.2f);
                bool centeredShockwave = false;
                foreach (var line in visuals.GetComponentsInChildren<LineRenderer>())
                    if (line.enabled && Vector2.Distance(line.transform.position, strikeCenter) < 0.001f)
                        centeredShockwave = true;
                if (!centeredShockwave) throw new Exception("The impact shockwave must expand from the locked warning center.");
                _phase = 11;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 11)
            {
                Capture("combat-boss-impact.png");
                SkillManager.Instance.GetComponent<SkillVisuals>().Tick(SkillVisuals.BossImpactDuration);
                UnityEngine.Object.FindObjectOfType<OfflineRewardPopupUI>().ShowPopup(TimeSpan.FromMinutes(2), 250);
                _phase = 12;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 12)
            {
                Capture("combat-offline.png");
                UnityEngine.Object.FindObjectOfType<OfflineRewardPopupUI>().ClosePopup();
                StageManager.Instance.LoadProgress(5, 0, false);
                var stats = BerserkIdle.Stats.StatManager.Instance;
                stats.AddGold(20000, false);
                for (int i = 0; i < Companions.Count; i++) stats.TryTrainCompanion((CompanionRole)i);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Party);
                _phase = 13;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 13)
            {
                var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
                foreach (var label in party.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    label.ForceMeshUpdate();
                    if (label.isTextOverflowing) throw new Exception("Formation text overflows: " + label.text);
                }
                Capture("combat-party.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var target = EnemyManager.Instance.SpawnEnemy(new Vector2(hero.transform.position.x + 2.5f, BattleLane.GroundY));
                target.InitializeStats(100000, 1, 0);
                hero.GetComponent<PartyManager>().Tick(0.01f);
                hero.GetComponent<PartyManager>().Tick(0.12f);
                _phase = 14;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 14)
            {
                Capture("combat-party-battle.png");
                StageManager.Instance.LoadProgress(11, 0, false);
                ClearCombatCosmetics();
                _phase = 15;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 15)
            {
                CheckStageTitle(11);
                Capture("combat-region-dusk.png");
                StageManager.Instance.LoadProgress(21, 0, false);
                _phase = 16;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 16)
            {
                CheckStageTitle(21);
                Capture("combat-region-frost.png");
                CheckLongStageTitle();
                PrepareDashCapture(false);
                _phase = 17;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 17)
            {
                Capture("combat-dash-trail.png");
                PrepareDashCapture(true);
                _phase = 18;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 18)
            {
                Capture("combat-berserk-trail.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                hero.GetComponent<GhostTrail>().enabled = false;
                var database = AssetDatabase.LoadAssetAtPath<BerserkIdle.Equipment.EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
                BerserkIdle.Stats.StatManager.Instance.EquipItem(database.GetItemById("collection_crossbow_001"));
                hero.GetComponent<PartyManager>().Tick(0.3f);
                _phase = 19;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 19)
            {
                Capture("combat-crossbow.png");
                var database = AssetDatabase.LoadAssetAtPath<BerserkIdle.Equipment.EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
                BerserkIdle.Stats.StatManager.Instance.EquipItem(database.GetItemById("collection_mount_001"));
                _phase = 20;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 20)
            {
                Capture("combat-mount.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                stats.AddGold(10000, false);
                stats.PurchaseUpgrades(BerserkIdle.Stats.TrainingStat.Attack, 10);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Goals);
                _phase = 21;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 21)
            {
                CheckGoalsLayout();
                Capture("combat-goals-ready.png");
                var goals = UnityEngine.Object.FindObjectOfType<GoalsTabUI>();
                var claim = goals.ClaimButton(BerserkIdle.Stats.ExpeditionGoal.Training);
                if (!claim.interactable) throw new Exception("The captured training milestone must be claimable.");
                claim.onClick.Invoke();
                _phase = 22;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 22)
            {
                CheckGoalsLayout();
                Capture("combat-goals-claimed.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                stats.AddGold(1000000, false);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Inventory);
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                inventory.ShowItemDetails(stats.Database.GetItemById("wp_iron_sword"));
                _phase = 23;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 23)
            {
                CheckItemDetailsLayout();
                Capture("combat-item-details.png");
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                ((Button)typeof(EquipmentDetailsUI).GetField("_enhanceBtn", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(details)).onClick.Invoke();
                _phase = 24;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 24)
            {
                CheckItemDetailsLayout();
                Capture("combat-item-enhanced.png");
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                ((Button)typeof(EquipmentDetailsUI).GetField("_equipBtn", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(details)).onClick.Invoke();
                details.Close();
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                inventory.GetComponent<ScrollRect>().verticalNormalizedPosition = 1f;
                _phase = 25;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 25)
            {
                Capture("combat-equipment-enhancement.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                typeof(BerserkIdle.Stats.StatManager).GetField("_gold", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(stats, BerserkIdle.Core.BigDouble.Zero);
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                inventory.ShowItemDetails(stats.Database.GetItemById("wp_iron_sword"));
                _phase = 26;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 26)
            {
                CheckItemDetailsLayout();
                Capture("combat-item-insufficient-gold.png");
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                var enhance = (Button)typeof(EquipmentDetailsUI).GetField("_enhanceBtn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(details);
                var stats = BerserkIdle.Stats.StatManager.Instance;
                if (enhance.interactable || stats.TryEnhanceItem("wp_iron_sword")) throw new Exception("Insufficient gold must disable enhancement.");
                stats.AddGold(1000000000, false);
                while (stats.GetItemEnhancementLevel("wp_iron_sword") < BerserkIdle.Equipment.EquipmentEnhancement.MaxLevel)
                    if (!stats.TryEnhanceItem("wp_iron_sword")) throw new Exception("The maximum enhancement capture could not be prepared.");
                _phase = 27;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 27)
            {
                CheckItemDetailsLayout();
                Capture("combat-item-max-enhancement.png");
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                if (((Button)typeof(EquipmentDetailsUI).GetField("_enhanceBtn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(details)).interactable)
                    throw new Exception("Maximum enhancement must disable further purchases.");
                details.QualityButton(BerserkIdle.Equipment.Rarity.Rare).onClick.Invoke();
                _phase = 28;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 28)
            {
                CheckItemDetailsLayout();
                Capture("combat-weapon-quality-locked.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                var rare = stats.Database.GetWeaponQuality("wp_iron_sword", BerserkIdle.Equipment.Rarity.Rare);
                if (details.SelectedItemId != rare.itemId) throw new Exception("The Rare quality preview selected the wrong item.");
                if (((Button)typeof(EquipmentDetailsUI).GetField("_equipBtn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(details)).interactable)
                    throw new Exception("An unowned quality must not be equippable.");
                stats.AddOwnedItem(rare.itemId, 1);
                stats.EquipItem(rare);
                if (!stats.TryEnhanceItem(rare.itemId)) throw new Exception("Rare quality enhancement capture could not be prepared.");
                _phase = 29;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 29)
            {
                CheckItemDetailsLayout();
                Capture("combat-weapon-quality-rare.png");
                var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
                details.QualityButton(BerserkIdle.Equipment.Rarity.Common).onClick.Invoke();
                if (BerserkIdle.Stats.StatManager.Instance.GetItemEnhancementLevel(details.SelectedItemId) != 20)
                    throw new Exception("Selecting another quality must retain the original quality's enhancement.");
                details.Close();
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                var filter = (Button)typeof(InventoryTabUI).GetField("_qualityFilterButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(inventory);
                filter.onClick.Invoke();
                filter.onClick.Invoke();
                _phase = 30;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            Capture("combat-inventory-quality-filter.png");
            SaveSystem.Instance.DeleteSave();
            SessionState.SetBool(RunningKey, false);
            Debug.Log("CAPTURE VALIDATION PASSED: portrait combat, stances, inventory, Gacha, party, regions, goals, enhancement, shared weapon qualities, locked previews and quality filtering rendered.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            SessionState.SetBool(RunningKey, false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void PrepareDashCapture(bool berserk)
    {
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        var trail = hero.GetComponent<GhostTrail>();
        trail.enabled = false;
        trail.enabled = true;
        trail.IsBerserk = berserk;
        trail.IsEmitting = true;
        for (int i = 0; i < 4; i++)
        {
            hero.transform.position += Vector3.right * 0.4f;
            trail.Tick(0.04f);
        }
        trail.IsEmitting = false;
        if (trail.ActiveGhostCount == 0 || trail.PooledGhostCount > GhostTrail.Capacity)
            throw new Exception("Dash capture requires visible afterimages inside the pool capacity.");
        var root = (GameObject)typeof(GhostTrail).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(trail);
        var sorting = root.GetComponent<SortingGroup>();
        if (sorting == null || sorting.sortingOrder >= hero.GetComponent<SortingGroup>().sortingOrder)
            throw new Exception("Captured afterimages must render behind the live character.");
    }

    private static void CheckGoalsLayout()
    {
        Canvas.ForceUpdateCanvases();
        var goals = UnityEngine.Object.FindObjectOfType<GoalsTabUI>();
        foreach (var label in goals.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Goal text overflows: " + label.text);
        }
        var ui = UnityEngine.Object.FindObjectOfType<UIManager>();
        foreach (string field in new[] { "_tabTrainingBtn", "_tabInventoryBtn", "_tabGachaBtn", "_tabPartyBtn", "_tabGoalsBtn" })
        {
            var button = (Button)typeof(UIManager).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Navigation text overflows: " + label.text);
        }
    }

    private static void CheckItemDetailsLayout()
    {
        Canvas.ForceUpdateCanvases();
        var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        if (details == null || !details.IsOpen) throw new Exception("The equipment detail modal must be visible.");
        foreach (var label in details.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Equipment details text overflows: " + label.name + " / " + label.text);
        }
    }

    private static void CheckStageTitle(int stage)
    {
        var header = UnityEngine.Object.FindObjectOfType<TopHeaderUI>();
        var title = (TextMeshProUGUI)new SerializedObject(header).FindProperty("_stageText").objectReferenceValue;
        Canvas.ForceUpdateCanvases();
        title.ForceMeshUpdate();
        if (title.text != ExpeditionRegions.StageTitle(stage) || title.isTextOverflowing)
            throw new Exception("The expedition title must match its stage and fit in the header: " + title.text);
    }

    private static void CheckLongStageTitle()
    {
        var header = UnityEngine.Object.FindObjectOfType<TopHeaderUI>();
        var title = (TextMeshProUGUI)new SerializedObject(header).FindProperty("_stageText").objectReferenceValue;
        header.SetStageText(ExpeditionRegions.StageTitle(int.MaxValue));
        Canvas.ForceUpdateCanvases();
        title.ForceMeshUpdate();
        if (title.isTextOverflowing || title.textInfo.lineCount != 1)
            throw new Exception("Long expedition titles must remain on one line inside the header: " + title.text);
        header.SetStageText(ExpeditionRegions.StageTitle(StageManager.Instance.CurrentStage));
    }

    private static void CheckStanceLayout()
    {
        var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        var stats = BerserkIdle.Stats.StatManager.Instance;
        for (int i = 0; i < 4; i++)
        {
            stats.TickStanceCooldown(6);
            training.CycleCombatStance();
            Canvas.ForceUpdateCanvases();
            foreach (var label in training.GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                if (label.isTextOverflowing) throw new Exception("Training text overflows: " + label.name + " / " + label.text);
            }
        }
        stats.TickStanceCooldown(6);
        training.RefreshUI();
    }

    private static void ClearCombatCosmetics()
    {
        var visuals = SkillManager.Instance.GetComponent<SkillVisuals>();
        if (visuals != null) visuals.Tick(2);
        foreach (var popup in UnityEngine.Object.FindObjectsOfType<DamagePopup>())
            BerserkIdle.Core.PoolManager.Instance.Despawn(popup.gameObject);
    }

    private static void CheckVisibleSprite(Sprite sprite)
    {
        if (sprite == null) throw new Exception("The boss has no visible windup pose.");
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(sprite.texture.width, sprite.texture.height, 0, RenderTextureFormat.ARGB32);
        var sample = new Texture2D((int)sprite.rect.width, (int)sprite.rect.height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(sprite.texture, target);
            RenderTexture.active = target;
            sample.ReadPixels(sprite.rect, 0, 0);
            sample.Apply();
            foreach (var pixel in sample.GetPixels32()) if (pixel.a > 64) return;
            throw new Exception("The boss windup sprite is fully transparent.");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(sample);
        }
    }

    private static void CheckBossTelegraph(EnemyController boss, HeroController hero)
    {
        var view = boss.GetComponent<EnemyIntentView>();
        if (view == null) throw new Exception("The boss telegraph view is missing.");

        var labelField = typeof(EnemyIntentView).GetField("_label", BindingFlags.Instance | BindingFlags.NonPublic);
        var ringObject = view.transform.Find("Combat Intent Ring");
        var ring = ringObject != null ? ringObject.GetComponent<LineRenderer>() : null;
        var label = labelField != null ? labelField.GetValue(view) as TextMeshPro : null;
        if (ring == null || !ring.enabled) throw new Exception("The boss danger-area ring is not visible.");
        if (label == null || !label.gameObject.activeInHierarchy) throw new Exception("The boss windup label is not visible.");

        float awayFromHero = (label.transform.position.x - boss.HeavyAttackCenter.x)
            * (hero.transform.position.x <= boss.HeavyAttackCenter.x ? 1f : -1f);
        if (awayFromHero < EnemyController.HeavyAttackRadius * 0.5f)
            throw new Exception("The boss windup label should sit beside the warning ring, away from the hero and health bar.");

        float markedRadius = Vector2.Distance(ring.GetPosition(0), boss.HeavyAttackCenter);
        if (Mathf.Abs(markedRadius - EnemyController.HeavyAttackRadius) > 0.01f)
            throw new Exception("The visual windup ring must match the real heavy-attack danger radius.");

        var timerField = typeof(EnemyController).GetField("_windupTimer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (timerField == null) throw new Exception("Boss windup timer is missing.");
        float remaining = boss.WindupRemaining;
        Vector3 heroPosition = hero.transform.position;
        try
        {
            Vector2 strikeCenter = boss.HeavyAttackCenter;
            hero.transform.position = (Vector3)(strikeCenter + Vector2.right * (EnemyController.HeavyAttackRadius + 1f));
            view.Refresh(boss, hero.transform.position);
            if (Mathf.Abs(Vector2.Distance(ring.GetPosition(0), strikeCenter) - EnemyController.HeavyAttackRadius) > 0.01f)
                throw new Exception("The visible danger area must stay locked when the hero moves outside it.");

            timerField.SetValue(boss, boss.WindupDuration);
            view.Refresh(boss, hero.transform.position);
            float earlyWidth = ring.startWidth;

            timerField.SetValue(boss, boss.WindupDuration * 0.15f);
            view.Refresh(boss, hero.transform.position);
            if (ring.startWidth <= earlyWidth + 0.02f)
                throw new Exception("The boss telegraph ring should grow more urgent as its attack approaches.");
            if (Mathf.Abs(Vector2.Distance(ring.GetPosition(0), boss.HeavyAttackCenter) - markedRadius) > 0.01f)
                throw new Exception("The animated boss telegraph must keep its danger radius fixed.");
        }
        finally
        {
            hero.transform.position = heroPosition;
            timerField.SetValue(boss, remaining);
            view.Refresh(boss, hero.transform.position);
        }
    }

    private static void Capture(string filename)
    {
        Camera camera = Camera.main;
        Canvas canvas = UnityEngine.Object.FindObjectOfType<UIManager>().GetComponent<Canvas>();
        RenderMode previousMode = canvas.renderMode;
        float previousDistance = canvas.planeDistance;
        var target = new RenderTexture(1080, 1920, 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        camera.targetTexture = target;
        camera.aspect = 9f / 16f;
        camera.GetComponent<CameraFollow2D>().SnapToTarget();
        var battlefield = UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>();
        if (battlefield != null) battlefield.UpdateLayers(camera.transform.position.x);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = target;
        var texture = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
        texture.Apply();
        string directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Captures");
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, filename), texture.EncodeToPNG());
        RenderTexture.active = previousActive;
        camera.targetTexture = previousTarget;
        canvas.renderMode = previousMode;
        canvas.planeDistance = previousDistance;
        UnityEngine.Object.Destroy(texture);
        target.Release();
        UnityEngine.Object.Destroy(target);
    }
}
