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
                CheckAdventureLayout();
                Capture("combat-journey-first-step.png");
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
            if (_phase == 30)
            {
                Capture("combat-inventory-quality-filter.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                var stats = BerserkIdle.Stats.StatManager.Instance;
                stats.PurchaseUpgrades(BerserkIdle.Stats.TrainingStat.Attack, 4);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 31;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 31)
            {
                CheckAdventureLayout();
                Capture("combat-journey-reward.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                if (!stats.TryClaimAdventure()) throw new Exception("The training journey should be claimable for capture.");
                StageManager.Instance.LoadProgress(2, 15, true);
                StageManager.Instance.TryChallengeBoss();
                StageManager.Instance.Tick(31);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 32;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 32)
            {
                CheckAdventureLayout();
                Capture("combat-boss-recovery.png");
                BerserkIdle.Stats.StatManager.Instance.PurchaseUpgrades(BerserkIdle.Stats.TrainingStat.Attack, 5);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 33;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 33)
            {
                CheckAdventureLayout();
                Capture("combat-boss-recovery-ready.png");
                StageManager.Instance.LoadProgress(2, 15, true);
                StageManager.Instance.TryChallengeBoss();
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 34;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 34)
            {
                CheckAdventureLayout();
                Capture("combat-boss-retreat-control.png");
                var bossUI = UnityEngine.Object.FindObjectOfType<BossHealthBarUI>();
                ((Button)typeof(BossHealthBarUI).GetField("_challengeBossBtn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(bossUI)).onClick.Invoke();
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 35;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 35)
            {
                CheckAdventureLayout();
                Capture("combat-boss-retreated.png");
                StageManager.Instance.LoadProgress(5, 0, false);
                var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
                training.RefreshUI();
                training.transform.Find("AutoTraining").GetComponent<Button>().onClick.Invoke();
                _phase = 36;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 36)
            {
                CheckStanceLayout();
                Capture("combat-auto-training.png");
                StageManager.Instance.LoadProgress(5, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var boss = StageManager.Instance.CurrentBoss;
                boss.TakeDamage(boss.MaxHp * 2, false, Vector2.right);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 37;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 37)
            {
                CheckAdventureLayout();
                Capture("combat-boss-milestone-loot.png");
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().ActionButton.onClick.Invoke();
                _phase = 38;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 38)
            {
                CheckItemDetailsLayout();
                Capture("combat-boss-milestone-details.png");
                UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>().Close();
                StageManager.Instance.LoadProgress(2, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                boss.transform.position = hero.transform.position + Vector3.right;
                typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
                boss.CentralizedUpdate(0.01f, hero.transform.position);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 39;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 39)
            {
                CheckAdventureLayout();
                Capture("combat-dodge-warning.png");
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().ActionButton.onClick.Invoke();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                for (int i = 0; i < 4; i++)
                {
                    hero.Tick(HeroController.DodgeDuration / 4);
                    hero.GetComponent<GhostTrail>().Tick(HeroController.DodgeDuration / 4);
                }
                hero.Tick(0.001f);
                var camera = UnityEngine.Object.FindObjectOfType<CameraFollow2D>().transform;
                camera.position = new Vector3(hero.transform.position.x + BattleLane.CameraSize * (9f / 16f) * 0.42f,
                    camera.position.y, camera.position.z);
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 40;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 40)
            {
                CheckAdventureLayout();
                Capture("combat-dodge-safe-position.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var health = hero.CurrentHp;
                var boss = StageManager.Instance.CurrentBoss;
                boss.CentralizedUpdate(2, hero.transform.position);
                if (hero.CurrentHp != health || boss.HeavyAttacksExecuted != 1) throw new Exception("The captured dodge must avoid a real boss impact.");
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                _phase = 41;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 41)
            {
                Capture("combat-dodge-impact-missed.png");
                StageManager.Instance.LoadProgress(5, 0, false);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Inventory);
                UnityEngine.Object.FindObjectOfType<InventoryTabUI>().ShowLoadouts();
                _phase = 42;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 42)
            {
                CheckLoadoutLayout();
                Capture("combat-equipment-sets-empty.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                var popup = UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>();
                popup.SaveButton(0).onClick.Invoke();
                var axe = stats.Database.items.Find(item => item.slot == BerserkIdle.Equipment.EquipmentSlot.Weapon
                    && item.rarity == BerserkIdle.Equipment.Rarity.Epic && item.VisualRootPath.Contains("Axe"));
                if (axe == null) throw new Exception("Equipment-set capture needs an Epic axe.");
                stats.AddOwnedItem(axe.itemId);
                stats.EquipItem(axe);
                popup.SaveButton(1).onClick.Invoke();
                popup.ApplyButton(0).onClick.Invoke();
                _phase = 43;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 43)
            {
                CheckLoadoutLayout();
                Capture("combat-equipment-sets-preview.png");
                UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>().ApplyButton(1).onClick.Invoke();
                _phase = 44;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 44)
            {
                CheckLoadoutLayout();
                Capture("combat-equipment-sets-applied.png");
                UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>().Close();
                StageManager.Instance.LoadProgress(1, 0, false);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                UnityEngine.Object.FindObjectOfType<TrainingTabUI>().ShowSkillTraining();
                _phase = 45;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 45)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-training-locked.png");
                StageManager.Instance.LoadProgress(5, 0, false);
                var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
                popup.UpgradeButton(0).onClick.Invoke();
                popup.UpgradeButton(3).onClick.Invoke();
                _phase = 46;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 46)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-training-upgraded.png");
                var stats = BerserkIdle.Stats.StatManager.Instance;
                var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
                for (int i = 2; i < SkillTraining.MaxLevel; i++) popup.UpgradeButton(0).onClick.Invoke();
                typeof(BerserkIdle.Stats.StatManager).GetField("_gold", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(stats, BerserkIdle.Core.BigDouble.Zero);
                popup.Refresh();
                _phase = 47;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 47)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-training-max-and-gold.png");
                UnityEngine.Object.FindObjectOfType<SkillTrainingUI>().Close();
                BerserkIdle.Stats.StatManager.Instance.AddGold(1000000, false);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Goals);
                UnityEngine.Object.FindObjectOfType<GoalsTabUI>().ShowJournal();
                _phase = 48;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 48)
            {
                CheckJournalLayout();
                Capture("combat-journey-journal-current.png");
                UnityEngine.Object.FindObjectOfType<AdventureJournalUI>().Scroll.verticalNormalizedPosition = 0;
                _phase = 49;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 49)
            {
                CheckJournalLayout();
                Capture("combat-journey-journal-road-ahead.png");
                typeof(BerserkIdle.Stats.StatManager).GetField("_adventureClaims", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(BerserkIdle.Stats.StatManager.Instance, BerserkIdle.Stats.AdventurePath.FoundationCount);
                UnityEngine.Object.FindObjectOfType<AdventureJournalUI>().Refresh();
                _phase = 50;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 50)
            {
                CheckJournalLayout();
                Capture("combat-journey-journal-mastery-ready.png");
                UnityEngine.Object.FindObjectOfType<AdventureJournalUI>().ClaimButton.onClick.Invoke();
                _phase = 51;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 51)
            {
                CheckJournalLayout();
                Capture("combat-journey-journal-claimed.png");
                typeof(BerserkIdle.Stats.StatManager).GetField("_adventureClaims", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(BerserkIdle.Stats.StatManager.Instance, BerserkIdle.Stats.AdventurePath.Count);
                UnityEngine.Object.FindObjectOfType<AdventureJournalUI>().Refresh();
                _phase = 52;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 52)
            {
                CheckJournalLayout();
                Capture("combat-journey-journal-complete.png");
                UnityEngine.Object.FindObjectOfType<AdventureJournalUI>().Close();
                BerserkIdle.Stats.StatManager.Instance.GrantEquipmentCollection();
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Inventory);
                UnityEngine.Object.FindObjectOfType<InventoryTabUI>().ResetFilters();
                _phase = 53;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 53)
            {
                CheckSearchLayout();
                Capture("combat-equipment-search-all.png");
                UnityEngine.Object.FindObjectOfType<InventoryTabUI>().SearchInput.text = "epic sword";
                _phase = 54;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 54)
            {
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                if (inventory.VisibleItemCount == 0) throw new Exception("Search capture needs matching Epic swords.");
                CheckSearchLayout();
                Capture("combat-equipment-search-results.png");
                inventory.SearchInput.text = "no matching equipment";
                _phase = 55;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 55)
            {
                var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
                if (inventory.VisibleItemCount != 0) throw new Exception("The empty search capture must hide every equipment card.");
                CheckSearchLayout();
                Capture("combat-equipment-search-empty.png");
                inventory.ResetButton.onClick.Invoke();
                _phase = 56;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 56)
            {
                CheckSearchLayout();
                Capture("combat-equipment-search-reset.png");
                StageManager.Instance.LoadProgress(5, 0, false);
                BerserkIdle.Stats.StatManager.Instance.AddGold(1000000, false);
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Party);
                _phase = 57;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 57)
            {
                CheckPartyLayout();
                Capture("combat-party-training-x1.png");
                UnityEngine.Object.FindObjectOfType<PartyTabUI>().PurchaseModeButton.onClick.Invoke();
                _phase = 58;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 58)
            {
                CheckPartyLayout();
                Capture("combat-party-training-x10-preview.png");
                UnityEngine.Object.FindObjectOfType<PartyTabUI>().TrainingButton(CompanionRole.Ranger).onClick.Invoke();
                _phase = 59;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 59)
            {
                CheckPartyLayout();
                if (BerserkIdle.Stats.StatManager.Instance.GetCompanionLevel(CompanionRole.Ranger) != 11)
                    throw new Exception("The Party capture must show a real ten-level Ranger purchase.");
                Capture("combat-party-training-purchased.png");
                UnityEngine.Object.FindObjectOfType<PartyTabUI>().PurchaseModeButton.onClick.Invoke();
                _phase = 60;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 60)
            {
                CheckPartyLayout();
                Capture("combat-party-training-max-preview.png");
                typeof(BerserkIdle.Stats.StatManager).GetField("_gold", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(BerserkIdle.Stats.StatManager.Instance, BerserkIdle.Core.BigDouble.Zero);
                UnityEngine.Object.FindObjectOfType<PartyTabUI>().Refresh();
                _phase = 61;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 61)
            {
                CheckPartyLayout();
                Capture("combat-party-training-need-gold.png");
                BerserkIdle.Stats.StatManager.Instance.AddGold(1e30, false);
                var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
                party.TrainingButton(CompanionRole.Ranger).onClick.Invoke();
                party.TrainingButton(CompanionRole.Priest).onClick.Invoke();
                _phase = 62;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 62)
            {
                CheckPartyLayout();
                Capture("combat-party-training-max-and-healing-cap.png");
                StageManager.Instance.LoadProgress(1, 0, false);
                BerserkIdle.Stats.StatManager.Instance.LoadFromSave(1000, 300, 1, 1, 0, null, null);
                _phase = 63;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 63)
            {
                CheckPartyLayout();
                Capture("combat-party-training-recruit-and-locked.png");
                StageManager.Instance.LoadProgress(5, 0, false);
                BerserkIdle.Stats.StatManager.Instance.LoadFromSave(100000, 300, 10, 10, 0, null, null,
                    companionLevels: new[] { 11, 11, 11 }, deployedCompanions: 3);
                _phase = 64;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 64)
            {
                CheckPartySynergy(PartySynergy.Crossfire);
                Capture("combat-party-synergy-crossfire.png");
                var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
                party.DeploymentButton(CompanionRole.Mage).onClick.Invoke();
                party.DeploymentButton(CompanionRole.Priest).onClick.Invoke();
                _phase = 65;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 65)
            {
                CheckPartySynergy(PartySynergy.Trailguard);
                Capture("combat-party-synergy-trailguard.png");
                var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
                party.DeploymentButton(CompanionRole.Ranger).onClick.Invoke();
                party.DeploymentButton(CompanionRole.Mage).onClick.Invoke();
                _phase = 66;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 66)
            {
                CheckPartySynergy(PartySynergy.Spellward);
                Capture("combat-party-synergy-spellward.png");
                PrepareBossTraitCapture(6, false);
                _phase = 67;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 67)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-trait-preview.png");
                StageManager.Instance.TryChallengeBoss();
                PrepareTraitActor();
                _phase = 68;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 68)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-bulwark-armored.png");
                var boss = StageManager.Instance.CurrentBoss;
                BeginTraitCaptureWarning(boss);
                boss.Stun(2);
                _phase = 69;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 69)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-bulwark-broken.png");
                PrepareBossTraitCapture(7, true);
                var boss = StageManager.Instance.CurrentBoss;
                boss.TakeDamage(boss.MaxHp * 0.4, false, Vector2.zero);
                BeginTraitCaptureWarning(boss);
                _phase = 70;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 70)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-blooddrinker-warning.png");
                var boss = StageManager.Instance.CurrentBoss;
                boss.CentralizedUpdate(2, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                if (boss.SlamHeals != 1) throw new Exception("The drain capture must follow an actual successful Ground Slam heal.");
                _phase = 71;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 71)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-blooddrinker-drain.png");
                PrepareBossTraitCapture(8, true);
                _phase = 72;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 72)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-ravager.png");
                var boss = StageManager.Instance.CurrentBoss;
                boss.TakeDamage(boss.MaxHp * 0.7, false, Vector2.zero);
                boss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                BeginTraitCaptureWarning(boss);
                _phase = 73;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 73)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-ravager-enraged.png");
                PrepareBossTraitCapture(10, false);
                _phase = 74;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 74)
            {
                CheckBossTraitLayout();
                Capture("combat-boss-trait-milestone-preview.png");
                PrepareRegionalBossCapture(2);
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                typeof(HeroController).GetField("_dodgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hero, 0f);
                BeginTraitCaptureWarning(boss);
                if (!hero.TryDodge()) throw new Exception("The counterattack capture requires a real manual dodge.");
                hero.Tick(HeroController.DodgeDuration);
                boss.CentralizedUpdate(2, hero.transform.position);
                hero.Tick(0.01f);
                if (hero.GetComponent<HeroCombat>().CounterattackRemaining <= 0) throw new Exception("A successful dodge must arm the counterattack.");
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
                AdvanceEpicParticles();
                _phase = 75;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 75)
            {
                Capture("combat-polish-dodge-counter.png");
                PrepareSkillPolishCapture(0);
                _phase = 76;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase >= 76 && _phase <= 81)
            {
                int slot = _phase - 76;
                Capture("combat-polish-skill-" + SkillManager.Instance.EquippedSkills[slot].skillType + ".png");
                if (slot < 5)
                {
                    PrepareSkillPolishCapture(slot + 1);
                    _phase++;
                    _waitFrame = Time.frameCount + 4;
                    return;
                }
                PrepareBossTraitCapture(2, true);
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                typeof(HeroController).GetField("_dodgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hero, 0f);
                BeginTraitCaptureWarning(StageManager.Instance.CurrentBoss);
                _phase = 82;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 82)
            {
                CheckBossTraitLayout();
                Capture("combat-dodge-timing-early.png");
                var boss = StageManager.Instance.CurrentBoss;
                boss.CentralizedUpdate(boss.WindupRemaining - 0.4f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                _phase = 83;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 83)
            {
                CheckBossTraitLayout();
                Capture("combat-perfect-dodge-window.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                if (!hero.TryDodge()) throw new Exception("Perfect Dodge capture must use the real action during the gold window.");
                hero.Tick(HeroController.DodgeDuration);
                boss.CentralizedUpdate(0.5f, hero.transform.position);
                hero.Tick(0.01f);
                if (!hero.GetComponent<HeroCombat>().IsPerfectCounterattack) throw new Exception("A perfect dodge must earn the +100% counterattack.");
                AdvanceEpicParticles();
                _phase = 84;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 84)
            {
                CheckBossTraitLayout();
                Capture("combat-perfect-dodge-counter.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                boss.transform.position = BattleLane.Position(hero.transform.position.x + 1);
                hero.GetComponent<HeroCombat>().ExecuteCleave(Vector2.right, false, 0, out _);
                AdvanceEpicParticles();
                _phase = 85;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 85)
            {
                CheckBossTraitLayout();
                Capture("combat-perfect-counterstrike.png");
                PrepareBossTraitCapture(5, true);
                typeof(HeroController).GetField("_dodgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(UnityEngine.Object.FindObjectOfType<HeroController>(), 0f);
                var skills = SkillManager.Instance;
                skills.LoadSkillAutoCastPreferences(0);
                foreach (var skill in skills.EquippedSkills)
                    if (skill == null) throw new Exception("Individual Auto captures require all six assigned skills.");
                for (int slot = 0; slot < SkillManager.MaxSkillSlots; slot++) skills.SetSkill(slot, skills.EquippedSkills[slot]);
                typeof(SkillManager).GetField("_castLock", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skills, 0f);
                typeof(SkillManager).GetField("_nextAutoSlot", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skills, 0);
                UnityEngine.Object.FindObjectOfType<TrainingTabUI>().ShowSkillTraining();
                _phase = 86;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 86)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-auto-all.png");
                var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
                popup.AutoCastButton(1).onClick.Invoke();
                popup.AutoCastButton(5).onClick.Invoke();
                _phase = 87;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 87)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-auto-manual-stuns.png");
                UnityEngine.Object.FindObjectOfType<SkillTrainingUI>().Close();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                boss.InitializeStats(1000000, 10, 0);
                BeginTraitCaptureWarning(boss);
                SkillManager.Instance.Tick(0);
                if (!boss.IsWindingUp || boss.InterruptCount != 0 || SkillManager.Instance.GetCooldownRemaining(0) <= 0)
                    throw new Exception("Selective Auto must cast damage while leaving the warning uninterrupted.");
                boss.CentralizedUpdate(boss.WindupRemaining - 0.4f, hero.transform.position);
                RefreshSkillAutomationHUD();
                _phase = 88;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 88)
            {
                CheckBossTraitLayout();
                RefreshSkillAutomationHUD();
                Capture("combat-skill-auto-perfect-window.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                typeof(HeroController).GetField("_dodgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hero, 0f);
                if (!hero.TryDodge()) throw new Exception("Selective Auto capture requires a real Perfect Dodge.");
                hero.Tick(HeroController.DodgeDuration);
                boss.CentralizedUpdate(0.5f, hero.transform.position);
                hero.Tick(0.01f);
                if (!hero.GetComponent<HeroCombat>().IsPerfectCounterattack || !SkillManager.Instance.AutoCast)
                    throw new Exception("Individual Auto must permit a perfect counter while the master switch stays on.");
                AdvanceEpicParticles();
                _phase = 89;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 89)
            {
                CheckBossTraitLayout();
                RefreshSkillAutomationHUD();
                Capture("combat-skill-auto-perfect-counter.png");
                SkillManager.Instance.SetAutoCast(false);
                UnityEngine.Object.FindObjectOfType<TrainingTabUI>().ShowSkillTraining();
                _phase = 90;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 90)
            {
                CheckSkillTrainingLayout();
                Capture("combat-skill-auto-global-off.png");
                UnityEngine.Object.FindObjectOfType<SkillTrainingUI>().Close();
                PrepareQuickInterruptCapture();
                _phase = 91;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 91)
            {
                CheckQuickInterruptLayout(true);
                Capture("combat-quick-interrupt-ready.png");
                UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().ActionButton.onClick.Invoke();
                var boss = StageManager.Instance.CurrentBoss;
                if (boss.IsWindingUp || boss.InterruptCount != 1 || boss.IsGuarded)
                    throw new Exception("The quick interrupt capture must actually cancel Slam and break Bulwark's guard.");
                AdvanceEpicParticles();
                _phase = 92;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 92)
            {
                CheckQuickInterruptLayout(false);
                Capture("combat-quick-interrupt-bulwark-broken.png");
                PrepareQuickInterruptCapture();
                var skills = SkillManager.Instance;
                ((float[])typeof(SkillManager).GetField("_cooldownTimers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skills))[1] = 3f;
                _phase = 93;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 93)
            {
                CheckQuickInterruptLayout(true);
                Capture("combat-quick-interrupt-roar.png");
                var skills = SkillManager.Instance;
                ((float[])typeof(SkillManager).GetField("_cooldownTimers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skills))[5] = 3f;
                _phase = 94;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 94)
            {
                CheckQuickInterruptLayout(false);
                Capture("combat-quick-interrupt-recovering.png");
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                hero.transform.position = BattleLane.Position(StageManager.Instance.CurrentBoss.HeavyAttackCenter.x - EnemyController.HeavyAttackRadius - 1);
                _phase = 95;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 95)
            {
                CheckQuickInterruptLayout(false);
                Capture("combat-quick-interrupt-outside.png");
                PrepareQuickInterruptCapture();
                var skills = SkillManager.Instance;
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                StageManager.Instance.CurrentBoss.transform.position = BattleLane.Position(hero.transform.position.x
                    + Mathf.Max(skills.EquippedSkills[1].aoeRadius, skills.EquippedSkills[5].aoeRadius) * hero.GetComponent<HeroCombat>().AoeMultiplier + 1);
                _phase = 96;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 96)
            {
                CheckQuickInterruptLayout(false);
                Capture("combat-quick-interrupt-out-of-range.png");
                PrepareRegionalCapture(31);
                _phase = 97;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 97)
            {
                CheckRegionCapture(31);
                Capture("combat-region-ashen-badlands.png");
                PrepareRegionalCapture(41);
                _phase = 98;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase == 98)
            {
                CheckRegionCapture(41);
                Capture("combat-region-sunken-ruins.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().OpenAudioSettings();
                _phase = 99;
                _waitFrame = Time.frameCount + 6;
                return;
            }
            if (_phase == 99)
            {
                var popup = UnityEngine.Object.FindObjectOfType<AudioSettingsPanelUI>();
                if (popup == null || !popup.IsOpen) throw new Exception("Audio settings must open for its graphics capture.");
                Canvas.ForceUpdateCanvases();
                foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    text.ForceMeshUpdate();
                    if (text.isTextOverflowing) throw new Exception("Audio settings text overflows: " + text.name);
                }
                Capture("combat-audio-settings.png");
                popup.Close();
                PrepareBossTraitCapture(2, true);
                _phase = 100;
                _waitFrame = Time.frameCount + 4;
                return;
            }
            if (_phase >= 100 && _phase <= 109)
            {
                int region = (_phase - 100) / 2;
                bool ground = (_phase - 100) % 2 == 1;
                string[] names = { "forest", "dusk", "frost", "cinder", "tide" };
                if (ground && region > 0 && (StageManager.Instance.CurrentBoss == null || !StageManager.Instance.CurrentBoss.HasGroundHazard))
                    throw new Exception("Regional ground capture requires a live boss and its actual ground effect: " + names[region]);
                CheckBossTraitLayout();
                Capture("combat-regional-boss-" + names[region] + (ground ? "-ground.png" : "-identity.png"));
                if (!ground)
                {
                    var boss = StageManager.Instance.CurrentBoss;
                    BeginTraitCaptureWarning(boss);
                    boss.CentralizedUpdate(2, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                    boss.GetComponent<EnemyIntentView>().Refresh(boss, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                }
                else if (region < 4) PrepareRegionalBossCapture((region + 1) * 10 + 1);
                if (_phase < 109)
                {
                    _phase++;
                    _waitFrame = Time.frameCount + 4;
                    return;
                }
            }
            SaveSystem.Instance.DeleteSave();
            SessionState.SetBool(RunningKey, false);
            Debug.Log("CAPTURE VALIDATION PASSED: portrait HUD, five regional boss identities and their actual ground effects, regional enemy names, offline economy explanation, audio settings, quick interrupts, selective Auto, Perfect Dodge and existing panels rendered.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            SessionState.SetBool(RunningKey, false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void PrepareRegionalCapture(int stage)
    {
        PrepareBossTraitCapture(stage, false);
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        typeof(HeroController).GetMethod("CancelDodge", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hero, null);
        hero.enabled = false;
        var skills = SkillManager.Instance;
        skills.enabled = false;
        skills.SetAutoCast(false);
        var enemies = EnemyManager.Instance;
        typeof(EnemyManager).GetField("_autoSpawn", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemies, false);
        foreach (var entry in BerserkIdle.Stats.StatManager.Instance.EquippedItems.Values)
            if (entry != null) hero.GetComponent<BerserkIdle.Equipment.HeroEquipmentView>().Equip(entry);
        var stats = BerserkIdle.Stats.StatManager.Instance;
        foreach (var slot in new[] { BerserkIdle.Equipment.EquipmentSlot.Weapon, BerserkIdle.Equipment.EquipmentSlot.Headgear, BerserkIdle.Equipment.EquipmentSlot.Outfit })
        {
            var item = stats.Database.items.Find(candidate => candidate != null && candidate.slot == slot);
            stats.AddOwnedItem(item.itemId);
            stats.EquipItem(item);
        }
        string[] types = { "Goblin", "Skeleton" };
        for (int i = 0; i < types.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_" + types[i] + ".prefab");
            var go = BerserkIdle.Core.PoolManager.Instance.Spawn(prefab, BattleLane.Position(hero.transform.position.x + 1.9f + i * 2.7f), Quaternion.identity);
            var mob = go.GetComponent<EnemyController>();
            enemies.RegisterEnemy(mob);
            StageManager.Instance.ConfigureMob(mob);
            mob.GetComponent<BerserkIdle.Animation.SimpleSpriteAnimator>().ManualUpdate(0.2f);
            mob.GetComponent<EnemyIntentView>().Refresh(mob, hero.transform.position);
        }
    }

    private static void PrepareRegionalBossCapture(int stage)
    {
        PrepareBossTraitCapture(stage, true);
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        hero.ConfigureVitals(100000, 0, 1);
        hero.Heal(hero.MaxHp);
    }

    private static void CheckRegionCapture(int stage)
    {
        UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
        var header = UnityEngine.Object.FindObjectOfType<TopHeaderUI>();
        var title = (TextMeshProUGUI)typeof(TopHeaderUI).GetField("_stageText", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(header);
        title.ForceMeshUpdate();
        if (title.isTextOverflowing || title.text != ExpeditionRegions.StageTitle(stage))
            throw new Exception("The new region title must fit beside AUDIO and reflect the actual stage.");
        foreach (var enemy in EnemyManager.Instance.ActiveEnemies)
            if (!enemy.HasRegionalVariant || string.IsNullOrEmpty(enemy.RegionalVariantName))
                throw new Exception("Regional combat captures require the actual named enemy variants.");
    }

    private static void PrepareQuickInterruptCapture()
    {
        PrepareBossTraitCapture(6, true);
        var stats = BerserkIdle.Stats.StatManager.Instance;
        foreach (var slot in new[] { BerserkIdle.Equipment.EquipmentSlot.Weapon, BerserkIdle.Equipment.EquipmentSlot.Headgear, BerserkIdle.Equipment.EquipmentSlot.Outfit })
        {
            var item = stats.Database.items.Find(candidate => candidate != null && candidate.slot == slot);
            if (item == null) throw new Exception("Quick interrupt captures require the starter equipment.");
            stats.AddOwnedItem(item.itemId);
            stats.EquipItem(item);
        }
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        typeof(HeroController).GetField("_dodgeCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hero, 3f);
        var skills = SkillManager.Instance;
        // Time is frozen for rendering; stop automatic zero-time casts between capture frames.
        skills.enabled = false;
        skills.LoadSkillAutoCastPreferences(34);
        skills.SetAutoCast(true);
        for (int i = 0; i < SkillManager.MaxSkillSlots; i++) skills.SetSkill(i, skills.EquippedSkills[i]);
        typeof(SkillManager).GetField("_castLock", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skills, 0f);
        StageManager.Instance.CurrentBoss.InitializeStats(10000, 10, 0);
        BeginTraitCaptureWarning(StageManager.Instance.CurrentBoss);
    }

    private static void CheckQuickInterruptLayout(bool expectedAction)
    {
        var skills = SkillManager.Instance;
        var bar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var slots = (SkillSlotUI[])typeof(SkillBarUI).GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(bar);
        for (int i = 0; i < slots.Length; i++) slots[i].UpdateCooldown(skills.GetCooldownRemaining(i), skills.EquippedSkills[i].cooldown);
        bar.RefreshInterrupts();
        CheckBossTraitLayout();
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        if (guide.ActionButton.interactable != expectedAction)
            throw new Exception("Journey quick interrupt action must reflect actual readiness and position: " + guide.Title
                + " / interrupt slot " + skills.GetReadyBossInterruptSlot());
        foreach (var text in bar.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) throw new Exception("Quick interrupt skill text overflows: " + text.name);
        }
    }

    private static void RefreshSkillAutomationHUD()
    {
        var bar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var slots = (SkillSlotUI[])typeof(SkillBarUI).GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(bar);
        var skills = SkillManager.Instance;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].UpdateCooldown(skills.GetCooldownRemaining(i), skills.EquippedSkills[i].cooldown);
            bool manual = i == 1 || i == 5;
            var badge = slots[i].transform.Find("ManualSkillBadge");
            if (manual && (badge == null || !badge.gameObject.activeInHierarchy))
                throw new Exception("Reserved stuns require a visible MANUAL badge in the live skill bar.");
            if (skills.IsSkillAutoCastEnabled(i) == manual)
                throw new Exception("The live skill Auto selection does not match its badges.");
            foreach (var label in slots[i].GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                if (label.isTextOverflowing) throw new Exception("Individual Auto skill bar text overflows: " + label.name);
            }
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

    private static void PrepareBossTraitCapture(int stage, bool challenge)
    {
        var stats = BerserkIdle.Stats.StatManager.Instance;
        stats.LoadFromSave(100000, 300, 10, 10, 0, null, null, adventureClaims: BerserkIdle.Stats.AdventurePath.Count,
            claimedGoalTiers: new[] { 6, 6, 6, 6 });
        StageManager.Instance.LoadProgress(stage, 15, false);
        UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        var trail = hero.GetComponent<GhostTrail>();
        trail.IsEmitting = false;
        trail.Tick(1f);
        trail.enabled = false;
        hero.ConfigureVitals(10000, 0, 1);
        hero.Heal(hero.MaxHp);
        typeof(HeroController).GetField("_protectionTimer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hero, 0f);
        var skills = SkillManager.Instance;
        skills.GetComponent<CombatEffects>().Tick(3);
        skills.GetComponent<SkillVisuals>().Tick(3);
        BattleFeedbackUI.Dismiss();
        foreach (var popup in UnityEngine.Object.FindObjectsOfType<DamagePopup>())
            BerserkIdle.Core.PoolManager.Instance.Despawn(popup.gameObject);
        SkillManager.Instance.SetAutoCast(true);
        if (challenge)
        {
            StageManager.Instance.TryChallengeBoss();
            PrepareTraitActor();
        }
    }

    private static void PrepareSkillPolishCapture(int slot)
    {
        PrepareBossTraitCapture(5, true);
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        var boss = StageManager.Instance.CurrentBoss;
        boss.InitializeStats(100000, 10, 0);
        var skills = SkillManager.Instance;
        skills.SetAutoCast(false);
        skills.SetSkill(slot, skills.EquippedSkills[slot]);
        typeof(SkillManager).GetField("_castLock", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skills, 0f);
        if (!skills.TryCastSkill(slot)) throw new Exception("The polish capture must cast a real skill: " + slot);
        boss.CentralizedUpdate(0.06f, hero.transform.position);
        skills.GetComponent<SkillVisuals>().Tick(0.16f);
        AdvanceEpicParticles();
    }

    private static void AdvanceEpicParticles()
    {
        foreach (var particle in SkillManager.Instance.GetComponent<CombatEffects>().GetComponentsInChildren<ParticleSystem>())
            particle.Simulate(0.16f, false, false, true);
    }

    private static void PrepareTraitActor()
    {
        var boss = StageManager.Instance.CurrentBoss;
        var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        boss.transform.position = BattleLane.Position(hero.transform.position.x + 2);
        boss.GetComponent<BerserkIdle.Animation.SimpleSpriteAnimator>().ManualUpdate(0.2f);
    }

    private static void BeginTraitCaptureWarning(EnemyController boss)
    {
        typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
        boss.CentralizedUpdate(0.01f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
        if (!boss.IsWindingUp) throw new Exception("Trait capture requires an actual Ground Slam warning.");
    }

    private static void CheckBossTraitLayout()
    {
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        guide.Refresh();
        var boss = StageManager.Instance.CurrentBoss;
        if (boss != null) boss.GetComponent<EnemyIntentView>().Refresh(boss, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
        Canvas.ForceUpdateCanvases();
        foreach (var root in new[] { guide.gameObject, UnityEngine.Object.FindObjectOfType<BossHealthBarUI>().gameObject })
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>())
            {
                text.ForceMeshUpdate();
                if (text.isTextOverflowing) throw new Exception("Boss trait HUD text overflows: " + text.name + " / " + text.text);
            }
    }

    private static void CheckPartyLayout()
    {
        Canvas.ForceUpdateCanvases();
        var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
        if (party == null || party.PurchaseModeButton == null) throw new Exception("Party training must be visible for capture.");
        foreach (var text in party.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) throw new Exception("Party training text overflows: " + text.name + " / " + text.text);
        }
    }

    private static void CheckPartySynergy(PartySynergy expected)
    {
        CheckPartyLayout();
        var party = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
        if (BerserkIdle.Stats.StatManager.Instance.ActivePartySynergy != expected
            || !party.transform.Find("PartySynergy").GetComponent<TextMeshProUGUI>().text.Contains(PartySynergies.Get(expected).Name))
            throw new Exception("The captured formation must match the active combat synergy: " + expected);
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

    private static void CheckAdventureLayout()
    {
        Canvas.ForceUpdateCanvases();
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        if (guide == null) throw new Exception("The adventure guide is missing.");
        foreach (var label in guide.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Adventure guide text overflows: " + label.text);
        }
    }

    private static void CheckLoadoutLayout()
    {
        Canvas.ForceUpdateCanvases();
        var popup = UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>();
        if (popup == null || !popup.IsOpen) throw new Exception("The equipment-sets modal must be visible for capture.");
        foreach (var label in popup.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Equipment-set text overflows: " + label.name + " / " + label.text);
        }
    }

    private static void CheckSkillTrainingLayout()
    {
        Canvas.ForceUpdateCanvases();
        var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
        if (popup == null || !popup.IsOpen) throw new Exception("The skill-training modal must be visible for capture.");
        foreach (var label in popup.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Skill training text overflows: " + label.name + " / " + label.text);
        }
    }

    private static void CheckSearchLayout()
    {
        Canvas.ForceUpdateCanvases();
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        if (inventory == null || inventory.SearchInput == null || inventory.ResetButton == null)
            throw new Exception("Equipment search controls must be visible for capture.");
        foreach (var child in inventory.GetComponentsInChildren<TextMeshProUGUI>())
        {
            if (child.GetComponentInParent<ItemCardUI>() != null || child == inventory.SearchInput.textComponent) continue;
            child.ForceMeshUpdate();
            if (child.isTextOverflowing) throw new Exception("Equipment search text overflows: " + child.name + " / " + child.text);
        }
    }

    private static void CheckJournalLayout()
    {
        Canvas.ForceUpdateCanvases();
        var journal = UnityEngine.Object.FindObjectOfType<AdventureJournalUI>();
        if (journal == null || !journal.IsOpen || journal.Scroll.content.childCount != BerserkIdle.Stats.AdventurePath.Count)
            throw new Exception("The Journey journal must display the complete objective list.");
        foreach (var text in journal.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) throw new Exception("Journal text overflows: " + text.name + " / " + text.text);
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

        var heroVitals = hero.GetComponent<BerserkIdle.UI.HeroHealthBarUI>();
        if (heroVitals != null && heroVitals.LabelTransform != null
            && Mathf.Abs(label.transform.position.y - heroVitals.LabelTransform.position.y) < 0.55f)
            throw new Exception("Boss and elite intent labels must remain vertically separated from the hero health label.");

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
        foreach (var motion in UnityEngine.Object.FindObjectsOfType<UIPanelMotion>())
        {
            DG.Tweening.DOTween.Complete(motion.GetComponent<CanvasGroup>());
            var card = motion.transform.Find("Card");
            DG.Tweening.DOTween.Complete(card != null ? card : motion.transform);
        }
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
        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        if (gacha != null) gacha.RefreshResultLayout();
        Canvas.ForceUpdateCanvases();
        CheckDialogRendering();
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

    private static void CheckDialogRendering()
    {
        foreach (var image in UnityEngine.Object.FindObjectsOfType<Image>())
        {
            if (image.name != "Card" || image.transform.parent == null
                || image.transform.parent.GetComponent<UIPanelMotion>() == null) continue;
            float alpha = image.color.a * image.canvasRenderer.GetInheritedAlpha();
            if (image.sprite != null)
            {
                Sprite sprite = image.sprite;
                Vector4 border = sprite.border;
                Rect rect = sprite.textureRect;
                int x = Mathf.FloorToInt(rect.xMin + (rect.width + border.x - border.z) * 0.5f);
                int y = Mathf.FloorToInt(rect.yMin + (rect.height + border.y - border.w) * 0.5f);
                RenderTexture previous = RenderTexture.active;
                var target = RenderTexture.GetTemporary(sprite.texture.width, sprite.texture.height, 0, RenderTextureFormat.ARGB32);
                var sample = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                try
                {
                    Graphics.Blit(sprite.texture, target);
                    RenderTexture.active = target;
                    sample.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
                    sample.Apply();
                    alpha *= sample.GetPixel(0, 0).a;
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(target);
                    UnityEngine.Object.Destroy(sample);
                }
            }
            if (alpha < 0.98f)
                throw new Exception("Modal content must hide the underlying HUD after its reveal: " + image.transform.parent.name);
        }

        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        if (gacha == null) return;
        var data = new SerializedObject(gacha);
        var panel = (GameObject)data.FindProperty("_resultPanel").objectReferenceValue;
        if (panel == null || !panel.activeInHierarchy) return;
        var content = (Transform)data.FindProperty("_resultContainer").objectReferenceValue;
        var viewport = content.parent as RectTransform;
        var corners = new Vector3[4];
        foreach (var card in content.GetComponentsInChildren<ItemCardUI>())
        {
            var cardRect = (RectTransform)card.transform;
            cardRect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                float x = viewport.InverseTransformPoint(corner).x;
                if (x < viewport.rect.xMin - 1f || x > viewport.rect.xMax + 1f)
                    throw new Exception("Summon reward columns must fit inside the portrait viewport.");
            }
            foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (string.IsNullOrEmpty(label.text)) continue;
                label.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                    if (!cardRect.rect.Contains((Vector2)cardRect.InverseTransformPoint(corner)))
                        throw new Exception("Summon reward text must remain inside its card when the viewport resizes: " + label.name);
            }
        }
    }
}
