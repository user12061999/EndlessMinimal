using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using BerserkIdle.Equipment;
using BerserkIdle.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

// Copy Tests/Editor into the isolated validation project's Assets/Editor before running.
[InitializeOnLoad]
public static class CombatPlayValidation
{
    private enum Phase { Start, GachaPull, GachaResults, InventoryAndBoss, RespawnAndTimeout, Party, Goals, QualityPreviewOpen, QualityPreview, Progression, Collection, FullInventory, EquipReusedItem, ItemDetails, ItemDetailsClosed, ItemDetailsBackdrop, Finish }

    private const string RunningKey = "BerserkIdle.PlayValidation.Running";
    private static double _deadline;
    private static Phase _phase;
    private static int _waitFrame;
    private static int _assertions;
    private static int _highestStage;
    private static float _runStarted;
    private static float _nextPurchase;
    private static string _runtimeError;
    private static HeroController _hero;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static UIManager _ui;
    private static TrainingTabUI _training;
    private static BossHealthBarUI _bossUI;
    private static Scene _combatScene;
    private static GameObject _ghostRoot;
    private static HashSet<int> _fullInventoryCardInstances;
    private static int _fullInventoryCardCount;
    private static string _enhancedItemId;
    private static EquipmentDetailsUI _itemDetails;
    private static string _qualityPreviewItemId;

    static CombatPlayValidation()
    {
        EditorApplication.update += Update;
        Application.logMessageReceived += (message, trace, type) =>
        {
            if (SessionState.GetBool(RunningKey, false) && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                _runtimeError = message + "\n" + trace;
            if (SessionState.GetBool(RunningKey, false) && type == LogType.Warning
                && (message.Contains("AnimationData missing") || message.Contains("The character with Unicode")))
                _runtimeError = message;
        };
    }

    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath);
            var save = UnityEngine.Object.FindObjectOfType<SaveSystem>();
            var data = new SerializedObject(save);
            data.FindProperty("_saveFileName").stringValue = "scene_validation_" + Guid.NewGuid().ToString("N") + ".json";
            data.ApplyModifiedPropertiesWithoutUndo();
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static void Update()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        if (_deadline == 0) _deadline = EditorApplication.timeSinceStartup + 180;
        try
        {
            if (_runtimeError != null) throw new Exception("Runtime error: " + _runtimeError);
            if (EditorApplication.timeSinceStartup > _deadline) throw new Exception("Play validation exceeded its time limit.");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount < 4) return;
            if (_phase == Phase.Start) Begin();
            else if (_phase == Phase.GachaPull && Time.frameCount >= _waitFrame) ValidateGachaPull();
            else if (_phase == Phase.GachaResults && Time.frameCount >= _waitFrame) ValidateGachaResults();
            else if (_phase == Phase.InventoryAndBoss && Time.frameCount >= _waitFrame) ValidateInventoryAndBoss();
            else if (_phase == Phase.RespawnAndTimeout && !_hero.IsDead) ValidateRespawnAndTimeout();
            else if (_phase == Phase.Party && Time.frameCount >= _waitFrame) ValidatePartyControls();
            else if (_phase == Phase.Goals && Time.frameCount >= _waitFrame) ValidateGoalsControls();
            else if (_phase == Phase.QualityPreviewOpen && Time.frameCount >= _waitFrame) OpenQualityPreview();
            else if (_phase == Phase.QualityPreview && Time.frameCount >= _waitFrame) ValidateQualityPreview();
            else if (_phase == Phase.Progression) RunProgression();
            else if (_phase == Phase.Collection && Time.frameCount >= _waitFrame) OpenFullInventory();
            else if (_phase == Phase.FullInventory && Time.frameCount >= _waitFrame) ValidateFullInventoryReuse();
            else if (_phase == Phase.EquipReusedItem && Time.frameCount >= _waitFrame) ValidateReusedEquipment();
            else if (_phase == Phase.ItemDetails && Time.frameCount >= _waitFrame) ValidateItemDetails();
            else if (_phase == Phase.ItemDetailsClosed && Time.frameCount >= _waitFrame) FinishItemDetails();
            else if (_phase == Phase.ItemDetailsBackdrop && Time.frameCount >= _waitFrame) ValidateItemDetailsBackdrop();
            else if (_phase == Phase.Finish && Time.frameCount >= _waitFrame && !_combatScene.isLoaded) Finish();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static void Begin()
    {
        _hero = UnityEngine.Object.FindObjectOfType<HeroController>();
        _stats = UnityEngine.Object.FindObjectOfType<StatManager>();
        _stage = UnityEngine.Object.FindObjectOfType<StageManager>();
        _enemies = UnityEngine.Object.FindObjectOfType<EnemyManager>();
        _ui = UnityEngine.Object.FindObjectOfType<UIManager>();
        _bossUI = UnityEngine.Object.FindObjectOfType<BossHealthBarUI>();
        Check(_hero != null && _stats != null && _stage != null && _enemies != null && _ui != null, "Scene systems start");
        Check(UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>() != null
            && Mathf.Abs(_hero.transform.position.y - BattleLane.GroundY) < 0.001f,
            "The playable scene starts on the side-view battlefield");
        Check(_hero.MaxHp == _stats.TotalHp && _hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk, "Scene startup applies equipped stats");
        ValidateEquipmentCatalogue();
        Time.timeScale = 20;
        Time.maximumDeltaTime = 0.1f;
        Application.targetFrameRate = 300;
        SkillManager.Instance.SetAutoCast(false);
        var skillBar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        SkillSlotUI[] slots = skillBar.GetComponentsInChildren<SkillSlotUI>();
        Check(slots.Length == 6 && slots.All(slot => !string.IsNullOrEmpty(Get<TextMeshProUGUI>(slot, "_skillLabel").text)), "All skill slots have readable names or an empty label");
        Check(slots.All(slot => Get<Image>(slot, "_cooldownOverlay").type == Image.Type.Filled && Get<Image>(slot, "_cooldownOverlay").sprite != null), "Skill cooldown overlays have a sprite and use radial fill");
        Check(!SkillManager.Instance.IsSkillUnlocked(4) && !SkillManager.Instance.IsSkillUnlocked(5), "Advanced skills start locked in stage one");

        _ui.SwitchTab(NavTab.Training);
        _training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        var stanceButton = _training.transform.Find("CombatStance_Assault").GetComponent<Button>();
        Check(stanceButton != null && Get<TextMeshProUGUI>(_training, "_stanceDescription") != null,
            "Training exposes a stance choice and explains its effects");
        Check(!GetWorldRect(stanceButton.transform as RectTransform).Overlaps(
            GetWorldRect(Get<Button>(_training, "_critUpgradeBtn").transform.parent as RectTransform))
            && !GetWorldRect(stanceButton.transform as RectTransform).Overlaps(
                GetWorldRect(Get<Button>(_training, "_purchaseModeBtn").transform as RectTransform)),
            "Stance choice stays clear of training rows and purchase controls");
        var balancedAttack = _stats.TotalAtk;
        ClickUI(stanceButton);
        Check(_stats.SelectedStance == CombatStance.Assault && _stats.TotalAtk > balancedAttack,
            "Clicking the visible stance control changes actual combat stats");
        _training.CycleCombatStance();
        Check(_stats.SelectedStance == CombatStance.Assault, "Repeated UI input cannot bypass the stance cooldown");
        for (int i = 0; i < 3; i++)
        {
            _stats.TickStanceCooldown(CombatStances.SwitchCooldown);
            _training.CycleCombatStance();
        }
        Check(_stats.SelectedStance == CombatStance.Balanced, "All four stances can be cycled back to Balanced");
        Get<Button>(_training, "_purchaseModeBtn").onClick.Invoke();
        Check(_training.RequestedCount == 10, "Purchase control selects x10");
        UpgradeQuote quote = _stats.GetUpgradeQuote(TrainingStat.Attack, 10);
        int oldLevel = _stats.AtkLevel;
        var oldGold = _stats.Gold;
        Get<Button>(_training, "_atkUpgradeBtn").onClick.Invoke();
        Check(_stats.AtkLevel == oldLevel + quote.Count && _stats.Gold == oldGold - quote.Cost, "Training button buys the displayed batch");
        Get<Button>(_training, "_purchaseModeBtn").onClick.Invoke();
        Check(_training.RequestedCount == int.MaxValue && Get<TextMeshProUGUI>(_training, "_purchaseModeText").text.Contains("MAX"), "Purchase control selects Max");
        Get<Button>(_training, "_purchaseModeBtn").onClick.Invoke();
        Check(_training.RequestedCount == 1, "Purchase control cycles back to x1");

        _ui.SwitchTab(NavTab.Gacha);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.GachaPull;
    }

    private static void ValidateGachaPull()
    {
        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        var collectionButton = Get<Button>(gacha, "_claimCollectionBtn");
        Check(collectionButton != null && collectionButton.interactable
            && collectionButton.GetComponentInChildren<TextMeshProUGUI>().text == "CLAIM ALL EQUIPMENT",
            "The summon screen clearly offers the complete equipment collection");
        var collectionBounds = GetWorldRect(collectionButton.transform as RectTransform);
        Check(!collectionBounds.Overlaps(GetWorldRect(Get<Button>(gacha, "_pull1Btn").transform as RectTransform))
            && !collectionBounds.Overlaps(GetWorldRect(Get<Button>(gacha, "_pull10Btn").transform as RectTransform)),
            "The collection button stays clear of both summon buttons");
        int oldDiamonds = _stats.Diamonds;
        int owned = _stats.OwnedItems.Values.Sum();
        ClickUI(Get<Button>(gacha, "_pull10Btn"));
        Check(_stats.Diamonds == oldDiamonds - 270 && _stats.OwnedItems.Values.Sum() == owned + 10, "Ten-pull costs 270 diamonds and grants ten items");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.GachaResults;
    }

    private static void ValidateEquipmentCatalogue()
    {
        var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
        var view = _hero.GetComponent<HeroEquipmentView>();
        var rider = _hero.transform.Find("VisualRoot/Character/Rider");
        foreach (var item in database.items)
        {
            view.Equip(item);
            Check(_hero.GetComponentsInChildren<SpriteRenderer>(true).Any(renderer => renderer.gameObject.activeInHierarchy
                && renderer.enabled && !renderer.forceRenderingOff && renderer.sprite == item.DisplaySprite),
                "Equipped catalogue item has a visible character sprite: " + item.itemId + " / " + item.VisualRootPath);
            foreach (var part in item.VisualParts)
            {
                var transform = rider.Find(part.rendererPath);
                var renderer = transform != null ? transform.GetComponent<SpriteRenderer>() : null;
                Check(renderer != null && renderer.sprite == part.sprite && renderer.enabled && !renderer.forceRenderingOff
                    && renderer.gameObject.activeInHierarchy,
                    "Every multipart equipment piece becomes visible: " + item.itemId + " / " + part.rendererPath);
            }
            view.Unequip(item.slot);
            Check(!_hero.GetComponentsInChildren<SpriteRenderer>().Any(renderer => renderer.enabled && renderer.sprite == item.DisplaySprite),
                "Unequipping a catalogue item hides its entire visual: " + item.itemId);
        }
        foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot))) view.Unequip(slot);
        foreach (var item in _stats.EquippedItems.Values) view.Equip(item);
    }

    private static void ValidateGachaResults()
    {
        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        Check(Get<GameObject>(gacha, "_resultPanel").activeSelf, "Gacha results open");
        var resultCard = Get<Transform>(gacha, "_resultContainer").GetComponentInChildren<ItemCardUI>();
        var resultItem = Get<EquipmentDataSO>(resultCard, "_data");
        Check(resultCard != null
            && Get<Button>(resultCard, "_equipBtn").interactable
            && Get<TextMeshProUGUI>(resultCard, "_btnText").text == "EQUIP NOW",
            "Gacha reward cards let the player equip an item directly from the result preview");
        Get<Button>(resultCard, "_equipBtn").onClick.Invoke();
        Check(_stats.EquippedItems.TryGetValue(resultItem.slot, out var directlyEquipped)
            && directlyEquipped != null && directlyEquipped.itemId == resultItem.itemId,
            "Using a summoned reward equips its visible character sprite immediately");
        Check(_hero.GetComponentsInChildren<SpriteRenderer>(true).Any(renderer => renderer.gameObject.activeInHierarchy
            && renderer.enabled && renderer.sprite == resultItem.DisplaySprite),
            "The summoned item's sprite appears on an active character equipment part: " + resultItem.itemId
                + " / " + resultItem.VisualRootPath);
        var resultCards = Get<Transform>(gacha, "_resultContainer").GetComponentsInChildren<ItemCardUI>();
        Check(resultCards.Length > 0 && resultCards.Length <= 10
            && resultCards.Select(card => Get<EquipmentDataSO>(card, "_data").itemId).Distinct().Count() == resultCards.Length
            && resultCards.Sum(card =>
            {
                var countLabel = Get<TextMeshProUGUI>(card, "_countText");
                string countText = countLabel != null ? countLabel.text : string.Empty;
                if (countText.StartsWith("x", StringComparison.Ordinal) && int.TryParse(countText.Substring(1), out int count))
                    return count;

                var rewardLabel = Get<TextMeshProUGUI>(card, "_statText");
                string rewardText = rewardLabel != null ? rewardLabel.text : string.Empty;
                Match received = Regex.Match(rewardText, @"(?:^|\n)RECEIVED x(\d+)(?:\s|$)");
                return received.Success && int.TryParse(received.Groups[1].Value, out int receivedCount)
                    ? receivedCount : 1;
            }) == 10,
            "Grouped rewards display counts that sum to all ten items");
        ClickUI(Get<Button>(gacha, "_closeResultBtn"));
        Check(!Get<GameObject>(gacha, "_resultPanel").activeSelf, "Gacha results close");
        _ui.SwitchTab(NavTab.Inventory);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.InventoryAndBoss;
    }

    private static void ValidateInventoryAndBoss()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var cards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        var cardInstances = new HashSet<int>(cards.Select(card => card.GetInstanceID()));
        Check(cards.Length == _stats.OwnedItems.Count, "Inventory shows exactly one card for each owned item");
        Check(cards.All(card =>
        {
            var title = Get<TextMeshProUGUI>(card, "_nameText");
            var stats = Get<TextMeshProUGUI>(card, "_statText");
            var action = Get<Button>(card, "_equipBtn").GetComponent<RectTransform>();
            var details = Get<Button>(card, "_detailsBtn").GetComponent<RectTransform>();
            return !CardRect(title.rectTransform, card.transform).Overlaps(CardRect(stats.rectTransform, card.transform))
                && !CardRect(stats.rectTransform, card.transform).Overlaps(CardRect(action, card.transform))
                && !CardRect(action, card.transform).Overlaps(CardRect(details, card.transform))
                && !CardRect(stats.rectTransform, card.transform).Overlaps(CardRect(details, card.transform));
        }), "Inventory titles, bonuses and equip controls have separate readable areas");
        var inventoryScroll = inventory.GetComponent<ScrollRect>();
        var inventoryGrid = Get<Transform>(inventory, "_itemsContainer").GetComponent<GridLayoutGroup>();
        Check(inventoryScroll != null && inventoryScroll.vertical && !inventoryScroll.horizontal
            && inventoryScroll.verticalScrollbar != null
            && inventoryGrid.constraint == GridLayoutGroup.Constraint.FixedColumnCount
            && inventoryGrid.constraintCount == 1,
            "Equipment cards use a full-width vertical scrolling list");
        Canvas.ForceUpdateCanvases();
        Check(inventoryScroll.content.rect.height > inventoryScroll.viewport.rect.height,
            "The equipment list has enough content to exercise scrolling");
        float previousScroll = inventoryScroll.content.anchoredPosition.y;
        var scrollHit = RaycastUI(inventoryScroll.viewport, out var scrollEvent);
        var scrollReceiver = ExecuteEvents.GetEventHandler<IScrollHandler>(scrollHit);
        Check(scrollReceiver == inventoryScroll.gameObject, "Equipment cards forward scroll input to their inventory");
        scrollEvent.scrollDelta = new Vector2(0f, -10f);
        ExecuteEvents.Execute(scrollReceiver, scrollEvent, ExecuteEvents.scrollHandler);
        Check(inventoryScroll.content.anchoredPosition.y > previousScroll,
            "Scrolling over the equipment list actually moves its content");
        inventoryScroll.StopMovement();
        inventoryScroll.verticalNormalizedPosition = 1f;
        var equippedCard = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>()
            .FirstOrDefault(card =>
            {
                var data = Get<EquipmentDataSO>(card, "_data");
                return data != null && _stats.EquippedItems.TryGetValue(data.slot, out var current)
                    && current != null && current.itemId == data.itemId;
            });
        Check(equippedCard != null, "Inventory exposes the currently equipped gear");
        var equippedData = Get<EquipmentDataSO>(equippedCard, "_data");
        Check(Get<TextMeshProUGUI>(equippedCard, "_btnText").text == "Unequip"
            && Get<Button>(equippedCard, "_equipBtn").interactable,
            "An equipped item has a working unequip action");
        Get<Button>(equippedCard, "_equipBtn").onClick.Invoke();
        Check(!_stats.EquippedItems.ContainsKey(equippedData.slot), "Unequipping a card removes its equipped bonuses");
        var unequippedCard = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>()
            .FirstOrDefault(card => Get<EquipmentDataSO>(card, "_data")?.itemId == equippedData.itemId
                && Get<TextMeshProUGUI>(card, "_btnText").text == "Equip");
        Check(unequippedCard != null && Get<TextMeshProUGUI>(unequippedCard, "_btnText").text == "Equip",
            "The unequipped item remains in inventory and can be re-equipped");
        Get<Button>(unequippedCard, "_equipBtn").onClick.Invoke();
        Check(_stats.EquippedItems.TryGetValue(equippedData.slot, out var reequipped)
            && reequipped != null && reequipped.itemId == equippedData.itemId,
            "Equipping a card restores the selected equipment to its original slot");
        var refreshedCards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        Check(refreshedCards.Length == cards.Length && refreshedCards.All(card => cardInstances.Contains(card.GetInstanceID())),
            "Equipping and unequipping reuse the same inventory cards");
        var filterButton = Get<Button>(inventory, "_filterButton");
        for (int slot = 0; slot < 5; slot++)
        {
            ClickUI(filterButton);
            var filteredCards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
            int expected = _stats.OwnedItems.Keys.Count(id => _stats.Database.GetItemById(id)?.slot == (EquipmentSlot)slot);
            Check(filteredCards.Length == expected && filteredCards.All(card => Get<EquipmentDataSO>(card, "_data").slot == (EquipmentSlot)slot),
                "Inventory filter shows exactly the owned items in slot " + slot);
            Check(filteredCards.All(card => cardInstances.Contains(card.GetInstanceID())),
                "Changing inventory filters reuses existing cards");
        }
        ClickUI(filterButton);
        refreshedCards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        Check(refreshedCards.Length == cards.Length && refreshedCards.All(card => cardInstances.Contains(card.GetInstanceID()))
            && Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>(true).Length == cards.Length,
            "Returning to all equipment restores the list without extra hidden cards");
        _ui.SwitchTab(NavTab.Training);
        _stage.LoadProgress(1, 15, false);
        Get<Button>(_bossUI, "_challengeBossBtn").onClick.Invoke();
        Check(_stage.State == StageState.BossFight && _enemies.AliveEnemyCount == 1, "Challenge button starts one registered boss");
        var skills = SkillManager.Instance;
        skills.SetSkill(0, skills.EquippedSkills[0]);
        _stage.CurrentBoss.transform.position = _hero.transform.position + Vector3.right;
        var skillBar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var firstSlot = skillBar.GetComponentsInChildren<SkillSlotUI>().First(slot => slot.name == "Slot_0");
        var beforeSkill = _stage.CurrentBoss.CurrentHp;
        Get<Button>(firstSlot, "_button").onClick.Invoke();
        Check(_stage.CurrentBoss.CurrentHp < beforeSkill && skills.GetCooldownRemaining(0) > 0, "Named skill button deals damage and starts cooldown");
        beforeSkill = _stage.CurrentBoss.CurrentHp;
        Get<Button>(firstSlot, "_button").onClick.Invoke();
        Check(_stage.CurrentBoss.CurrentHp == beforeSkill, "Repeated manual clicks cannot bypass skill cooldown");
        skills.SetAutoCast(true);
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        var boss = _stage.CurrentBoss;
        _hero.GetComponent<HeroCombat>().DealDamage(boss, boss.MaxHp * 2, false, Vector2.right);
        Check(_stage.CurrentStage == 2 && _stats.Gold == gold + 100 && _stats.Diamonds == diamonds + 25, "Boss victory grants exactly the advertised stage-one reward");
        Check(Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("VICTORY"), "Victory feedback is visible");

        _stage.LoadProgress(2, 15, false);
        Get<Button>(_bossUI, "_challengeBossBtn").onClick.Invoke();
        _hero.TakeDamage(_hero.MaxHp * 100);
        Check(_hero.IsDead && _stage.State == StageState.FarmingMobs && !_stage.AutoChallengeBoss, "Boss defeat leaves the stage in farm mode");
        _phase = Phase.RespawnAndTimeout;
    }

    private static void ValidateRespawnAndTimeout()
    {
        Check(_hero.CurrentHp == _hero.MaxHp, "Hero actually respawns at full health");
        _stage.LoadProgress(2, 15, true);
        _stage.Tick(0.01f);
        Check(_stage.State == StageState.BossFight, "Auto boss starts when the wave is complete");
        var chargedBoss = _stage.CurrentBoss;
        chargedBoss.transform.position = _hero.transform.position + Vector3.right;
        Set(chargedBoss, "_heavyAttackCooldown", 0f);
        chargedBoss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(chargedBoss.IsWindingUp && chargedBoss.GetComponent<EnemyIntentView>() != null,
            "Actual scene boss creates a visible heavy-attack telegraph");
        Check(Vector2.Distance(chargedBoss.HeavyAttackCenter, _hero.transform.position) < 0.001f,
            "The playable boss locks a ground-targeted warning at the player's starting position");
        Check(chargedBoss.GetComponent<BerserkIdle.Animation.SimpleSpriteAnimator>().CurrentClipName == "Attack"
            && !chargedBoss.GetComponent<BerserkIdle.Animation.SimpleSpriteAnimator>().IsPlaying,
            "Boss holds a visible attack pose while winding up");
        var interrupts = chargedBoss.InterruptCount;
        int interruptSlot = Enumerable.Range(0, SkillManager.MaxSkillSlots).First(slot =>
            SkillManager.Instance.EquippedSkills[slot] != null
            && SkillManager.Instance.EquippedSkills[slot].skillType == SkillType.ThunderStrike);
        SkillManager.Instance.SetSkill(interruptSlot, SkillManager.Instance.EquippedSkills[interruptSlot]);
        Set(SkillManager.Instance, "_castLock", 0f);
        Check(SkillManager.Instance.TryCastSkill(interruptSlot) && !chargedBoss.IsWindingUp
            && chargedBoss.InterruptCount == interrupts + 1,
            "The equipped stun skill interrupts the scene boss and grants exposure");
        // Gacha upgrades can make the interrupt lethal; exercise timeout in a fresh encounter.
        _stage.LoadProgress(2, 15, true);
        _stage.Tick(0.01f);
        Check(_stage.State == StageState.BossFight, "A fresh boss encounter starts for timeout validation");
        Set(_stage, "_bossTimer", 0.01f);
        _stage.Tick(0.1f);
        Check(_stage.State == StageState.FarmingMobs && _stage.LastDefeatReason == "timeout" && !_stage.AutoChallengeBoss, "Timeout switches safely to farming");
        Check(Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("TIME UP"), "Timeout gives actionable feedback");
        _stage.LoadProgress(3, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(4) && !SkillManager.Instance.IsSkillUnlocked(5), "Stage three unlocks Blade Storm only");
        var slots = UnityEngine.Object.FindObjectOfType<SkillBarUI>().GetComponentsInChildren<SkillSlotUI>();
        Check(Get<Button>(slots.First(slot => slot.name == "Slot_4"), "_button").interactable
            && !Get<Button>(slots.First(slot => slot.name == "Slot_5"), "_button").interactable, "Skill buttons follow stage unlocks");
        _stage.LoadProgress(5, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(5), "Stage five unlocks Berserk Roar");
        _ui.SwitchTab(NavTab.Party);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.Party;
    }

    private static void ValidatePartyControls()
    {
        var partyUI = UnityEngine.Object.FindObjectOfType<PartyTabUI>();
        Check(partyUI != null && _ui.CurrentTab == NavTab.Party, "The formation tab opens its recruitment controls");
        _stats.AddGold(10000, false);
        BigDouble gold = _stats.Gold;
        ClickUI(partyUI.TrainingButton(CompanionRole.Ranger));
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == 1 && _stats.Gold == gold - 100,
            "Clicking recruit charges the displayed price and creates the ranger");
        ClickUI(partyUI.TrainingButton(CompanionRole.Mage));
        ClickUI(partyUI.TrainingButton(CompanionRole.Priest));
        Check(_stats.DeployedCompanionCount == 2 && !partyUI.DeploymentButton(CompanionRole.Priest).interactable,
            "The formation UI enforces its two support slots");
        ClickUI(partyUI.DeploymentButton(CompanionRole.Mage));
        ClickUI(partyUI.DeploymentButton(CompanionRole.Priest));
        Check(_stats.IsCompanionDeployed(CompanionRole.Priest) && !_stats.IsCompanionDeployed(CompanionRole.Mage),
            "Real UI input swaps a resting mage for the priest");
        var party = _hero.GetComponent<PartyManager>();
        Check(party != null && party.GetCompanion(CompanionRole.Ranger) != null && party.GetCompanion(CompanionRole.Priest) != null,
            "Recruitment produces animated support actors in the real scene");
        foreach (var text in partyUI.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Formation label fits: " + text.name);
        }
        ClickUI(Get<Button>(_ui, "_tabGoalsBtn"));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.Goals;
    }

    private static void ValidateGoalsControls()
    {
        var goals = UnityEngine.Object.FindObjectOfType<GoalsTabUI>();
        Check(goals != null && _ui.CurrentTab == NavTab.Goals && _stats.CanClaimGoal(ExpeditionGoal.Training),
            "The Goals tab shows the completed training milestone from actual purchases");
        foreach (var text in goals.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Goal label fits: " + text.name);
        }
        int tier = _stats.GetClaimedGoalTiers(ExpeditionGoal.Training);
        GoalReward reward = ExpeditionGoals.Reward(ExpeditionGoal.Training, tier);
        BigDouble gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        int saveCalls = 0;
        Action saved = () => saveCalls++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(goals.ClaimButton(ExpeditionGoal.Training));
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(_stats.Gold == gold + reward.Gold && _stats.Diamonds == diamonds + reward.Diamonds
            && _stats.GetClaimedGoalTiers(ExpeditionGoal.Training) == tier + 1 && saveCalls == 1,
            "A real goal button pays exactly its preview and saves the claim immediately");
        Check(!goals.ClaimButton(ExpeditionGoal.Training).interactable,
            "The next incomplete training milestone disables its claim button");
        gold = _stats.Gold;
        diamonds = _stats.Diamonds;
        ClickUI(goals.ClaimButton(ExpeditionGoal.Training));
        Check(_stats.Gold == gold && _stats.Diamonds == diamonds,
            "Repeated pointer input cannot duplicate a claimed goal reward");
        string expectedBadge = _stats.ClaimableGoalCount > 0 ? $"GOALS ({_stats.ClaimableGoalCount})" : "GOALS";
        Check(Get<Button>(_ui, "_tabGoalsBtn").GetComponentInChildren<TextMeshProUGUI>().text == expectedBadge,
            "The navigation badge tracks available rewards after a claim");
        Time.timeScale = 0;
        _ui.SwitchTab(NavTab.Inventory);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.QualityPreviewOpen;
    }

    private static void OpenQualityPreview()
    {
        _qualityPreviewItemId = _stats.OwnedItems.Keys.First(id =>
        {
            var item = _stats.Database.GetItemById(id);
            return item.slot == EquipmentSlot.Weapon && Enumerable.Range(0, WeaponQuality.Count)
                .Any(quality => _stats.GetOwnedEquipment(_stats.Database.GetWeaponQuality(item.FamilyId, (Rarity)quality).itemId) == null);
        });
        UnityEngine.Object.FindObjectOfType<InventoryTabUI>().ShowItemDetails(_stats.Database.GetItemById(_qualityPreviewItemId));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.QualityPreview;
    }

    private static void ValidateQualityPreview()
    {
        var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        var original = _stats.Database.GetItemById(_qualityPreviewItemId);
        var locked = Enumerable.Range(0, WeaponQuality.Count).Select(quality => _stats.Database.GetWeaponQuality(original.FamilyId, (Rarity)quality))
            .First(item => _stats.GetOwnedEquipment(item.itemId) == null);
        var gold = _stats.Gold;
        var attack = _stats.TotalAtk;
        int owned = _stats.OwnedItems.Count;
        ClickUI(details.QualityButton(locked.rarity));
        Check(details.SelectedItemId == locked.itemId && !Get<Button>(details, "_equipBtn").interactable
            && !Get<Button>(details, "_enhanceBtn").interactable,
            "A real quality selector previews an unowned variant with equip and enhancement locked");
        ClickUI(Get<Button>(details, "_equipBtn"));
        ClickUI(Get<Button>(details, "_enhanceBtn"));
        Check(_stats.Gold == gold && _stats.TotalAtk == attack && _stats.OwnedItems.Count == owned,
            "Previewing and pressing locked quality actions cannot grant ownership, spend currency, or change combat stats");
        for (int quality = 0; quality < WeaponQuality.Count; quality++)
        {
            ClickUI(details.QualityButton((Rarity)quality));
            var selected = _stats.Database.GetItemById(details.SelectedItemId);
            Check(selected.rarity == (Rarity)quality && selected.FamilyId == original.FamilyId
                && Get<Image>(details, "_icon").sprite == original.DisplaySprite,
                "All quality buttons retain the family's shared icon and select the requested tier");
            foreach (var label in details.GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                Check(!label.isTextOverflowing, "Weapon quality label fits: " + label.name);
            }
        }
        ClickUI(Get<Button>(details, "_closeBtn"));
        Time.timeScale = 20;
        _ui.SwitchTab(NavTab.Training);
        ValidateExpeditionProgression();
        _stage.LoadProgress(2, 0, false);
        _runStarted = Time.time;
        _nextPurchase = Time.time;
        _highestStage = _stage.CurrentStage;
        _phase = Phase.Progression;
    }

    private static void ValidateExpeditionProgression()
    {
        _stage.LoadProgress(10, 15, false);
        Check(_stage.TryChallengeBoss(), "The last boss in a region can be challenged");
        _stage.CurrentBoss.TakeDamage(_stage.CurrentBoss.MaxHp * 2, false, Vector2.right);
        var header = UnityEngine.Object.FindObjectOfType<TopHeaderUI>();
        Check(_stage.CurrentStage == 11 && Get<TextMeshProUGUI>(header, "_stageText").text == ExpeditionRegions.StageTitle(11),
            "Defeating a region's final boss advances the visible expedition title");
        var battlefield = UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>();
        Check(MatchesRegion(battlefield, 11),
            "Actual boss victory changes the entire battlefield to its next region");
        _stage.LoadProgress(1, 0, false);
        Check(SaveSystem.Instance.LoadGame() && _stage.CurrentStage == 11
            && Get<TextMeshProUGUI>(header, "_stageText").text == ExpeditionRegions.StageTitle(11),
            "The victory save restores the expedition stage and its header");
        Check(MatchesRegion(battlefield, 11),
            "Loading saved progression also restores every region color");
    }

    private static bool MatchesRegion(SideScrollBattlefield battlefield, int stage)
    {
        ExpeditionRegion region = ExpeditionRegions.Get(stage);
        return battlefield.GetComponentsInChildren<SpriteRenderer>().All(tile =>
            tile.sprite == Resources.Load<Sprite>(region.SceneryFolder + tile.sprite.name)
            && tile.color == (tile.sprite.name == "Sky" ? region.Sky : tile.sprite.name == "Mountains" ? region.Mountains
                : tile.sprite.name == "Forest" ? region.Forest : region.Ground));
    }

    private static void RunProgression()
    {
        if (Time.time >= _nextPurchase)
        {
            _nextPurchase = Time.time + 5;
            _stats.PurchaseUpgrades(TrainingStat.Health, 1);
            _stats.PurchaseUpgrades(TrainingStat.Attack, 1);
            if (!_hero.IsDead && _hero.CurrentHp >= _hero.MaxHp * 0.65 && _stage.IsBossReady)
                _stage.SetAutoChallengeBoss(true);
            _highestStage = Math.Max(_highestStage, _stage.CurrentStage);
        }
        int maxEnemies = new SerializedObject(_enemies).FindProperty("_maxAliveEnemies").intValue;
        if (_enemies.AliveEnemyCount > maxEnemies) throw new Exception("Enemy population exceeded the configured cap.");
        if (_stage.KillsInCurrentWave > _stage.KillsRequiredForBoss) throw new Exception("Wave progress overflowed.");
        if (Mathf.Abs(_hero.transform.position.y - BattleLane.GroundY) > 0.001f)
            throw new Exception("The hero left the side-view ground during prolonged play.");
        foreach (var enemy in _enemies.ActiveEnemies)
            if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy
                && Mathf.Abs(enemy.Position.y - BattleLane.GroundY) > 0.001f)
                throw new Exception("A living enemy left the side-view ground during prolonged play.");
        if (Time.time - _runStarted < 600f) return;

        Check(_highestStage >= 3, "Ten-minute simulated play progresses beyond the initial stage");
        Check(_stats.Gold >= 0 && _stats.Diamonds >= 0, "Progression never produces negative currency");
        Check(_hero.CurrentHp >= 0 && _hero.CurrentHp <= _hero.MaxHp, "Hero health stays within bounds");
        var trail = _hero.GetComponent<GhostTrail>();
        Check(trail != null && trail.PooledGhostCount > 0 && trail.PooledGhostCount <= GhostTrail.Capacity,
            "Prolonged play reuses a bounded pool of dash afterimages");
        _ghostRoot = Get<GameObject>(trail, "_root");
        Time.timeScale = 0;
        _ui.SwitchTab(NavTab.Gacha);
        // Let newly activated graphics register before sending pointer input.
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.Collection;
    }

    private static void OpenFullInventory()
    {
        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        ClickUI(Get<Button>(gacha, "_claimCollectionBtn"));
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        Check(inventory != null && _ui.CurrentTab == NavTab.Inventory && _stats.OwnedItems.Count == _stats.Database.items.Count,
            "Claiming the complete collection opens every equipment item in the actual inventory");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.FullInventory;
    }

    private static void ValidateFullInventoryReuse()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var content = Get<Transform>(inventory, "_itemsContainer");
        var cards = content.GetComponentsInChildren<ItemCardUI>();
        _fullInventoryCardInstances = new HashSet<int>(cards.Select(card => card.GetInstanceID()));
        _fullInventoryCardCount = cards.Length;
        Check(cards.Length == _stats.Database.items.Count && cards.Length >= 300
            && cards.Select(card => Get<EquipmentDataSO>(card, "_data").itemId).Distinct().Count() == cards.Length,
            "The full catalogue has exactly one visible card per owned item");
        var filter = Get<Button>(inventory, "_filterButton");
        for (int slot = 0; slot < 5; slot++)
        {
            ClickUI(filter);
            var filtered = content.GetComponentsInChildren<ItemCardUI>();
            Check(filtered.Length == _stats.Database.items.Count(item => item.slot == (EquipmentSlot)slot)
                && filtered.All(card => Get<EquipmentDataSO>(card, "_data").slot == (EquipmentSlot)slot
                    && _fullInventoryCardInstances.Contains(card.GetInstanceID())),
                "Full-catalogue filtering keeps the correct items and reuses the card pool: " + slot);
        }
        ClickUI(filter);
        var qualityFilter = Get<Button>(inventory, "_qualityFilterButton");
        for (int quality = 0; quality < WeaponQuality.Count; quality++)
        {
            ClickUI(qualityFilter);
            var filtered = content.GetComponentsInChildren<ItemCardUI>();
            Check(filtered.Length == _stats.Database.items.Count(item => item.rarity == (Rarity)quality)
                && filtered.All(card => Get<EquipmentDataSO>(card, "_data").rarity == (Rarity)quality
                    && _fullInventoryCardInstances.Contains(card.GetInstanceID())),
                "Quality filtering shows the requested rarity and reuses inventory cards: " + (Rarity)quality);
        }
        ClickUI(qualityFilter);
        Check(content.GetComponentsInChildren<ItemCardUI>().Length == _fullInventoryCardCount,
            "Returning to all qualities restores the full expanded catalogue");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.EquipReusedItem;
    }

    private static void ValidateReusedEquipment()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var content = Get<Transform>(inventory, "_itemsContainer");
        var topCard = content.GetComponentsInChildren<ItemCardUI>().First();
        ClickUI(Get<Button>(topCard, "_equipBtn"));
        Check(content.GetComponentsInChildren<ItemCardUI>().Length == _fullInventoryCardCount
            && content.GetComponentsInChildren<ItemCardUI>(true).Length == _fullInventoryCardCount
            && content.GetComponentsInChildren<ItemCardUI>().All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID())),
            "Changing equipment with the complete catalogue reuses every card without leaving duplicates");
        _stats.AddGold(1000000, false);
        _enhancedItemId = Get<EquipmentDataSO>(topCard, "_data").itemId;
        ClickUI(Get<Button>(topCard, "_detailsBtn"));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.ItemDetails;
    }

    private static void ValidateItemDetails()
    {
        _itemDetails = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        Check(_itemDetails != null && _itemDetails.IsOpen && _itemDetails.SelectedItemId == _enhancedItemId,
            "An actual card Details button opens the selected equipment rather than a stale pooled card");
        foreach (var label in _itemDetails.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Item details label fits: " + label.name);
        }
        var navigation = Get<Button>(_ui, "_tabGoalsBtn");
        var hit = RaycastUI(navigation.transform as RectTransform, out var pointer);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != navigation.gameObject,
            "The equipment modal blocks clicks on underlying navigation");
        var panelHit = RaycastUI(_itemDetails.transform.Find("Card") as RectTransform, out var panelPointer);
        var panelReceiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(panelHit);
        if (panelReceiver != null) ExecuteEvents.Execute(panelReceiver, panelPointer, ExecuteEvents.pointerClickHandler);
        Check(_itemDetails.IsOpen, "Pressing the item information area does not dismiss the modal");
        var item = _stats.Database.GetItemById(_enhancedItemId);
        if (_stats.EquippedItems.TryGetValue(item.slot, out var equipped) && equipped == item)
            ClickUI(Get<Button>(_itemDetails, "_equipBtn"));
        var preview = _stats.PreviewEquipment(_enhancedItemId);
        ClickUI(Get<Button>(_itemDetails, "_equipBtn"));
        Check(Math.Abs((double)(_stats.TotalAtk - preview.Attack)) < Math.Max(0.00001, (double)_stats.TotalAtk * 0.000001)
            && Math.Abs((double)(_stats.TotalHp - preview.Health)) < Math.Max(0.00001, (double)_stats.TotalHp * 0.000001),
            "Equipping from Details applies the displayed build comparison");
        BigDouble gold = _stats.Gold;
        BigDouble cost = _stats.GetItemEnhancementCost(_enhancedItemId);
        int copies = _stats.OwnedItems[_enhancedItemId];
        int level = _stats.GetItemEnhancementLevel(_enhancedItemId);
        var enhancedPreview = _stats.PreviewEquipment(_enhancedItemId, level + 1);
        int saves = 0;
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(Get<Button>(_itemDetails, "_enhanceBtn"));
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(_stats.GetItemEnhancementLevel(_enhancedItemId) == level + 1 && _stats.Gold == gold - cost
            && _stats.OwnedItems[_enhancedItemId] == copies && saves == 1,
            "A real enhance click charges once, retains copies and saves the new level immediately");
        Check(Math.Abs((double)(_stats.TotalAtk - enhancedPreview.Attack)) < Math.Max(0.00001, (double)_stats.TotalAtk * 0.000001)
            && _hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk && _hero.MaxHp == _stats.TotalHp,
            "Enhanced stats match the preview and reach the living hero");
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var cards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        Check(cards.Length == _fullInventoryCardCount && cards.All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID()))
            && cards.First(card => Get<EquipmentDataSO>(card, "_data").itemId == _enhancedItemId)
                .GetComponentsInChildren<TextMeshProUGUI>().Any(label => label.text.Contains(" +1")),
            "Enhancing refreshes the level suffix while retaining the full inventory card pool");
        ClickUI(Get<Button>(_itemDetails, "_closeBtn"));
        Check(!_itemDetails.IsOpen, "Close dismisses the equipment modal");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.ItemDetailsClosed;
    }

    private static void FinishItemDetails()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        inventory.ShowItemDetails(_stats.Database.GetItemById(_enhancedItemId));
        Check(UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>() == _itemDetails,
            "Reopening Details reuses the same modal");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.ItemDetailsBackdrop;
    }

    private static void ValidateItemDetailsBackdrop()
    {
        var backdrop = _itemDetails.transform.Find("Backdrop").GetComponent<Button>();
        var events = EventSystem.current;
        Canvas.ForceUpdateCanvases();
        var canvas = backdrop.GetComponentInParent<Canvas>();
        var rect = backdrop.transform as RectTransform;
        // The normal button center is covered by the card; use a visible corner of the backdrop.
        var pointer = new PointerEventData(events)
        {
            position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                rect.TransformPoint(new Vector3(rect.rect.xMin + rect.rect.width * 0.025f,
                    rect.rect.yMin + rect.rect.height * 0.025f))),
            button = PointerEventData.InputButton.Left
        };
        var hits = new List<RaycastResult>();
        events.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == backdrop.gameObject,
            "The visible backdrop receives its own click instead of passing input to the inventory");
        ExecuteEvents.Execute(backdrop.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Check(!_itemDetails.IsOpen, "Pressing outside the card closes item details");
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        inventory.ShowItemDetails(_stats.Database.GetItemById(_enhancedItemId));
        _ui.SwitchTab(NavTab.Training);
        Check(!_itemDetails.IsOpen, "Leaving Equipment closes its modal");
        SaveSystem.Instance.SaveGame();
        Check(SaveSystem.Instance.LoadGame(), "Actual scene can save and reload after prolonged play");
        Check(_stats.GetItemEnhancementLevel(_enhancedItemId) == 1,
            "The actual scene reloads its enhanced item level");
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == 1 && _stats.IsCompanionDeployed(CompanionRole.Priest)
            && !_stats.IsCompanionDeployed(CompanionRole.Mage), "Prolonged play retains the chosen support formation");
        Check(_stats.GetClaimedGoalTiers(ExpeditionGoal.Training) == 1
            && _stats.GetGoalProgress(ExpeditionGoal.Enemies) >= 10,
            "Prolonged play and save reload retain claimed goals and continue combat progress");
        SaveSystem.Instance.DeleteSave();
        _combatScene = _hero.gameObject.scene;
        SceneManager.SetActiveScene(SceneManager.CreateScene("Validation Complete"));
        SceneManager.UnloadSceneAsync(_combatScene);
        _waitFrame = Time.frameCount + 5;
        _phase = Phase.Finish;
    }

    private static void Finish()
    {
        Check(_ghostRoot == null, "Unloading combat releases the dash afterimage pool");
        Check(UnityEngine.Object.FindObjectsOfType<EnemyManager>().Length == 0
            && UnityEngine.Object.FindObjectsOfType<StatManager>().Length == 0
            && UnityEngine.Object.FindObjectsOfType<CompanionController>().Length == 0,
            "Unloading combat releases companions without recreating singleton objects");
        SessionState.SetBool(RunningKey, false);
        Debug.Log($"PLAY VALIDATION PASSED: {_assertions} assertions; 600 simulated seconds; highest stage {_highestStage}; deaths {ProgressionMetrics.DeathsThisRun}; boss failures {ProgressionMetrics.BossFailures}.");
        EditorApplication.Exit(0);
    }

    private static T Get<T>(UnityEngine.Object target, string field) where T : UnityEngine.Object
    {
        if (target == null) throw new Exception($"Cannot read {field} from a missing object.");
        var info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
        if (info == null) throw new Exception($"Missing field {target.GetType().Name}.{field}.");
        return (T)info.GetValue(target);
    }

    private static Rect CardRect(RectTransform rect, Transform card)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector3 min = card.InverseTransformPoint(corners[0]);
        Vector3 max = card.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Rect GetWorldRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    private static GameObject RaycastUI(RectTransform target, out PointerEventData pointer)
    {
        Canvas.ForceUpdateCanvases();
        var events = EventSystem.current;
        if (events == null) throw new Exception("The scene has no UI event system.");
        var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        pointer = new PointerEventData(events)
        {
            position = RectTransformUtility.WorldToScreenPoint(camera, target.TransformPoint(target.rect.center)),
            button = PointerEventData.InputButton.Left
        };
        var hits = new List<RaycastResult>();
        events.RaycastAll(pointer, hits);
        if (hits.Count == 0) throw new Exception("No UI receives input at " + target.name);
        return hits[0].gameObject;
    }

    private static void ClickUI(Button button)
    {
        var hit = RaycastUI(button.transform as RectTransform, out var pointer);
        var receiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        Check(receiver == button.gameObject, "The visible " + button.name + " button is blocked by "
            + hit.name + " (click handler: " + (receiver != null ? receiver.name : "none") + ")");
        ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _assertions++;
    }

    private static void Fail(Exception ex)
    {
        SessionState.SetBool(RunningKey, false);
        Debug.LogException(ex);
        EditorApplication.Exit(1);
    }
}
