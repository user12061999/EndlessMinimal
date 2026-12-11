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
    private enum Phase { Start, AudioControls, AudioReopened, GachaPull, GachaResults, InventoryAndBoss, RespawnAndTimeout, MilestoneLoot, MilestoneDetails, Party, Goals, QualityPreviewOpen, QualityPreview, Progression, Collection, FullInventory, InventorySearch, SearchRestored, SearchDetails, SearchReset, EquipReusedItem, ItemDetails, ItemDetailsClosed, ItemDetailsBackdrop, LoadoutsOpen, LoadoutsActions, LoadoutsClose, SkillTrainingOpen, SkillTrainingActions, SkillTrainingClose, JournalOpen, JournalActions, JournalClose, JournalReopened, Finish }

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
    private static bool _automationExercised;
    private static int _automationStartingLevels;
    private static string _milestoneLootId;
    private static int _milestoneLootCopies;
    private static string _searchedItemId;
    private static int _trainedMageLevel = 1;
    private static bool _originalMusicEnabled, _originalSfxEnabled;
    private static float _originalMusicVolume, _originalSfxVolume;
    private static NavTab _audioOpeningTab;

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
            else if (_phase == Phase.AudioControls && Time.frameCount >= _waitFrame) ValidateAudioControls();
            else if (_phase == Phase.AudioReopened && Time.frameCount >= _waitFrame) FinishAudioControls();
            else if (_phase == Phase.GachaPull && Time.frameCount >= _waitFrame) ValidateGachaPull();
            else if (_phase == Phase.GachaResults && Time.frameCount >= _waitFrame) ValidateGachaResults();
            else if (_phase == Phase.InventoryAndBoss && Time.frameCount >= _waitFrame) ValidateInventoryAndBoss();
            else if (_phase == Phase.RespawnAndTimeout && !_hero.IsDead) ValidateRespawnAndTimeout();
            else if (_phase == Phase.MilestoneLoot && Time.frameCount >= _waitFrame) ValidateMilestoneLoot();
            else if (_phase == Phase.MilestoneDetails && Time.frameCount >= _waitFrame) ValidateMilestoneDetails();
            else if (_phase == Phase.Party && Time.frameCount >= _waitFrame) ValidatePartyControls();
            else if (_phase == Phase.Goals && Time.frameCount >= _waitFrame) ValidateGoalsControls();
            else if (_phase == Phase.QualityPreviewOpen && Time.frameCount >= _waitFrame) OpenQualityPreview();
            else if (_phase == Phase.QualityPreview && Time.frameCount >= _waitFrame) ValidateQualityPreview();
            else if (_phase == Phase.Progression) RunProgression();
            else if (_phase == Phase.Collection && Time.frameCount >= _waitFrame) OpenFullInventory();
            else if (_phase == Phase.FullInventory && Time.frameCount >= _waitFrame) ValidateFullInventoryReuse();
            else if (_phase == Phase.InventorySearch && Time.frameCount >= _waitFrame) ValidateInventorySearch();
            else if (_phase == Phase.SearchRestored && Time.frameCount >= _waitFrame) ValidateSearchRestored();
            else if (_phase == Phase.SearchDetails && Time.frameCount >= _waitFrame) ValidateSearchDetails();
            else if (_phase == Phase.SearchReset && Time.frameCount >= _waitFrame) ValidateSearchReset();
            else if (_phase == Phase.EquipReusedItem && Time.frameCount >= _waitFrame) ValidateReusedEquipment();
            else if (_phase == Phase.ItemDetails && Time.frameCount >= _waitFrame) ValidateItemDetails();
            else if (_phase == Phase.ItemDetailsClosed && Time.frameCount >= _waitFrame) FinishItemDetails();
            else if (_phase == Phase.ItemDetailsBackdrop && Time.frameCount >= _waitFrame) ValidateItemDetailsBackdrop();
            else if (_phase == Phase.LoadoutsOpen && Time.frameCount >= _waitFrame) OpenLoadouts();
            else if (_phase == Phase.LoadoutsActions && Time.frameCount >= _waitFrame) ValidateLoadoutActions();
            else if (_phase == Phase.LoadoutsClose && Time.frameCount >= _waitFrame) FinishLoadouts();
            else if (_phase == Phase.SkillTrainingOpen && Time.frameCount >= _waitFrame) OpenSkillTraining();
            else if (_phase == Phase.SkillTrainingActions && Time.frameCount >= _waitFrame) ValidateSkillTrainingActions();
            else if (_phase == Phase.SkillTrainingClose && Time.frameCount >= _waitFrame) FinishSkillTraining();
            else if (_phase == Phase.JournalOpen && Time.frameCount >= _waitFrame) OpenJournal();
            else if (_phase == Phase.JournalActions && Time.frameCount >= _waitFrame) ValidateJournalActions();
            else if (_phase == Phase.JournalClose && Time.frameCount >= _waitFrame) ReopenJournal();
            else if (_phase == Phase.JournalReopened && Time.frameCount >= _waitFrame) FinishJournal();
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
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        Check(guide != null && UnityEngine.Object.FindObjectsOfType<AdventureGuideUI>().Length == 1,
            "The real scene creates exactly one journey guide");
        Canvas.ForceUpdateCanvases();
        var scaler = _ui.GetComponent<CanvasScaler>();
        var hud = (RectTransform)_ui.transform;
        Check(scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand
            && hud.rect.width + 0.1f >= scaler.referenceResolution.x && hud.rect.height + 0.1f >= scaler.referenceResolution.y,
            "The actual Game view keeps at least the portrait HUD's reference width and height");
        foreach (var control in new[] { Get<Button>(_bossUI, "_autoBossBtn"), Get<Button>(_bossUI, "_challengeBossBtn") })
            Check(!GetWorldRect((RectTransform)control.transform).Overlaps(GetWorldRect((RectTransform)guide.transform)),
                "The Journey strip stays clear of the actual boss control: " + control.name);
        guide.Refresh();
        Check(guide.Title.Contains("TRAIN YOUR ATTACK") && _stats.AdventureClaims == 0,
            "A fresh journey explains its first actionable objective");
        _ui.SwitchTab(NavTab.Gacha);
        ClickUI(guide.ActionButton);
        Check(_ui.CurrentTab == NavTab.Training, "Journey action opens the real Training screen through pointer input");
        Check(_hero != null && _stats != null && _stage != null && _enemies != null && _ui != null, "Scene systems start");
        Check(UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>() != null
            && Mathf.Abs(_hero.transform.position.y - BattleLane.GroundY) < 0.001f,
            "The playable scene starts on the side-view battlefield");
        Check(_hero.MaxHp == _stats.TotalHp && _hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk, "Scene startup applies equipped stats");
        ValidateEquipmentCatalogue();
        ValidatePresentation();
        Time.timeScale = 20;
        Time.maximumDeltaTime = 0.1f;
        Application.targetFrameRate = 300;
        SkillManager.Instance.SetAutoCast(false);
        var skillBar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var skillAutoButton = Get<Button>(skillBar, "_autoToggleBtn");
        ClickUI(skillAutoButton);
        Check(SkillManager.Instance.AutoCast && ReadSceneSave().skillAutoCastMode == 2,
            "The actual Auto Skills toggle saves the automatic preference immediately");
        ClickUI(skillAutoButton);
        Check(!SkillManager.Instance.AutoCast && ReadSceneSave().skillAutoCastMode == 1,
            "The actual Auto Skills toggle saves the manual preference immediately");
        SkillSlotUI[] slots = skillBar.GetComponentsInChildren<SkillSlotUI>();
        Check(slots.Length == 6 && slots.All(slot => !string.IsNullOrEmpty(Get<TextMeshProUGUI>(slot, "_skillLabel").text)), "All skill slots have readable names or an empty label");
        Check(slots.All(slot => Get<Image>(slot, "_cooldownOverlay").type == Image.Type.Filled && Get<Image>(slot, "_cooldownOverlay").sprite != null), "Skill cooldown overlays have a sprite and use radial fill");
        foreach (var slot in slots)
        {
            var name = Get<TextMeshProUGUI>(slot, "_skillLabel");
            var cooldown = Get<TextMeshProUGUI>(slot, "_cooldownText");
            Check(!GetWorldRect(name.rectTransform).Overlaps(GetWorldRect(cooldown.rectTransform)),
                "Skill names remain clear of cooldown numbers: " + name.text);
        }
        Check(!SkillManager.Instance.IsSkillUnlocked(4) && !SkillManager.Instance.IsSkillUnlocked(5), "Advanced skills start locked in stage one");

        _ui.SwitchTab(NavTab.Training);
        _training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        var automaticTraining = _training.transform.Find("AutoTraining").GetComponent<Button>();
        Check(automaticTraining != null && !automaticTraining.interactable && _stats.AutomationMode == TrainingAutomationMode.Off,
            "Automatic training starts visibly locked and cannot spend during the early journey");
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
        Check(ReadSceneSave().atkLevel == _stats.AtkLevel, "A training purchase is saved immediately with its purchased level");
        Get<Button>(_training, "_purchaseModeBtn").onClick.Invoke();
        Check(_training.RequestedCount == int.MaxValue && Get<TextMeshProUGUI>(_training, "_purchaseModeText").text.Contains("MAX"), "Purchase control selects Max");
        Get<Button>(_training, "_purchaseModeBtn").onClick.Invoke();
        Check(_training.RequestedCount == 1, "Purchase control cycles back to x1");

        guide.Refresh();
        Check(_stats.CanClaimAdventure && guide.Title.Contains("COMPLETE"), "Real training turns the journey action into a reward claim");
        var journeyReward = AdventurePath.Reward(0);
        var journeyGold = _stats.Gold;
        int journeyDiamonds = _stats.Diamonds;
        int journeySaves = 0;
        Action onJourneySave = () => journeySaves++;
        SaveSystem.Instance.OnSaveCompleted += onJourneySave;
        ClickUI(guide.ActionButton);
        SaveSystem.Instance.OnSaveCompleted -= onJourneySave;
        Check(_stats.AdventureClaims == 1 && _stats.Gold == journeyGold + journeyReward.Gold
            && _stats.Diamonds == journeyDiamonds + journeyReward.Diamonds && journeySaves == 1,
            "A journey pointer click pays its preview once and saves immediately");
        journeyGold = _stats.Gold;
        ClickUI(guide.ActionButton);
        Check(_stats.AdventureClaims == 1 && _stats.Gold == journeyGold,
            "Repeated journey input advances guidance without replaying the prior reward");
        foreach (var label in guide.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Journey text fits its strip: " + label.name);
        }
        Check(!GetWorldRect(guide.transform as RectTransform).Overlaps(GetWorldRect(skillBar.transform as RectTransform)),
            "The journey strip stays above the existing skill controls");

        _audioOpeningTab = _ui.CurrentTab;
        ClickUI(_ui.SettingsButton);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.AudioControls;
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
        var storedPull = ReadSceneSave();
        Check(storedPull.diamonds == _stats.Diamonds && storedPull.ownedItems.Sum(entry => entry.count) == _stats.OwnedItems.Values.Sum(),
            "A completed summon saves its spent currency and all rewards before presenting results");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.GachaResults;
    }

    private static void ValidateAudioControls()
    {
        var audio = AudioManager.Instance;
        var popup = _ui.AudioSettingsPanel;
        Check(audio != null && audio.HasMusic && audio.VoiceCountCreated == 8
            && UnityEngine.Object.FindObjectsOfType<AudioListener>().Length == 1,
            "The actual scene creates one ambient player, eight reusable effect voices and one listener");
        _originalMusicEnabled = audio.MusicEnabled;
        _originalSfxEnabled = audio.SfxEnabled;
        _originalMusicVolume = audio.MusicVolume;
        _originalSfxVolume = audio.SfxVolume;
        var stageText = Get<TextMeshProUGUI>(UnityEngine.Object.FindObjectOfType<TopHeaderUI>(), "_stageText");
        Canvas.ForceUpdateCanvases();
        Check(_ui.SettingsButton != null && !GetWorldRect(stageText.rectTransform).Overlaps(GetWorldRect((RectTransform)_ui.SettingsButton.transform)),
            "The AUDIO button has its own touch target clear of the stage title");
        Check(popup != null && popup.IsOpen && _ui.CurrentTab == _audioOpeningTab,
            "A real pointer click opens audio settings while retaining the current gameplay tab");
        Canvas.ForceUpdateCanvases();
        foreach (var label in popup.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Audio settings labels fit the dialog: " + label.name);
        }
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        Check(((RectTransform)popup.MusicSlider.transform).rect.height >= 48f
            && ((RectTransform)popup.SfxSlider.transform).rect.height >= 48f,
            "Volume sliders have usable touch targets");
        foreach (var slider in new[] { popup.MusicSlider, popup.SfxSlider })
        {
            var hit = RaycastUI((RectTransform)slider.transform, out var pointer);
            var receiver = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            Check(receiver == slider.gameObject, "A real pointer can reach the volume slider: " + slider.name);
            ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerUpHandler);
        }
        popup.MusicSlider.value = 0.31f;
        popup.SfxSlider.value = 0.57f;
        ClickUI(popup.MusicToggleButton);
        ClickUI(popup.SfxToggleButton);
        Check(audio.MusicEnabled != _originalMusicEnabled && audio.SfxEnabled != _originalSfxEnabled
            && Mathf.Abs(audio.MusicVolume - 0.31f) < 0.0001f && Mathf.Abs(audio.SfxVolume - 0.57f) < 0.0001f,
            "Independent audio toggles and volume controls affect the real audio system");
        Check(_stats.Gold == gold && _stats.Diamonds == diamonds && _ui.CurrentTab == _audioOpeningTab,
            $"Audio settings cannot spend currency or navigate away from the current gameplay tab (gold {_stats.Gold}/{gold}, diamonds {_stats.Diamonds}/{diamonds}, tab {_ui.CurrentTab}/{_audioOpeningTab})");
        ClickUI(popup.CloseButton);
        Check(!popup.IsOpen && Mathf.Abs(PlayerPrefs.GetFloat("BerserkIdle.Audio.MusicVolume") - 0.31f) < 0.0001f
            && Mathf.Abs(PlayerPrefs.GetFloat("BerserkIdle.Audio.SfxVolume") - 0.57f) < 0.0001f,
            "Closing settings stores the chosen volumes separately from gameplay saves");
        ClickUI(_ui.SettingsButton);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.AudioReopened;
    }

    private static void FinishAudioControls()
    {
        var audio = AudioManager.Instance;
        var popup = _ui.AudioSettingsPanel;
        Check(popup.IsOpen && Mathf.Abs(popup.MusicSlider.value - 0.31f) < 0.0001f,
            "Reopening settings retains the selected levels");
        var underlay = Get<Button>(_ui, "_tabTrainingBtn");
        var blocked = RaycastUI((RectTransform)underlay.transform, out _);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(blocked) != underlay.gameObject,
            "The full settings backdrop blocks gameplay controls behind it");
        audio.SetMusicVolume(_originalMusicVolume);
        audio.SetSfxVolume(_originalSfxVolume);
        audio.SetMusicEnabled(_originalMusicEnabled);
        audio.SetSfxEnabled(_originalSfxEnabled);
        audio.SavePreferences();
        ClickUI(popup.CloseButton);
        int sourceCount = audio.GetComponents<AudioSource>().Length;
        for (int i = 0; i < 200; i++) audio.PlayCue((AudioCue)(i % 9));
        Check(sourceCount == 9 && audio.GetComponents<AudioSource>().Length == sourceCount,
            "Repeated combat sounds reuse the same bounded source pool");
        _ui.SwitchTab(NavTab.Gacha);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.GachaPull;
    }

    private static void ValidatePresentation()
    {
        var theme = CombatPresentation.Current;
        Check(theme != null && theme.panel != null && theme.card != null && theme.button != null && theme.goldButton != null,
            "The actual scene loads the configured GUI Pro presentation assets");
        Check(theme.navigationIcons.Length == 5 && theme.navigationIcons.All(icon => icon != null)
            && theme.skillIcons.Length == 6 && theme.skillIcons.All(icon => icon != null)
            && theme.goldIcon != null && theme.diamondIcon != null,
            "Navigation, all six skills and currencies have real GUI pack icons");
        Check(theme.effects.Length == 12 && theme.effects.All(prefab => prefab != null),
            "Every combat action has a referenced Epic Toon prefab");
        var effects = SkillManager.Instance.GetComponent<CombatEffects>();
        Check(effects != null, "The combat scene owns one bounded Epic Toon effect pool");
        for (int i = 0; i < 12; i++)
        {
            effects.Play((CombatEffect)i, (Vector2)_hero.transform.position + Vector2.up);
            effects.Tick(0.08f);
        }
        Check(effects.PooledCount == 12, "The first full effect cycle creates exactly one instance per effect kind");
        for (int pass = 0; pass < 10; pass++)
            for (int i = 0; i < 12; i++) { effects.Play((CombatEffect)i, _hero.transform.position); effects.Tick(0.07f); }
        int count = effects.PooledCount;
        Check(count <= CombatEffects.Capacity && effects.ActiveCount <= CombatEffects.Capacity,
            "Repeated combat bursts remain within the shared twenty-four-effect limit");
        foreach (var particle in effects.GetComponentsInChildren<ParticleSystem>(true))
        {
            Check(!particle.main.loop && particle.main.stopAction == ParticleSystemStopAction.None && particle.main.maxParticles <= 64,
                "Pooled Epic Toon systems cannot loop, destroy themselves or exceed the particle budget");
            Check(particle.GetComponent<ParticleSystemRenderer>().sortingOrder < 490,
                "Particles render behind the Ground Slam warning and combat HUD");
        }
        effects.Tick(3f);
        Check(effects.ActiveCount == 0, "Particle effects retire after a bounded visual lifetime");
        for (int i = 0; i < 12; i++) effects.Play((CombatEffect)i, _hero.transform.position);
        Check(effects.PooledCount == count, "A warmed effect pool reuses its objects across later casts");
        effects.enabled = false;
        Check(effects.ActiveCount == 0, "Disabling combat effects immediately hides pooled particles");
        CombatEffects.Emit(CombatEffect.Victory, _hero.transform.position);
        Check(effects.ActiveCount == 0 && effects.PooledCount == count,
            "Combat events cannot reactivate or grow a disabled particle pool");
        effects.enabled = true;
        var trainingTab = Get<Button>(_ui, "_tabTrainingBtn");
        Check(trainingTab.GetComponent<UIPressFeedback>() != null && trainingTab.transform.Find("ThemeIcon") != null,
            "The real navigation retains pointer feedback and a meaningful tab icon");
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (var tab in new[] { NavTab.Inventory, NavTab.Party, NavTab.Goals, NavTab.Gacha, NavTab.Training })
            {
                _ui.SwitchTab(tab);
                var panel = tab == NavTab.Inventory ? Get<GameObject>(_ui, "_inventoryPanel")
                    : tab == NavTab.Party ? Get<GameObject>(_ui, "_partyPanel")
                    : tab == NavTab.Goals ? Get<GameObject>(_ui, "_goalsPanel")
                    : tab == NavTab.Gacha ? Get<GameObject>(_ui, "_gachaPanel") : Get<GameObject>(_ui, "_trainingPanel");
                var group = panel.GetComponent<CanvasGroup>();
                Check(group != null && panel.GetComponents<UIPanelMotion>().Length == 1 && panel.GetComponents<CanvasGroup>().Length == 1,
                    "Rapid tab changes retain one valid animation and CanvasGroup on " + tab);
                DG.Tweening.DOTween.Complete(group);
                Check(Mathf.Approximately(group.alpha, 1f) && panel.transform.localScale == Vector3.one,
                    "Reopened panels finish fully visible at their normal size: " + tab);
            }
        }
        ValidateModalSurfaces();
    }

    private static void ValidateModalSurfaces()
    {
        var theme = CombatPresentation.Current;
        _ui.SwitchTab(NavTab.Training);
        var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        training.ShowSkillTraining();
        var skills = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
        CheckModalSurface(skills, theme, "Skill Training");
        skills.Close();

        _ui.SwitchTab(NavTab.Goals);
        var goals = UnityEngine.Object.FindObjectOfType<GoalsTabUI>();
        goals.ShowJournal();
        var journal = UnityEngine.Object.FindObjectOfType<AdventureJournalUI>();
        CheckModalSurface(journal, theme, "Adventure Journal");
        journal.Close();

        _ui.SwitchTab(NavTab.Inventory);
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var owned = _stats.OwnedItems.Keys.Select(id => _stats.Database.GetItemById(id)).FirstOrDefault(item => item != null);
        Check(owned != null, "A modal equipment preview is available from the starter inventory");
        inventory.ShowItemDetails(owned);
        var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        CheckModalSurface(details, theme, "Equipment Details");
        details.Close();

        inventory.ShowLoadouts();
        var loadouts = UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>();
        CheckModalSurface(loadouts, theme, "Equipment Sets");
        loadouts.Close();
        _ui.SwitchTab(NavTab.Training);
    }

    private static void CheckModalSurface(MonoBehaviour popup, CombatPresentation theme, string label)
    {
        var card = popup != null ? popup.transform.Find("Card") : null;
        var surface = card != null ? card.GetComponent<Image>() : null;
        Check(popup != null && popup.gameObject.activeSelf && surface != null
            && theme != null && surface.sprite == theme.barBackground && surface.raycastTarget && surface.color.a >= 0.99f,
            label + " has an opaque, themed dialog card that blocks pointer input behind the modal");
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
        var panel = Get<GameObject>(gacha, "_resultPanel");
        Check(panel.activeSelf, "Gacha results open");
        var theme = CombatPresentation.Current;
        var backdrop = panel.GetComponent<Image>();
        var card = panel.transform.Find("Card");
        var cardImage = card != null ? card.GetComponent<Image>() : null;
        Check(panel.GetComponent<UIPanelMotion>() != null && backdrop != null && backdrop.sprite == null
            && backdrop.color.a >= 0.7f && cardImage != null && cardImage.sprite == theme.barBackground && cardImage.color.a >= 0.99f,
            "Summon results use a dim full-screen backdrop and an opaque GUI Pro dialog instead of a tinted backdrop card");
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
        int failuresBeforeRetreat = ProgressionMetrics.BossFailures;
        int retreatsBefore = ProgressionMetrics.BossRetreats;
        var goldBeforeRetreat = _stats.Gold;
        int diamondsBeforeRetreat = _stats.Diamonds;
        ClickUI(Get<Button>(_bossUI, "_challengeBossBtn"));
        Check(_stage.State == StageState.FarmingMobs && !_stage.AutoChallengeBoss && _stage.KillsInCurrentWave == 0
            && _stats.Gold == goldBeforeRetreat && _stats.Diamonds == diamondsBeforeRetreat
            && ProgressionMetrics.BossFailures == failuresBeforeRetreat && ProgressionMetrics.BossRetreats == retreatsBefore + 1,
            "The real Retreat button abandons a boss safely without rewards or a recorded defeat");
        Check(ReadSceneSave().farmMode && Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("RETREATED"),
            "Retreat immediately saves farm mode and gives visible feedback");
        _stage.LoadProgress(2, 15, true);
        _stage.Tick(0.01f);
        var dodgeBoss = _stage.CurrentBoss;
        dodgeBoss.transform.position = _hero.transform.position + Vector3.right;
        Set(dodgeBoss, "_heavyAttackCooldown", 0f);
        Set(dodgeBoss, "_attackCooldown", 100f);
        Set(_hero, "_protectionTimer", 0f);
        dodgeBoss.CentralizedUpdate(0.01f, _hero.transform.position);
        var dodgeGuide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        dodgeGuide.Refresh();
        Check(dodgeGuide.Title.Contains("DODGE NOW"), "The actual Ground Slam warning offers a manual dodge action");
        ClickUI(dodgeGuide.ActionButton);
        _hero.Tick(HeroController.DodgeDuration);
        Check(_hero.IsDodging && _hero.transform.position.x < dodgeBoss.HeavyAttackCenter.x - EnemyController.HeavyAttackRadius,
            "A real Dodge pointer click moves the hero outside the boss danger area");
        var dodgedHealth = _hero.CurrentHp;
        dodgeBoss.CentralizedUpdate(2, _hero.transform.position);
        Check(_hero.CurrentHp == dodgedHealth && dodgeBoss.HeavyAttacksExecuted == 1 && dodgeBoss.InterruptCount == 0,
            "The real scene Ground Slam misses a backstepping hero without being interrupted");
        _hero.Tick(0.01f);
        Check(!_hero.IsDodging, "After impact, the real hero releases the dodge hold and resumes combat");
        _stage.LoadProgress(2, 15, false);
        _stage.TryChallengeBoss();
        dodgeBoss = _stage.CurrentBoss;
        dodgeBoss.InitializeStats(100000, 10, 0);
        dodgeBoss.transform.position = _hero.transform.position + Vector3.right;
        Set(dodgeBoss, "_heavyAttackCooldown", 0f);
        Set(_hero, "_dodgeCooldown", 0f);
        dodgeBoss.CentralizedUpdate(0.01f, _hero.transform.position);
        dodgeBoss.CentralizedUpdate(dodgeBoss.WindupRemaining - 0.4f, _hero.transform.position);
        dodgeGuide.Refresh();
        Check(dodgeGuide.Title.Contains("PERFECT DODGE NOW") && dodgeGuide.ActionButton.interactable
            && dodgeGuide.transform.Find("SlamTiming").gameObject.activeInHierarchy,
            "The gold timing window displays a live meter and an actionable Perfect Dodge button");
        ClickUI(dodgeGuide.ActionButton);
        _hero.Tick(HeroController.DodgeDuration);
        dodgeBoss.CentralizedUpdate(0.5f, _hero.transform.position);
        _hero.Tick(0.01f);
        dodgeGuide.Refresh();
        Check(_hero.GetComponent<HeroCombat>().IsPerfectCounterattack && dodgeGuide.Title.Contains("COUNTER +100%")
            && !dodgeGuide.transform.Find("SlamTiming").gameObject.activeInHierarchy,
            "A real Perfect Dodge pointer click earns the stronger counterattack and hides the resolved cast meter");
        Canvas.ForceUpdateCanvases();
        foreach (var text in dodgeGuide.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Perfect counterattack guidance fits its portrait strip: " + text.name);
        }
        _stage.LoadProgress(2, 15, true);
        _stage.Tick(0.01f);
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
        ValidateQuickInterruptControls();
        ValidateDodgeActionContext();
        // Gacha upgrades can make the interrupt lethal; exercise timeout in a fresh encounter.
        _stage.LoadProgress(2, 15, true);
        _stage.Tick(0.01f);
        Check(_stage.State == StageState.BossFight, "A fresh boss encounter starts for timeout validation");
        Set(_stage, "_bossTimer", 0.01f);
        _stage.Tick(0.1f);
        Check(_stage.State == StageState.FarmingMobs && _stage.LastDefeatReason == "timeout" && !_stage.AutoChallengeBoss, "Timeout switches safely to farming");
        Check(Get<TextMeshProUGUI>(_bossUI, "_encounterText").text.Contains("TIME UP"), "Timeout gives actionable feedback");
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        guide.Refresh();
        Check(guide.Title.Contains("PREPARE YOUR ATTACK") && _stage.Recovery.IsActive,
            "The journey strip retains actionable timeout recovery advice");
        _ui.SwitchTab(NavTab.Gacha);
        ClickUI(guide.ActionButton);
        Check(_ui.CurrentTab == NavTab.Training && !_stage.AutoChallengeBoss,
            "Recovery input opens Training without automatically retrying the failed boss");
        _stats.AddGold(10000, false);
        _stats.PurchaseUpgrades(TrainingStat.Attack, 5);
        guide.Refresh();
        Check(guide.Title.Contains("READY TO TRY AGAIN"), "Improving actual attack changes recovery guidance to Resume");
        ClickUI(guide.ActionButton);
        Check(_stage.AutoChallengeBoss && !_stage.Recovery.IsActive && _stage.State == StageState.FarmingMobs,
            "Resume explicitly re-enables Auto Boss while respecting the new farm wave");
        _stage.LoadProgress(3, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(4) && !SkillManager.Instance.IsSkillUnlocked(5), "Stage three unlocks Blade Storm only");
        var slots = UnityEngine.Object.FindObjectOfType<SkillBarUI>().GetComponentsInChildren<SkillSlotUI>();
        Check(Get<Button>(slots.First(slot => slot.name == "Slot_4"), "_button").interactable
            && !Get<Button>(slots.First(slot => slot.name == "Slot_5"), "_button").interactable, "Skill buttons follow stage unlocks");
        _stage.LoadProgress(5, 0, false);
        Check(SkillManager.Instance.IsSkillUnlocked(5), "Stage five unlocks Berserk Roar");
        ValidateAutomaticTrainingControls();
        int beforeLoot = _stats.OwnedItems.Values.Sum();
        _stage.LoadProgress(5, 15, false);
        Check(_stage.TryChallengeBoss(), "The first equipment milestone boss can be challenged");
        _stage.CurrentBoss.TakeDamage(_stage.CurrentBoss.MaxHp * 2, false, Vector2.right);
        Check(_stats.PendingBossLoot != null && _stage.LastVictoryLoot == _stats.PendingBossLoot
            && _stats.PendingBossLoot.rarity == Rarity.Rare && _stats.OwnedItems.Values.Sum() == beforeLoot + 1,
            "The actual stage-five boss grants one Rare equipment bonus");
        _milestoneLootId = _stats.PendingBossLoot.itemId;
        _milestoneLootCopies = _stats.OwnedItems[_milestoneLootId];
        UnityEngine.Object.FindObjectOfType<AdventureGuideUI>().Refresh();
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.MilestoneLoot;
    }

    private static void ValidateQuickInterruptControls()
    {
        var skills = SkillManager.Instance;
        bool automatic = skills.AutoCast;
        int mask = skills.ManualSkillMask;
        skills.SetAutoCast(false);
        skills.LoadSkillAutoCastPreferences(34);
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        var bar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var slots = Get<SkillSlotUI[]>(bar, "_slots");
        var boss = StartQuickInterruptWarning();
        guide.Refresh();
        bar.RefreshInterrupts();
        Check(guide.Title.Contains("INTERRUPT NOW") && guide.ActionButton.interactable
            && guide.transform.Find("JourneyDescription").GetComponent<TextMeshProUGUI>().text.Contains("Thunder Strike"),
            "Journey offers the real ready Thunder Strike when dodge is cooling down");
        foreach (int slot in new[] { 1, 5 })
        {
            var badge = slots[slot].transform.Find("ManualSkillBadge");
            Check(badge != null && badge.gameObject.activeInHierarchy
                && badge.GetComponentInChildren<TextMeshProUGUI>().text == "INTERRUPT"
                && !badge.GetComponent<Image>().raycastTarget
                && !GetWorldRect((RectTransform)badge).Overlaps(GetWorldRect(Get<TextMeshProUGUI>(slots[slot], "_cooldownText").rectTransform)),
                "Ready stun slots show an actionable interrupt cue without blocking taps or cooldowns: " + slot);
        }
        Canvas.ForceUpdateCanvases();
        foreach (var text in guide.GetComponentsInChildren<TextMeshProUGUI>().Concat(bar.GetComponentsInChildren<TextMeshProUGUI>()))
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Interrupt cues fit the portrait combat UI: " + text.name);
        }
        int saves = 0;
        Action saved = () => saves++;
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        float dodge = _hero.DodgeRemaining;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(guide.ActionButton);
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(!boss.IsWindingUp && boss.InterruptCount == 1 && boss.VulnerabilityBonus == 0.35f
            && skills.GetCooldownRemaining(1) == skills.EquippedSkills[1].cooldown && skills.GetCooldownRemaining(5) == 0,
            "A Journey pointer click performs exactly one real interrupt and leaves the other stun ready");
        Check(saves == 0 && _stats.Gold == gold && _stats.Diamonds == diamonds && _hero.DodgeRemaining == dodge
            && skills.ManualSkillMask == 34 && !skills.AutoCast,
            "Quick interruption spends its normal skill cooldown without saving, spending currency or changing dodge and Auto choices");
        bar.RefreshInterrupts();
        Check(slots[1].transform.Find("ManualSkillBadge").GetComponentInChildren<TextMeshProUGUI>().text == "MANUAL"
            && slots[5].transform.Find("ManualSkillBadge").GetComponentInChildren<TextMeshProUGUI>().text == "MANUAL",
            "Resolved warnings immediately restore the retained MANUAL badges");

        boss = StartQuickInterruptWarning();
        guide.Refresh();
        Get<float[]>(skills, "_cooldownTimers")[1] = 2f;
        ClickUI(guide.ActionButton);
        Check(boss.IsWindingUp && skills.GetCooldownRemaining(5) == 0,
            "A stale Thunder Strike action cannot silently cast a newly selected Berserk Roar");
        Check(guide.transform.Find("JourneyDescription").GetComponent<TextMeshProUGUI>().text.Contains("Berserk Roar"),
            "The refreshed Journey names the fallback stun before a new click can use it");
        ClickUI(guide.ActionButton);
        Check(!boss.IsWindingUp && boss.InterruptCount == 1 && skills.GetCooldownRemaining(5) > 0,
            "A new intentional pointer click can use the previewed fallback stun");

        boss = StartQuickInterruptWarning();
        guide.Refresh();
        boss.Stun(0.01f);
        Set(boss, "_stunTimer", 0f);
        Set(boss, "_heavyAttackCooldown", 0f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "A second warning starts before consuming a stale first-warning action");
        ClickUI(guide.ActionButton);
        Check(boss.IsWindingUp && skills.GetCooldownRemaining(1) == 0,
            "A stale action from an interrupted warning cannot carry over to a later warning on the same boss");

        boss = StartQuickInterruptWarning();
        guide.Refresh();
        boss.CentralizedUpdate(2, _hero.transform.position);
        ClickUI(guide.ActionButton);
        Check(skills.GetCooldownRemaining(1) == 0 && skills.GetCooldownRemaining(5) == 0,
            "A warning that impacts before pointer handling cannot consume a late quick interrupt");

        boss = StartQuickInterruptWarning();
        Get<float[]>(skills, "_cooldownTimers")[1] = Get<float[]>(skills, "_cooldownTimers")[5] = 3f;
        guide.Refresh();
        bar.RefreshInterrupts();
        Check(guide.Title.Contains("DEFENSE RECOVERING") && !guide.ActionButton.interactable && !skills.AutoCast,
            "When no defense is available Journey reports recovery instead of enabling global Auto");
        _hero.transform.position = BattleLane.Position(boss.HeavyAttackCenter.x - EnemyController.HeavyAttackRadius - 1);
        guide.Refresh();
        Check(guide.Title.Contains("OUTSIDE GROUND SLAM") && !guide.ActionButton.interactable,
            "The guide identifies a currently safe position outside the locked danger area");
        _stage.LoadProgress(2, 0, false);
        skills.LoadSkillAutoCastPreferences(mask);
        skills.SetAutoCast(automatic);
    }

    private static void ValidateDodgeActionContext()
    {
        var skills = SkillManager.Instance;
        bool automatic = skills.AutoCast;
        skills.SetAutoCast(false);
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        var combat = _hero.GetComponent<HeroCombat>();
        var boss = StartQuickInterruptWarning();
        Set(_hero, "_dodgeCooldown", 0f);
        guide.Refresh();
        Check(guide.Title.Contains("DODGE NOW") && guide.ActionButton.interactable,
            "A fresh boss warning previews a usable Dodge before checking stale input");
        boss.Stun(0.01f);
        Set(boss, "_stunTimer", 0f);
        Set(boss, "_heavyAttackCooldown", 0f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Set(combat, "_comboHits", 2);
        Set(combat, "_comboTimer", 2f);
        Set(_hero, "_attackTimer", 0.2f);
        var position = _hero.transform.position;
        ClickUI(guide.ActionButton);
        Check(boss.IsWindingUp && !_hero.IsDodging && _hero.DodgeRemaining == 0f
            && combat.ComboHits == 2 && Get<float>(_hero, "_attackTimer") == 0.2f && _hero.transform.position == position,
            "A Dodge tap previewed for an interrupted warning cannot spend cooldown or cancel combat for its replacement");
        ClickUI(guide.ActionButton);
        Check(_hero.IsDodging && _hero.DodgeRemaining == HeroController.DodgeCooldown && combat.ComboHits == 0,
            "A new intentional tap can dodge the refreshed replacement warning");

        boss = StartQuickInterruptWarning();
        _hero.Tick(0f);
        Set(_hero, "_dodgeCooldown", 0f);
        guide.Refresh();
        var previousBoss = boss;
        uint previousVersion = boss.SpawnVersion;
        boss = StartQuickInterruptWarning();
        Set(_hero, "_dodgeCooldown", 0f);
        Check(boss != previousBoss || boss.SpawnVersion != previousVersion,
            "A replacement encounter has a different boss identity even when its pooled object is reused");
        ClickUI(guide.ActionButton);
        Check(!_hero.IsDodging && _hero.DodgeRemaining == 0f && boss.IsWindingUp,
            "A Dodge tap previewed in the previous encounter cannot consume a dodge against a new boss spawn");

        // Moving into the gold timing window keeps the same warning and must accept the original tap.
        boss.CentralizedUpdate(boss.WindupRemaining - 0.4f, _hero.transform.position);
        ClickUI(guide.ActionButton);
        Check(_hero.IsDodging && _hero.DodgeRemaining == HeroController.DodgeCooldown,
            "The same previewed warning still accepts Dodge after entering its Perfect Dodge timing window");
        _hero.Tick(HeroController.DodgeDuration);
        boss.CentralizedUpdate(0.5f, _hero.transform.position);
        _hero.Tick(0.01f);
        Check(combat.IsPerfectCounterattack && !boss.LastHeavyAttackHitHero,
            "Warning identity checks preserve actual Perfect Dodge timing and its earned counterattack");
        _stage.LoadProgress(2, 0, false);
        skills.SetAutoCast(automatic);
    }

    private static EnemyController StartQuickInterruptWarning()
    {
        _stage.LoadProgress(5, 15, false);
        Check(_stage.TryChallengeBoss(), "A real boss starts for the quick interrupt controls");
        var skills = SkillManager.Instance;
        skills.SetSkill(1, skills.EquippedSkills[1]);
        skills.SetSkill(5, skills.EquippedSkills[5]);
        Set(skills, "_castLock", 0f);
        Set(_hero, "_dodgeCooldown", 3f);
        var boss = _stage.CurrentBoss;
        boss.InitializeStats(BigDouble.Max(1000000, _stats.TotalAtk * 1000), 1, 0);
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        Set(boss, "_heavyAttackCooldown", 0f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "The quick interrupt controls receive an actual locked Ground Slam warning");
        return boss;
    }

    private static void ValidateMilestoneLoot()
    {
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        guide.Refresh();
        Check(guide.Title.Contains("BONUS EQUIPMENT") && ReadSceneSave().pendingBossLootId == _milestoneLootId,
            "Milestone equipment has a persistent, actionable journey notification");
        ClickUI(guide.ActionButton);
        Check(_ui.CurrentTab == NavTab.Inventory && _stats.PendingBossLoot == null
            && string.IsNullOrEmpty(ReadSceneSave().pendingBossLootId),
            "View Loot opens Equipment and saves acknowledgement without granting another reward");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.MilestoneDetails;
    }

    private static void ValidateMilestoneDetails()
    {
        var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        Check(details != null && details.IsOpen && details.SelectedItemId == _milestoneLootId
            && _stats.OwnedItems[_milestoneLootId] == _milestoneLootCopies,
            "Viewing the milestone reward opens that exact item's Details and preserves its owned copies");
        ClickUI(Get<Button>(details, "_closeBtn"));
        ValidateBossTraitControls();
        ValidateRegionalBossControls();
        _stage.LoadProgress(5, 0, false);
        _ui.SwitchTab(NavTab.Party);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.Party;
    }

    private static void ValidateBossTraitControls()
    {
        _ui.SwitchTab(NavTab.Training);
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        var skills = SkillManager.Instance;
        bool automatic = skills.AutoCast;
        skills.SetAutoCast(false);
        _hero.ConfigureVitals(100000, _stats.DamageReduction, _stats.RageGainMultiplier);
        _hero.Heal(_hero.MaxHp);
        Set(_hero, "_protectionTimer", 0f);
        foreach (int stage in new[] { 6, 7, 8 })
        {
            _stage.LoadProgress(stage, 15, false);
            var expected = BossTraits.AtStage(stage);
            var waveLabel = Get<TextMeshProUGUI>(_bossUI, "_waveProgressText");
            Check(waveLabel.text.Contains(BossTraits.Name(expected)),
                "The real farm header previews the next boss trait: " + expected);
            waveLabel.ForceMeshUpdate();
            Check(!waveLabel.isTextOverflowing, "The trait preview fits the existing wave header: " + expected);
            ClickUI(Get<Button>(_bossUI, "_challengeBossBtn"));
            var boss = _stage.CurrentBoss;
            boss.InitializeStats(1000000, 10, 0);
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            guide.Refresh();
            Check(boss.Trait == expected && guide.Title.Contains(BossTraits.Name(expected))
                && guide.transform.Find("JourneyDescription").GetComponent<TextMeshProUGUI>().text == BossTraits.Hint(expected),
                "A real challenge click starts the advertised boss and displays its counterplay: " + expected);
            if (expected == BossTrait.Bulwark)
            {
                BigDouble health = boss.CurrentHp;
                _hero.GetComponent<HeroCombat>().DealDamage(boss, 100, false, Vector2.zero);
                Check(Math.Abs((double)(health - boss.CurrentHp) - 70) < 0.001,
                    "The real scene Bulwark mitigates leader damage before the guard breaks");
                BeginTraitWarning(boss);
                int slot = Enumerable.Range(0, SkillManager.MaxSkillSlots).First(index => skills.EquippedSkills[index]?.skillType == SkillType.ThunderStrike);
                skills.SetSkill(slot, skills.EquippedSkills[slot]);
                Set(skills, "_castLock", 0f);
                var skillSlot = UnityEngine.Object.FindObjectOfType<SkillBarUI>().GetComponentsInChildren<SkillSlotUI>()
                    .Single(control => control.name == "Slot_" + slot);
                skillSlot.SetSkill(skills.EquippedSkills[slot]);
                ClickUI(Get<Button>(skillSlot, "_button"));
                guide.Refresh();
                string guideCopy = guide.transform.Find("JourneyDescription").GetComponent<TextMeshProUGUI>().text;
                string skillCopy = UnityEngine.Object.FindObjectOfType<SkillBarUI>().transform
                    .Find("CastFeedback").GetComponent<TextMeshProUGUI>().text;
                Check(!boss.IsGuarded && !boss.IsWindingUp && boss.InterruptCount == 1 && guideCopy.Contains("GUARD BROKEN"),
                    $"An actual skill pointer click interrupts Bulwark, opens its armor and explains the damage window "
                    + $"(guarded {boss.IsGuarded}, charging {boss.IsWindingUp}, interrupts {boss.InterruptCount}, guide: '{guideCopy}', skill: '{skillCopy}')");
            }
            else if (expected == BossTrait.Blooddrinker)
            {
                boss.TakeDamage(400000, false, Vector2.zero);
                BigDouble health = boss.CurrentHp;
                BeginTraitWarning(boss);
                boss.CentralizedUpdate(2, _hero.transform.position);
                Check(Math.Abs((double)(boss.CurrentHp - health) - 50000) < 0.001 && boss.SlamHeals == 1,
                    "A real scene Ground Slam restores five percent of Blooddrinker's maximum HP");
                BeginTraitWarning(boss);
                Set(_hero, "_dodgeCooldown", 0f);
                guide.Refresh();
                Check(guide.Title.Contains("DODGE NOW"), "Blooddrinker warnings preserve the Journey dodge action");
                ClickUI(guide.ActionButton);
                _hero.Tick(HeroController.DodgeDuration);
                health = boss.CurrentHp;
                var heroHealth = _hero.CurrentHp;
                boss.CentralizedUpdate(2, _hero.transform.position);
                Check(boss.CurrentHp == health && boss.SlamHeals == 1 && _hero.CurrentHp == heroHealth,
                    "A real Dodge pointer click prevents both Blooddrinker damage and its next heal");
                _hero.Tick(0.01f);
            }
            else
            {
                BeginTraitWarning(boss);
                Check(Mathf.Abs(boss.WindupRemaining - 1.6f) < 0.001,
                    "The real Ravager warning leaves the original reaction window intact");
            }
            typeof(BossHealthBarUI).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_bossUI, null);
            var name = Get<TextMeshProUGUI>(_bossUI, "_bossNameText");
            Check(name.text.Contains(BossTraits.Name(expected)) || name.text.Contains("GROUND SLAM"),
                "The live boss bar reports the trait or urgent Ground Slam warning: " + expected);
            foreach (var label in _bossUI.GetComponentsInChildren<TextMeshProUGUI>().Concat(guide.GetComponentsInChildren<TextMeshProUGUI>()))
            {
                label.ForceMeshUpdate();
                Check(!label.isTextOverflowing, "Boss trait guidance fits the actual HUD: " + label.name);
            }
            ClickUI(Get<Button>(_bossUI, "_challengeBossBtn"));
            Check(_stage.State == StageState.FarmingMobs && ReadSceneSave().farmMode && !boss.gameObject.activeSelf,
                "The real Retreat control clears the trait boss and saves farming: " + expected);
        }
        _stage.LoadProgress(10, 15, false);
        var milestone = Get<TextMeshProUGUI>(_bossUI, "_waveProgressText");
        milestone.ForceMeshUpdate();
        Check(milestone.text.Contains("BLOODDRINKER") && milestone.text.Contains("EPIC GEAR") && !milestone.isTextOverflowing,
            "The real wave preview fits both the next trait and milestone equipment reward");
        _stats.RecalculateStats();
        skills.SetAutoCast(automatic);
    }

    private static void ValidateRegionalBossControls()
    {
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        var skills = SkillManager.Instance;
        bool automatic = skills.AutoCast;
        skills.SetAutoCast(false);
        int slot = Enumerable.Range(0, SkillManager.MaxSkillSlots).First(index => skills.EquippedSkills[index]?.skillType == SkillType.ThunderStrike);
        foreach (int stage in new[] { 11, 21, 31, 41 })
        {
            _stage.LoadProgress(stage, 15, false);
            typeof(HeroController).GetMethod("Respawn", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_hero, null);
            _hero.ConfigureVitals(100000, 0, 1);
            _hero.Heal(_hero.MaxHp);
            Set(_hero, "_protectionTimer", 0f);
            var profile = RegionalBosses.AtStage(stage);
            Check(Get<TextMeshProUGUI>(_bossUI, "_waveProgressText").text.Contains(profile.Name), "Farm previews the regional boss name: " + stage);
            ClickUI(Get<Button>(_bossUI, "_challengeBossBtn"));
            var boss = _stage.CurrentBoss;
            boss.InitializeStats(1000000, 10, 0);
            boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
            BeginTraitWarning(boss);
            boss.CentralizedUpdate(2, _hero.transform.position);
            skills.SetSkill(slot, skills.EquippedSkills[slot]);
            Set(skills, "_castLock", 0f);
            guide.Refresh();
            Check(boss.HasGroundHazard && guide.Title.Contains("CLEAR GROUND") && guide.ActionButton.interactable,
                "Journey exposes the actual ready stun for the regional ground effect: " + stage);
            var gold = _stats.Gold;
            int diamonds = _stats.Diamonds;
            ClickUI(guide.ActionButton);
            Check(!boss.HasGroundHazard && skills.GetCooldownRemaining(slot) > 0 && _stats.Gold == gold && _stats.Diamonds == diamonds,
                "A real Clear Ground pointer click casts the ready stun and removes the hazard: " + stage);
            typeof(BossHealthBarUI).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_bossUI, null);
            Check(Get<TextMeshProUGUI>(_bossUI, "_bossNameText").text.Contains(profile.Name), "The live boss bar retains the regional identity");
            foreach (var label in _bossUI.GetComponentsInChildren<TextMeshProUGUI>().Concat(guide.GetComponentsInChildren<TextMeshProUGUI>()))
            {
                label.ForceMeshUpdate();
                Check(!label.isTextOverflowing, "Regional boss HUD text fits: " + label.name);
            }
            ClickUI(Get<Button>(_bossUI, "_challengeBossBtn"));
            Check(!boss.HasGroundHazard && _hero.GroundMovementMultiplier == 1, "The real Retreat control clears regional effects");
        }
        skills.SetAutoCast(automatic);
        _stats.RecalculateStats();
    }

    private static void BeginTraitWarning(EnemyController boss)
    {
        boss.transform.position = BattleLane.Position(_hero.transform.position.x + 1);
        Set(boss, "_heavyAttackCooldown", 0f);
        Set(boss, "_attackCooldown", 100f);
        boss.CentralizedUpdate(0.01f, _hero.transform.position);
        Check(boss.IsWindingUp, "A real boss trait starts its locked Ground Slam warning");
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
        BigDouble unlinkedAttack = _stats.TotalAtk, unlinkedHealth = _stats.TotalHp;
        Check(_stats.ActivePartySynergy == PartySynergy.None, "A single real recruit has no active formation bonus");
        ClickUI(partyUI.TrainingButton(CompanionRole.Mage));
        ClickUI(partyUI.TrainingButton(CompanionRole.Priest));
        Check(_stats.DeployedCompanionCount == 2 && !partyUI.DeploymentButton(CompanionRole.Priest).interactable,
            "The formation UI enforces its two support slots");
        var synergyLabel = partyUI.transform.Find("PartySynergy").GetComponent<TextMeshProUGUI>();
        Check(_stats.ActivePartySynergy == PartySynergy.Crossfire && _stats.TotalAtk == unlinkedAttack * 1.15
            && synergyLabel.text.Contains("CROSSFIRE") && synergyLabel.text.Contains("ATK +15%"),
            "Recruiting the second companion activates Crossfire in both the real combat build and Party text");
        BigDouble hpRatio = _hero.CurrentHp / _hero.MaxHp;
        ClickUI(partyUI.DeploymentButton(CompanionRole.Mage));
        ClickUI(partyUI.DeploymentButton(CompanionRole.Priest));
        Check(_stats.IsCompanionDeployed(CompanionRole.Priest) && !_stats.IsCompanionDeployed(CompanionRole.Mage),
            "Real UI input swaps a resting mage for the priest");
        Check(_stats.ActivePartySynergy == PartySynergy.Trailguard && _stats.TotalHp == unlinkedHealth * 1.15
            && _stats.TotalAtk == unlinkedAttack && synergyLabel.text.Contains("TRAILGUARD"),
            "A real formation swap replaces the attack bonus with Trailguard HP and updates its explanation");
        Check(Math.Abs((double)(_hero.CurrentHp / _hero.MaxHp - hpRatio)) < 0.000001,
            "Swapping the HP synergy through pointer input preserves the wounded leader's HP percentage");
        gold = _stats.Gold;
        int deploymentSaves = 0;
        Action deploymentSaved = () => deploymentSaves++;
        SaveSystem.Instance.OnSaveCompleted += deploymentSaved;
        ClickUI(partyUI.DeploymentButton(CompanionRole.Ranger));
        Check(_stats.ActivePartySynergy == PartySynergy.None && synergyLabel.text.Contains("NONE"),
            "Benching one member immediately removes the displayed and active formation bonus");
        ClickUI(partyUI.DeploymentButton(CompanionRole.Mage));
        Check(_stats.ActivePartySynergy == PartySynergy.Spellward && _stats.DamageReduction >= 0.08f
            && synergyLabel.text.Contains("SPELLWARD") && synergyLabel.text.Contains("Damage reduction +8%")
            && ReadSceneSave().deployedCompanions == 6 && deploymentSaves == 2 && _stats.Gold == gold,
            "Actual deployment clicks activate Spellward and immediately save the formation without spending");
        ClickUI(partyUI.DeploymentButton(CompanionRole.Mage));
        ClickUI(partyUI.DeploymentButton(CompanionRole.Ranger));
        SaveSystem.Instance.OnSaveCompleted -= deploymentSaved;
        Check(_stats.ActivePartySynergy == PartySynergy.Trailguard && ReadSceneSave().deployedCompanions == 5
            && Math.Abs((double)(_hero.CurrentHp / _hero.MaxHp - hpRatio)) < 0.000001,
            "Returning to Trailguard cannot heal by repeatedly toggling the HP bonus");
        var party = _hero.GetComponent<PartyManager>();
        Check(party != null && party.GetCompanion(CompanionRole.Ranger) != null && party.GetCompanion(CompanionRole.Priest) != null,
            "Recruitment produces animated support actors in the real scene");
        var purchaseMode = partyUI.PurchaseModeButton;
        Check(purchaseMode != null && partyUI.RequestedCount == 1 && ((RectTransform)purchaseMode.transform).rect.height >= 48,
            "Party starts at x1 with a readable batch-mode touch target");
        foreach (var role in new[] { CompanionRole.Ranger, CompanionRole.Mage, CompanionRole.Priest })
        {
            Check(!GetWorldRect((RectTransform)purchaseMode.transform).Overlaps(GetWorldRect((RectTransform)partyUI.TrainingButton(role).transform)),
                "The Party batch control stays clear of each recruit/upgrade button: " + role);
            Check(!GetWorldRect(synergyLabel.rectTransform).Overlaps(GetWorldRect((RectTransform)partyUI.TrainingButton(role).transform))
                && ((RectTransform)partyUI.DeploymentButton(role).transform).rect.height >= 48,
                "The synergy explanation stays clear of usable formation controls: " + role);
        }
        _stats.AddGold(100000, false);
        int trainingMode = _training.RequestedCount;
        int trainingGoal = _stats.GetGoalProgress(ExpeditionGoal.Training);
        int diamonds = _stats.Diamonds, mask = _stats.DeployedCompanionMask, saves = 0;
        BigDouble heroHp = _hero.CurrentHp;
        var ranger = party.GetCompanion(CompanionRole.Ranger);
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        gold = _stats.Gold;
        ClickUI(purchaseMode);
        Check(partyUI.RequestedCount == 10 && saves == 0 && _stats.Gold == gold && _training.RequestedCount == trainingMode,
            "The actual Party mode button selects x10 without spending, saving or changing hero Training's mode");
        var quote = _stats.GetCompanionTrainingQuote(CompanionRole.Ranger, 10);
        Check(quote.Count == 10 && partyUI.TrainingButton(CompanionRole.Ranger).GetComponentInChildren<TextMeshProUGUI>().text
            .Contains(BigNumberFormatter.Format(quote.Cost))
            && partyUI.transform.Find("Companion_Ranger/Power").GetComponent<TextMeshProUGUI>().text.Contains("Lv.1 -> Lv.11"),
            "The actual Party row previews the affordable batch price and resulting trained level");
        ClickUI(partyUI.TrainingButton(CompanionRole.Ranger));
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == 11 && _stats.Gold == gold - quote.Cost && saves == 1
            && ReadSceneSave().companionLevels[0] == 11 && party.GetCompanion(CompanionRole.Ranger) == ranger,
            "One real x10 click trains ten levels, saves once and retains the deployed Ranger actor");
        ClickUI(purchaseMode);
        Check(partyUI.RequestedCount == int.MaxValue && saves == 1, "The actual Party mode cycles from x10 to Max without a save");
        quote = _stats.GetCompanionTrainingQuote(CompanionRole.Mage, int.MaxValue);
        gold = _stats.Gold;
        Check(quote.Count > 0 && !_stats.IsCompanionDeployed(CompanionRole.Mage), "The Max scenario previews affordable levels for a benched Mage");
        ClickUI(partyUI.TrainingButton(CompanionRole.Mage));
        _trainedMageLevel = 1 + quote.Count;
        Check(_stats.GetCompanionLevel(CompanionRole.Mage) == _trainedMageLevel && _stats.Gold == gold - quote.Cost
            && saves == 2 && ReadSceneSave().companionLevels[1] == _trainedMageLevel
            && _stats.DeployedCompanionMask == mask && _stats.Diamonds == diamonds && _hero.CurrentHp == heroHp
            && _stats.GetGoalProgress(ExpeditionGoal.Training) == trainingGoal,
            "A real Max click buys exactly its quote and saves once while preserving deployment, leader HP and training goals");
        ClickUI(purchaseMode);
        Check(partyUI.RequestedCount == 1 && saves == 2, "Party purchase mode cycles back to x1");
        SaveSystem.Instance.OnSaveCompleted -= saved;
        ClickUI(purchaseMode);
        foreach (var text in partyUI.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Formation label fits: " + text.name);
        }
        ClickUI(Get<Button>(_ui, "_tabGoalsBtn"));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.Goals;
    }

    private static void ValidateAutomaticTrainingControls()
    {
        _training.RefreshUI();
        var auto = _training.transform.Find("AutoTraining").GetComponent<Button>();
        Check(auto.interactable && !GetWorldRect(auto.transform as RectTransform).Overlaps(
            GetWorldRect(Get<Button>(_training, "_purchaseModeBtn").transform as RectTransform)),
            "Automatic training unlocks at stage five without covering the manual purchase mode");
        ClickUI(auto);
        Check(_stats.AutomationMode == TrainingAutomationMode.Balanced
            && ReadSceneSave().trainingAutomationMode == (int)TrainingAutomationMode.Balanced,
            "A real Auto Training click opts into Balanced and saves the preference");
        int before = _stats.AtkLevel + _stats.HpLevel;
        Check(_stats.TickTrainingAutomation(TrainingAutomation.Interval) && _stats.AtkLevel + _stats.HpLevel == before + 1,
            "The actual scene buys one real training level when automatic farming reaches its interval");
        var stored = ReadSceneSave();
        Check(stored.atkLevel == _stats.AtkLevel && stored.hpLevel == _stats.HpLevel && _stats.Gold >= TrainingAutomation.GoldReserve,
            "Automatic training saves its purchased levels while retaining the advertised gold reserve");
        ClickUI(auto);
        Check(_stats.AutomationMode == TrainingAutomationMode.Attack, "Auto Training cycles to ATK mode");
        ClickUI(auto);
        Check(_stats.AutomationMode == TrainingAutomationMode.Health, "Auto Training cycles to HP mode");
        ClickUI(auto);
        Check(_stats.AutomationMode == TrainingAutomationMode.Off && ReadSceneSave().trainingAutomationMode == 0,
            "The player can return to manual training and the saved preference stops automatic spending");
        foreach (var label in _training.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Automatic training leaves every training label readable: " + label.name);
        }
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
            if (!_automationExercised && _stage.CurrentStage >= TrainingAutomation.UnlockStage)
            {
                _automationStartingLevels = _stats.AtkLevel + _stats.HpLevel;
                _automationExercised = _stats.SetTrainingAutomation(TrainingAutomationMode.Balanced);
                SaveSystem.Instance.SaveGame();
            }
            if (!_automationExercised)
            {
                _stats.PurchaseUpgrades(TrainingStat.Health, 1);
                _stats.PurchaseUpgrades(TrainingStat.Attack, 1);
            }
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
        Check(_automationExercised && _stats.AutomationMode == TrainingAutomationMode.Balanced
            && _stats.AtkLevel + _stats.HpLevel > _automationStartingLevels,
            "Prolonged play unlocks automatic training and continues actual progression through farming and boss encounters");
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
        var input = inventory.SearchInput;
        Check(input != null && inventory.ResetButton != null && input.characterLimit == EquipmentSearch.MaxQueryLength
            && !input.richText && !input.restoreOriginalTextOnEscape,
            "Equipment provides a bounded literal-text search field and a reset control");
        var searchHit = RaycastUI((RectTransform)input.transform, out var searchPointer);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(searchHit) == input.gameObject,
            "The visible equipment search field receives pointer input");
        ExecuteEvents.Execute(input.gameObject, searchPointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(input.gameObject, searchPointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(input.gameObject, searchPointer, ExecuteEvents.pointerClickHandler);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.InventorySearch;
    }

    private static void ValidateInventorySearch()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var input = inventory.SearchInput;
        Check(input.isFocused, "Clicking the actual search field focuses it for typing");
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds, copies = _stats.OwnedItems.Values.Sum(), saves = 0;
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        var scroll = inventory.GetComponent<ScrollRect>();
        scroll.verticalNormalizedPosition = 0;
        scroll.velocity = new Vector2(0, 300);
        input.text = "  EPIC weapon  ";
        int expected = _stats.Database.items.Count(item => item.rarity == Rarity.Epic && item.slot == EquipmentSlot.Weapon);
        var content = Get<Transform>(inventory, "_itemsContainer");
        var cards = content.GetComponentsInChildren<ItemCardUI>();
        Check(expected > 0 && inventory.VisibleItemCount == expected && cards.Length == expected
            && cards.All(card => Get<EquipmentDataSO>(card, "_data").rarity == Rarity.Epic
                && Get<EquipmentDataSO>(card, "_data").slot == EquipmentSlot.Weapon),
            "Typing mixed-case words immediately shows only owned Epic weapons");
        Check(scroll.velocity == Vector2.zero && Mathf.Abs(scroll.verticalNormalizedPosition - 1) < 0.001f,
            "Changing search stops momentum and brings the first result into view immediately");
        var summary = inventory.transform.Find("InventorySearchSummary").GetComponent<TextMeshProUGUI>();
        Check(summary.text.Contains($"{expected:N0} / {_fullInventoryCardCount:N0}"),
            "The search summary reports matching equipment against the owned collection");
        var quality = Get<Button>(inventory, "_qualityFilterButton");
        ClickUI(quality);
        var empty = inventory.transform.Find("InventoryEmptyState").GetComponent<TextMeshProUGUI>();
        Check(inventory.VisibleItemCount == 0 && empty.gameObject.activeInHierarchy && empty.text.Contains("NO EQUIPMENT MATCHES"),
            "Conflicting search and quality filters explain why no equipment is shown");
        ClickUI(quality);
        ClickUI(quality);
        Check(inventory.VisibleItemCount == expected, "Selecting Epic quality combines with the existing text search");
        var slot = Get<Button>(inventory, "_filterButton");
        ClickUI(slot);
        Check(inventory.VisibleItemCount == expected, "A compatible slot filter retains every matching weapon");
        ClickUI(slot);
        Check(inventory.VisibleItemCount == 0 && empty.gameObject.activeInHierarchy,
            "Search, slot and quality filters all apply together");
        ClickUI(inventory.ResetButton);
        Check(input.text == "" && inventory.VisibleItemCount == _fullInventoryCardCount && !empty.gameObject.activeSelf
            && slot.GetComponentInChildren<TextMeshProUGUI>().text == "ALL EQUIPMENT"
            && quality.GetComponentInChildren<TextMeshProUGUI>().text == "ALL QUALITIES",
            "A real Reset click clears text, slot and quality filters together");
        input.text = "<b>epic</b>";
        Check(inventory.VisibleItemCount == 0 && !input.textComponent.richText,
            "Search input treats rich-text markup as literal player text");
        input.text = "";
        var typedCharacter = new Event { type = EventType.KeyDown, keyCode = KeyCode.X, character = 'x' };
        for (int i = 0; i < EquipmentSearch.MaxQueryLength + 10; i++) input.ProcessEvent(typedCharacter);
        Check(input.text.Length == EquipmentSearch.MaxQueryLength && inventory.VisibleItemCount == 0,
            "Typing beyond the query limit retains only 64 characters without matching unrelated equipment");
        input.text = "epic weapon";
        Check(content.GetComponentsInChildren<ItemCardUI>(true).Length == _fullInventoryCardCount
            && content.GetComponentsInChildren<ItemCardUI>().All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID())),
            "Typing, empty results and reset reuse the complete inventory card pool");
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(saves == 0 && _stats.Gold == gold && _stats.Diamonds == diamonds && _stats.OwnedItems.Values.Sum() == copies,
            "Browsing search and filters neither saves transactions nor changes currencies or ownership");
        _ui.SwitchTab(NavTab.Training);
        _ui.SwitchTab(NavTab.Inventory);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SearchRestored;
    }

    private static void ValidateSearchRestored()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        Check(inventory.SearchInput.text == "epic weapon" && inventory.VisibleItemCount > 0
            && inventory.GetComponentsInChildren<TMP_InputField>(true).Length == 1,
            "Leaving and reopening Equipment preserves the query without duplicating controls");
        var scroll = inventory.GetComponent<ScrollRect>();
        Rect searchBounds = GetWorldRect((RectTransform)inventory.SearchInput.transform);
        scroll.verticalNormalizedPosition = 0;
        Canvas.ForceUpdateCanvases();
        Check(GetWorldRect((RectTransform)inventory.SearchInput.transform) == searchBounds,
            "The search toolbar stays fixed while equipment results scroll beneath it");
        var summary = inventory.transform.Find("InventorySearchSummary") as RectTransform;
        var hit = RaycastUI(summary, out var pointer);
        Check(hit.GetComponentInParent<ItemCardUI>() == null,
            "The toolbar blocks scrolled equipment cards from receiving clicks through its background");
        scroll.verticalNormalizedPosition = 1;
        foreach (var label in new[] { inventory.SearchInput.textComponent, summary.GetComponent<TextMeshProUGUI>(),
            inventory.ResetButton.GetComponentInChildren<TextMeshProUGUI>() })
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Equipment search text fits its control: " + label.name);
        }
        var card = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>().First();
        _searchedItemId = Get<EquipmentDataSO>(card, "_data").itemId;
        ClickUI(Get<Button>(card, "_detailsBtn"));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SearchDetails;
    }

    private static void ValidateSearchDetails()
    {
        var details = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
        Check(details != null && details.IsOpen && details.SelectedItemId == _searchedItemId,
            "Details opens the exact item displayed by a reused search-result card");
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        int count = inventory.VisibleItemCount;
        ClickUI(Get<Button>(details, "_equipBtn"));
        Check(inventory.SearchInput.text == "epic weapon" && inventory.VisibleItemCount == count
            && Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>()
                .All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID())),
            "Changing equipment through a search result preserves the query, matching items and pooled cards");
        ClickUI(Get<Button>(details, "_closeBtn"));
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SearchReset;
    }

    private static void ValidateSearchReset()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        ClickUI(inventory.ResetButton);
        var cards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        Check(inventory.VisibleItemCount == _fullInventoryCardCount && cards.Length == _fullInventoryCardCount
            && cards.All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID())),
            "Reset after inspecting and equipping a search result restores the entire existing collection");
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
        _ui.SwitchTab(NavTab.Inventory);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.LoadoutsOpen;
    }

    private static void OpenLoadouts()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var controls = new[] { Get<Button>(inventory, "_filterButton"), Get<Button>(inventory, "_qualityFilterButton"), inventory.LoadoutsButton };
        for (int i = 0; i < controls.Length; i++)
        {
            var rect = (RectTransform)controls[i].transform;
            Check(rect.rect.height >= 60 && rect.rect.width >= 200, "Equipment toolbar controls keep readable touch targets");
            for (int j = i + 1; j < controls.Length; j++)
                Check(!GetWorldRect(rect).Overlaps(GetWorldRect((RectTransform)controls[j].transform)), "Equipment sets and filters have separate clickable areas");
        }
        ClickUI(inventory.LoadoutsButton);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.LoadoutsActions;
    }

    private static void ValidateLoadoutActions()
    {
        var popup = UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>();
        Check(popup != null && popup.IsOpen && !popup.ApplyButton(0).interactable && !popup.ApplyButton(1).interactable,
            "The actual gear-sets button opens two empty sets without changing equipment");
        var navigation = Get<Button>(_ui, "_tabGoalsBtn");
        var hit = RaycastUI((RectTransform)navigation.transform, out var pointer);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != navigation.gameObject,
            "The gear-sets modal blocks input to underlying navigation");
        var equipped = _stats.EquippedItems.ToDictionary(pair => pair.Key, pair => pair.Value);
        ClickUI(popup.SaveButton(0));
        Check(_stats.IsEquipmentLoadoutCurrent(0) && ReadSceneSave().equipmentLoadouts[0] != null,
            "The actual Save Current button immediately persists the farming equipment set");
        foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot))) _stats.UnequipItem(slot);
        ClickUI(popup.SaveButton(1));
        Check(_stats.IsEquipmentLoadoutCurrent(1) && _stats.EquippedItems.Count == 0,
            "The real modal saves a deliberately empty set without granting default equipment");
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        double ratio = (double)(_hero.CurrentHp / _hero.MaxHp);
        Check(_stats.TryPreviewEquipmentLoadout(0, out var preview), "The real scene can preview the saved farming set");
        int saves = 0;
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(popup.ApplyButton(0));
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(saves == 1 && _stats.EquippedItems.Count == equipped.Count
            && equipped.All(pair => _stats.EquippedItems.TryGetValue(pair.Key, out var item) && item == pair.Value),
            "The actual Apply button restores all equipment in one immediately saved transaction");
        Check(_stats.TotalAtk == preview.Attack && _stats.TotalHp == preview.Health
            && Math.Abs((double)(_hero.CurrentHp / _hero.MaxHp) - ratio) < 0.00001
            && _stats.Gold == gold && _stats.Diamonds == diamonds,
            "Gear-set preview matches live stats while retaining HP percentage and balances");
        var rider = _hero.transform.Find("VisualRoot/Character/Rider");
        foreach (var item in equipped.Values)
        {
            Check(_hero.GetComponentsInChildren<SpriteRenderer>().Any(renderer => renderer.enabled && !renderer.forceRenderingOff
                && renderer.sprite == item.DisplaySprite), "Applying a saved set restores its character visual: " + item.itemId);
            foreach (var part in item.VisualParts)
            {
                var renderer = rider.Find(part.rendererPath).GetComponent<SpriteRenderer>();
                Check(renderer.gameObject.activeInHierarchy && renderer.enabled && renderer.sprite == part.sprite,
                    "Applying a saved set restores multipart visuals: " + part.rendererPath);
            }
        }
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        var cards = Get<Transform>(inventory, "_itemsContainer").GetComponentsInChildren<ItemCardUI>();
        Check(cards.Length == _fullInventoryCardCount && cards.All(card => _fullInventoryCardInstances.Contains(card.GetInstanceID())),
            "Applying an equipment set reuses the entire inventory card pool");
        foreach (var label in popup.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Gear-set text fits its modal: " + label.name);
        }
        ClickUI(popup.transform.Find("Card/Close").GetComponent<Button>());
        Check(!popup.IsOpen, "The actual Close button dismisses the gear-sets modal");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.LoadoutsClose;
    }

    private static void FinishLoadouts()
    {
        var inventory = UnityEngine.Object.FindObjectOfType<InventoryTabUI>();
        ClickUI(inventory.LoadoutsButton);
        Check(UnityEngine.Object.FindObjectsOfType<EquipmentLoadoutsUI>().Length == 1,
            "Reopening gear sets reuses a single modal");
        _ui.SwitchTab(NavTab.Training);
        Check(!UnityEngine.Object.FindObjectsOfType<EquipmentLoadoutsUI>(true).Single().IsOpen,
            "Leaving Equipment closes the gear-sets modal");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SkillTrainingOpen;
    }

    private static void OpenSkillTraining()
    {
        var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        var button = training.SkillTrainingButton;
        var rect = (RectTransform)button.transform;
        Check(rect.rect.height >= 50 && rect.rect.width >= 200
            && !GetWorldRect(rect).Overlaps(GetWorldRect(training.transform.Find("AutoTraining") as RectTransform))
            && !GetWorldRect(rect).Overlaps(GetWorldRect(Get<TextMeshProUGUI>(training, "_stanceDescription").rectTransform))
            && !GetWorldRect(rect).Overlaps(GetWorldRect(Get<Button>(training, "_purchaseModeBtn").transform as RectTransform)),
            "Skill Training has a separate touch target beside the stance description and above purchase controls");
        ClickUI(button);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SkillTrainingActions;
    }

    private static void ValidateSkillTrainingActions()
    {
        var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
        Check(popup != null && popup.IsOpen && Enumerable.Range(0, SkillTraining.Count).All(slot => popup.UpgradeButton(slot) != null),
            "Training opens six independent skill upgrade rows through the actual pointer button");
        var navigation = Get<Button>(_ui, "_tabGoalsBtn");
        var hit = RaycastUI((RectTransform)navigation.transform, out var pointer);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != navigation.gameObject,
            "The Skill Training modal blocks underlying navigation input");
        // Keep a real cooldown running while training to verify that purchases cannot grant a free cast.
        var skills = SkillManager.Instance;
        float[] cooldowns = (float[])typeof(SkillManager).GetField("_cooldownTimers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skills);
        cooldowns[0] = 2f;
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds;
        BigDouble cost = _stats.GetSkillUpgradeCost(SkillType.Whirlwind);
        int level = _stats.GetSkillLevel(SkillType.Whirlwind);
        int saves = 0;
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(popup.UpgradeButton(0));
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(_stats.GetSkillLevel(SkillType.Whirlwind) == level + 1 && _stats.Gold == gold - cost
            && _stats.Diamonds == diamonds && saves == 1 && ReadSceneSave().skillLevels[(int)SkillType.Whirlwind] == level + 1,
            "A real skill upgrade click buys one displayed level and saves it immediately");
        Check(skills.GetCooldownRemaining(0) == 2f && _stats.GetSkillLevel(SkillType.ThunderStrike) == 1,
            "Skill training preserves active cooldowns and other skills' independent levels");
        ClickUI(popup.UpgradeButton(3));
        Check(_stats.GetSkillLevel(SkillType.BloodRush) == 2, "The real Blood Rush upgrade buys its next duration and damage tier");
        skills.SetAutoCast(true);
        var autoGold = _stats.Gold;
        var health = _hero.CurrentHp;
        float rush = Get<float>(_hero, "_rushTimer"), castLock = Get<float>(skills, "_castLock");
        var beforeCooldowns = (float[])cooldowns.Clone();
        saves = 0;
        SaveSystem.Instance.OnSaveCompleted += saved;
        foreach (int slot in new[] { 1, 5 })
        {
            var autoButton = popup.AutoCastButton(slot);
            var autoRect = (RectTransform)autoButton.transform;
            Check(autoButton.interactable && autoRect.rect.height >= 48
                && !GetWorldRect(autoRect).Overlaps(GetWorldRect((RectTransform)popup.UpgradeButton(slot).transform)),
                "Each individual Auto choice has a separate, usable touch target: " + slot);
            ClickUI(autoButton);
            Check(!skills.IsSkillAutoCastEnabled(slot) && autoButton.GetComponentInChildren<TextMeshProUGUI>().text == "MANUAL ONLY",
                "A real pointer click reserves this stun while other skills remain automatic: " + slot);
        }
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(saves == 2 && ReadSceneSave().manualSkillMask == 34 && ReadSceneSave().skillAutoCastMode == 2
            && _stats.Gold == autoGold && _hero.CurrentHp == health && _stats.Diamonds == diamonds
            && Get<float>(_hero, "_rushTimer") == rush && Get<float>(skills, "_castLock") == castLock
            && cooldowns.SequenceEqual(beforeCooldowns),
            "Individual Auto clicks save once each without spending, healing or refreshing cooldowns and active buffs");
        foreach (var label in popup.GetComponentsInChildren<TextMeshProUGUI>())
        {
            label.ForceMeshUpdate();
            Check(!label.isTextOverflowing, "Skill training text fits its modal: " + label.name);
        }
        ClickUI(popup.transform.Find("Card/Close").GetComponent<Button>());
        Check(!popup.IsOpen, "The Skill Training Close button dismisses its modal");
        var skillBar = UnityEngine.Object.FindObjectOfType<SkillBarUI>();
        var skillSlots = Get<SkillSlotUI[]>(skillBar, "_slots");
        foreach (int slot in new[] { 1, 5 })
        {
            var badge = skillSlots[slot].transform.Find("ManualSkillBadge");
            Check(badge != null && badge.gameObject.activeInHierarchy && !badge.GetComponent<Image>().raycastTarget
                && !GetWorldRect((RectTransform)badge).Overlaps(GetWorldRect(Get<TextMeshProUGUI>(skillSlots[slot], "_cooldownText").rectTransform)),
                "Reserved skills show a reused manual badge clear of cooldown numbers and pointer input: " + slot);
        }
        Check(Get<TextMeshProUGUI>(skillBar, "_autoStatusText").text.Contains("4/6"),
            "Global Auto reports four selected skills out of six unlocked skills");
        ClickUI(Get<Button>(skillBar, "_autoToggleBtn"));
        Check(!skills.AutoCast && skills.ManualSkillMask == 34, "Global Auto OFF retains the individual selection");
        ClickUI(Get<Button>(skillBar, "_autoToggleBtn"));
        Check(skills.AutoCast && skills.ManualSkillMask == 34, "Global Auto ON resumes the chosen skills without releasing stuns");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.SkillTrainingClose;
    }

    private static void FinishSkillTraining()
    {
        var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        ClickUI(training.SkillTrainingButton);
        Check(UnityEngine.Object.FindObjectsOfType<SkillTrainingUI>().Length == 1,
            "Reopening Skill Training reuses the existing modal");
        var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
        _ui.SwitchTab(NavTab.Inventory);
        Check(!popup.IsOpen, "Leaving Training closes its skill modal");
        _ui.SwitchTab(NavTab.Training);
        SaveSystem.Instance.SaveGame();
        Check(SaveSystem.Instance.LoadGame(), "Actual scene can save and reload after prolonged play");
        Check(_stats.GetSkillLevel(SkillType.Whirlwind) == 2 && _stats.GetSkillLevel(SkillType.BloodRush) == 2
            && _stats.GetSkillLevel(SkillType.ThunderStrike) == 1,
            "The actual scene reload restores independently trained skill levels");
        Check(SkillManager.Instance.AutoCast && SkillManager.Instance.ManualSkillMask == 34
            && !SkillManager.Instance.IsSkillAutoCastEnabled(1) && !SkillManager.Instance.IsSkillAutoCastEnabled(5),
            "The actual scene reload restores selective Auto alongside trained skill levels");
        Check(_stats.IsEquipmentLoadoutCurrent(0) && _stats.HasEquipmentLoadout(1)
            && _stats.CopyEquipmentLoadouts()[1].itemIds.All(string.IsNullOrEmpty),
            "The actual scene reload preserves both the equipped farming set and intentionally empty boss set");
        Check(_stats.AdventureClaims == 1, "Prolonged play and reload preserve the journey's claimed reward");
        Check(_stats.AutomationMode == TrainingAutomationMode.Balanced,
            "Prolonged play and reload preserve the player's automatic training preference");
        Check(_stats.GetItemEnhancementLevel(_enhancedItemId) == 1,
            "The actual scene reloads its enhanced item level");
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == 11 && _stats.GetCompanionLevel(CompanionRole.Mage) == _trainedMageLevel
            && _stats.IsCompanionDeployed(CompanionRole.Priest) && !_stats.IsCompanionDeployed(CompanionRole.Mage)
            && UnityEngine.Object.FindObjectsOfType<PartyTabUI>(true).Single().RequestedCount == 10,
            "Prolonged play and reload retain bulk-trained levels, the chosen formation and the Party session's batch mode");
        Check(_stats.GetClaimedGoalTiers(ExpeditionGoal.Training) == 1
            && _stats.GetGoalProgress(ExpeditionGoal.Enemies) >= 10,
            "Prolonged play and save reload retain claimed goals and continue combat progress");
        _ui.SwitchTab(NavTab.Goals);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.JournalOpen;
    }

    private static void OpenJournal()
    {
        var goals = UnityEngine.Object.FindObjectOfType<GoalsTabUI>();
        Check(goals.JournalButton != null, "Goals exposes the Journey journal without adding a navigation tab");
        var guide = UnityEngine.Object.FindObjectOfType<AdventureGuideUI>();
        Check(!GetWorldRect((RectTransform)goals.JournalButton.transform).Overlaps(GetWorldRect((RectTransform)guide.transform)),
            "The Journey strip stays clear of the journal's header button even in a short Game view");
        ClickUI(goals.JournalButton);
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.JournalActions;
    }

    private static void ValidateJournalActions()
    {
        var journal = UnityEngine.Object.FindObjectOfType<AdventureJournalUI>();
        Check(journal != null && journal.IsOpen && journal.Scroll.content.childCount == AdventurePath.Count,
            "A real Journey click opens all twenty-two objectives in one reusable journal");
        var scroll = journal.Scroll;
        Check(scroll.vertical && !scroll.horizontal && scroll.content.rect.height > scroll.viewport.rect.height,
            "The full Journey roadmap uses a vertical scroll view");
        scroll.verticalNormalizedPosition = 1;
        var hit = RaycastUI(scroll.viewport, out var pointer);
        var receiver = ExecuteEvents.GetEventHandler<IScrollHandler>(hit);
        Check(receiver == scroll.gameObject, "Objective rows forward scroll input to the journal");
        float previous = scroll.content.anchoredPosition.y;
        pointer.scrollDelta = new Vector2(0, -8);
        ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.scrollHandler);
        Check(scroll.content.anchoredPosition.y > previous, "Actual wheel input moves the Journey objective list");
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 0;
        Canvas.ForceUpdateCanvases();
        Check(GetWorldRect((RectTransform)scroll.content.GetChild(AdventurePath.Count - 1)).Overlaps(GetWorldRect(scroll.viewport)),
            "Scrolling to the bottom reveals the stage-one-hundred objective");
        var navigation = Get<Button>(_ui, "_tabTrainingBtn");
        var navHit = RaycastUI((RectTransform)navigation.transform, out var navPointer);
        Check(ExecuteEvents.GetEventHandler<IPointerClickHandler>(navHit) != navigation.gameObject,
            "The Journey journal blocks underlying navigation input");
        if (_stats.HpLevel < 5)
        {
            _stats.AddGold(10000, false);
            _stats.PurchaseUpgrades(TrainingStat.Health, 5 - _stats.HpLevel);
        }
        journal.Refresh();
        Check(_stats.AdventureClaims == 1 && journal.ClaimButton.interactable, "Current HP training makes the journal's next sequential reward ready");
        var reward = AdventurePath.Reward(1);
        var gold = _stats.Gold;
        int diamonds = _stats.Diamonds, saves = 0;
        Action saved = () => saves++;
        SaveSystem.Instance.OnSaveCompleted += saved;
        ClickUI(journal.ClaimButton);
        SaveSystem.Instance.OnSaveCompleted -= saved;
        Check(_stats.AdventureClaims == 2 && _stats.Gold == gold + reward.Gold && _stats.Diamonds == diamonds + reward.Diamonds
            && saves == 1 && ReadSceneSave().adventureClaims == 2,
            "A real journal claim pays the displayed sequential reward once and saves immediately");
        foreach (var text in journal.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Check(!text.isTextOverflowing, "Journey journal text fits: " + text.name);
        }
        ClickUI(journal.FollowButton);
        Check(!journal.IsOpen && _ui.CurrentTab == NavTab.Party,
            "The journal's Follow button opens the next objective's Party screen and closes the modal");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.JournalClose;
    }

    private static void ReopenJournal()
    {
        _ui.SwitchTab(NavTab.Goals);
        UnityEngine.Object.FindObjectOfType<GoalsTabUI>().ShowJournal();
        Check(UnityEngine.Object.FindObjectsOfType<AdventureJournalUI>().Length == 1,
            "Reopening the Journey journal reuses its existing objective rows");
        _waitFrame = Time.frameCount + 4;
        _phase = Phase.JournalReopened;
    }

    private static void FinishJournal()
    {
        var journal = UnityEngine.Object.FindObjectOfType<AdventureJournalUI>();
        ClickUI(journal.transform.Find("Card/Close").GetComponent<Button>());
        Check(!journal.IsOpen, "The journal Close button dismisses its modal");
        UnityEngine.Object.FindObjectOfType<GoalsTabUI>().ShowJournal();
        _ui.SwitchTab(NavTab.Training);
        Check(!journal.IsOpen, "Leaving Goals closes its Journey journal");
        SaveSystem.Instance.SaveGame();
        Check(SaveSystem.Instance.LoadGame() && _stats.AdventureClaims == 2,
            "Journal claims survive a real scene save roundtrip without replaying previous rewards");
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

    private static T Get<T>(UnityEngine.Object target, string field)
    {
        if (target == null) throw new Exception($"Cannot read {field} from a missing object.");
        var info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
        if (info == null) throw new Exception($"Missing field {target.GetType().Name}.{field}.");
        return (T)info.GetValue(target);
    }

    private static GameSaveData ReadSceneSave()
    {
        var save = SaveSystem.Instance;
        string filename = (string)save.GetType().GetField("_saveFileName", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(save);
        return JsonUtility.FromJson<GameSaveData>(File.ReadAllText(Path.Combine(Application.persistentDataPath, filename)));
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
