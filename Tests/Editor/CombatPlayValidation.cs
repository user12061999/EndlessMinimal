using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BerserkIdle.Combat;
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
    private enum Phase { Start, GachaPull, GachaResults, InventoryAndBoss, RespawnAndTimeout, Progression, Finish }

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
            else if (_phase == Phase.Progression) RunProgression();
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
            && collectionButton.GetComponentInChildren<TextMeshProUGUI>().text == "NHẬN TẤT CẢ TRANG BỊ",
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

    private static void ValidateGachaResults()
    {
        var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
        Check(Get<GameObject>(gacha, "_resultPanel").activeSelf, "Gacha results open");
        var resultCard = Get<Transform>(gacha, "_resultContainer").GetComponentInChildren<ItemCardUI>();
        var resultItem = Get<EquipmentDataSO>(resultCard, "_data");
        Check(resultCard != null
            && Get<Button>(resultCard, "_equipBtn").interactable
            && Get<TextMeshProUGUI>(resultCard, "_btnText").text == "DÙNG MÓN",
            "Gacha reward cards let the player equip an item directly from the result preview");
        Get<Button>(resultCard, "_equipBtn").onClick.Invoke();
        Check(_stats.EquippedItems.TryGetValue(resultItem.slot, out var directlyEquipped)
            && directlyEquipped != null && directlyEquipped.itemId == resultItem.itemId,
            "Using a summoned reward equips its visible character sprite immediately");
        Check(_hero.GetComponentsInChildren<SpriteRenderer>(true).Any(renderer => renderer.gameObject.activeInHierarchy
            && renderer.enabled && renderer.sprite == resultItem.itemSprite),
            "The summoned item's sprite appears on an active character equipment part");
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
                Match received = Regex.Match(rewardText, @"(?:^|\n)NHẬN x(\d+)(?:\s|$)");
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
        Check(cards.Length == _stats.OwnedItems.Count, "Inventory shows exactly one card for each owned item");
        Check(cards.All(card =>
        {
            var title = Get<TextMeshProUGUI>(card, "_nameText");
            var stats = Get<TextMeshProUGUI>(card, "_statText");
            var action = Get<Button>(card, "_equipBtn").GetComponent<RectTransform>();
            return !CardRect(title.rectTransform, card.transform).Overlaps(CardRect(stats.rectTransform, card.transform))
                && !CardRect(stats.rectTransform, card.transform).Overlaps(CardRect(action, card.transform));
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
        Check(Get<TextMeshProUGUI>(equippedCard, "_btnText").text == "Gỡ"
            && Get<Button>(equippedCard, "_equipBtn").interactable,
            "An equipped item has a working unequip action");
        Get<Button>(equippedCard, "_equipBtn").onClick.Invoke();
        Check(!_stats.EquippedItems.ContainsKey(equippedData.slot), "Unequipping a card removes its equipped bonuses");
        var unequippedCard = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>()
            .FirstOrDefault(card => Get<EquipmentDataSO>(card, "_data")?.itemId == equippedData.itemId
                && Get<TextMeshProUGUI>(card, "_btnText").text == "Trang bị");
        Check(unequippedCard != null && Get<TextMeshProUGUI>(unequippedCard, "_btnText").text == "Trang bị",
            "The unequipped item remains in inventory and can be re-equipped");
        Get<Button>(unequippedCard, "_equipBtn").onClick.Invoke();
        Check(_stats.EquippedItems.TryGetValue(equippedData.slot, out var reequipped)
            && reequipped != null && reequipped.itemId == equippedData.itemId,
            "Equipping a card restores the selected equipment to its original slot");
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
        Check(Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("THẮNG"), "Victory feedback is visible");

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
        Set(_stage, "_bossTimer", 0.01f);
        _stage.Tick(0.1f);
        Check(_stage.State == StageState.FarmingMobs && _stage.LastDefeatReason == "timeout" && !_stage.AutoChallengeBoss, "Timeout switches safely to farming");
        Check(Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("HẾT GIỜ"), "Timeout gives actionable feedback");
        _stage.LoadProgress(3, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(4) && !SkillManager.Instance.IsSkillUnlocked(5), "Stage three unlocks Blade Storm only");
        var slots = UnityEngine.Object.FindObjectOfType<SkillBarUI>().GetComponentsInChildren<SkillSlotUI>();
        Check(Get<Button>(slots.First(slot => slot.name == "Slot_4"), "_button").interactable
            && !Get<Button>(slots.First(slot => slot.name == "Slot_5"), "_button").interactable, "Skill buttons follow stage unlocks");
        _stage.LoadProgress(5, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(5), "Stage five unlocks Berserk Roar");
        _stage.LoadProgress(2, 0, false);
        _runStarted = Time.time;
        _nextPurchase = Time.time;
        _highestStage = _stage.CurrentStage;
        _phase = Phase.Progression;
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
        SaveSystem.Instance.SaveGame();
        Check(SaveSystem.Instance.LoadGame(), "Actual scene can save and reload after prolonged play");
        SaveSystem.Instance.DeleteSave();
        _combatScene = _hero.gameObject.scene;
        SceneManager.SetActiveScene(SceneManager.CreateScene("Validation Complete"));
        SceneManager.UnloadSceneAsync(_combatScene);
        _waitFrame = Time.frameCount + 5;
        _phase = Phase.Finish;
    }

    private static void Finish()
    {
        Check(UnityEngine.Object.FindObjectsOfType<EnemyManager>().Length == 0
            && UnityEngine.Object.FindObjectsOfType<StatManager>().Length == 0, "Unloading combat does not recreate singleton objects");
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
