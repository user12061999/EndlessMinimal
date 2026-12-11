using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Stats;
using BerserkIdle.Combat;

namespace BerserkIdle.UI
{
    public enum NavTab
    {
        Training,
        Inventory,
        Gacha,
        Party,
        Goals
    }

    /// <summary>
    /// Master UI manager controlling Bottom Navigation Bar tabs and dialog popups.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public const int HudSortingOrder = 2000;

        private static UIManager _instance;
        public static UIManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<UIManager>();
                return _instance;
            }
        }

        [Header("Panels")]
        [SerializeField] private GameObject _trainingPanel;
        [SerializeField] private GameObject _inventoryPanel;
        [SerializeField] private GameObject _gachaPanel;

        [Header("Tab Buttons")]
        [SerializeField] private Button _tabTrainingBtn;
        [SerializeField] private Button _tabInventoryBtn;
        [SerializeField] private Button _tabGachaBtn;
        private GameObject _partyPanel;
        private Button _tabPartyBtn;
        private GameObject _goalsPanel;
        private Button _tabGoalsBtn;
        private Button _settingsButton;
        private AudioSettingsPanelUI _audioSettingsPanel;
        private StatManager _subscribedStats;
        private int _goalBadgeCount = -1;
        public NavTab CurrentTab => _currentTab;
        public Button SettingsButton => _settingsButton;
        public AudioSettingsPanelUI AudioSettingsPanel => _audioSettingsPanel;

        [Header("Tab Sprites")]
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;

        private NavTab _currentTab = NavTab.Training;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, HudSortingOrder);
            var scaler = GetComponent<CanvasScaler>();
            // Preserve room for the fixed-height header, Journey and bottom controls in short Game views.
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var audio = new GameObject("Combat Audio");
            audio.transform.SetParent(transform, false);
            audio.AddComponent<AudioManager>();
            EnsureRuntimeTabs();
            var feedback = new GameObject("BattleFeedback", typeof(RectTransform));
            feedback.layer = gameObject.layer;
            feedback.transform.SetParent(transform, false);
            feedback.AddComponent<BattleFeedbackUI>();

            if (_tabTrainingBtn != null) _tabTrainingBtn.onClick.AddListener(() => SwitchTab(NavTab.Training));
            if (_tabInventoryBtn != null) _tabInventoryBtn.onClick.AddListener(() => SwitchTab(NavTab.Inventory));
            if (_tabGachaBtn != null) _tabGachaBtn.onClick.AddListener(() => SwitchTab(NavTab.Gacha));
        }

        private void Start()
        {
            _subscribedStats = StatManager.Instance;
            _subscribedStats.OnGoalsChanged += RefreshGoalBadge;
            RefreshGoalBadge();
            CasualUI.Apply(transform);
            SwitchTab(NavTab.Training);
        }

        private void OnDestroy()
        {
            if (_subscribedStats != null) _subscribedStats.OnGoalsChanged -= RefreshGoalBadge;
        }

        private void RefreshGoalBadge()
        {
            if (_subscribedStats == null || _tabGoalsBtn == null) return;
            int count = _subscribedStats.ClaimableGoalCount;
            if (_goalBadgeCount == count) return;
            _goalBadgeCount = count;
            _tabGoalsBtn.GetComponentInChildren<TextMeshProUGUI>().text = count > 0 ? $"GOALS ({count})" : "GOALS";
        }

        private GameObject CreateRuntimePanel(string name)
        {
            var template = _trainingPanel.transform as RectTransform;
            var panel = new GameObject(name, typeof(RectTransform));
            panel.layer = _trainingPanel.layer;
            panel.SetActive(false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.SetParent(template.parent, false);
            panelRect.anchorMin = template.anchorMin;
            panelRect.anchorMax = template.anchorMax;
            panelRect.pivot = template.pivot;
            panelRect.anchoredPosition = template.anchoredPosition;
            panelRect.sizeDelta = template.sizeDelta;
            return panel;
        }

        private void EnsureRuntimeTabs()
        {
            if (_trainingPanel == null || _tabTrainingBtn == null) return;
            _partyPanel = CreateRuntimePanel("PartyPanel");
            var party = _partyPanel.AddComponent<PartyTabUI>();
            var text = _tabTrainingBtn.GetComponentInChildren<TextMeshProUGUI>();
            party.Build(text.font, _tabTrainingBtn.GetComponent<Image>().sprite);
            var guide = new GameObject("AdventureGuide", typeof(RectTransform));
            guide.layer = gameObject.layer;
            guide.transform.SetParent(transform, false);
            guide.AddComponent<AdventureGuideUI>().Build(text.font, _tabTrainingBtn.GetComponent<Image>().sprite);
            _tabPartyBtn = Instantiate(_tabTrainingBtn, _tabTrainingBtn.transform.parent);
            _tabPartyBtn.name = "TabParty";
            _tabPartyBtn.onClick.RemoveAllListeners();
            _tabPartyBtn.onClick.AddListener(() => SwitchTab(NavTab.Party));
            _goalsPanel = CreateRuntimePanel("GoalsPanel");
            _goalsPanel.AddComponent<GoalsTabUI>().Build(text.font, _tabTrainingBtn.GetComponent<Image>().sprite);
            _tabGoalsBtn = Instantiate(_tabTrainingBtn, _tabTrainingBtn.transform.parent);
            _tabGoalsBtn.name = "TabGoals";
            _tabGoalsBtn.onClick.RemoveAllListeners();
            _tabGoalsBtn.onClick.AddListener(() => SwitchTab(NavTab.Goals));
            _audioSettingsPanel = new GameObject("AudioSettingsPanel", typeof(RectTransform)).AddComponent<AudioSettingsPanelUI>();
            _audioSettingsPanel.gameObject.layer = gameObject.layer;
            _audioSettingsPanel.transform.SetParent(transform, false);
            _audioSettingsPanel.Build(text.font, _tabTrainingBtn.GetComponent<Image>().sprite, CloseAudioSettings);
            var header = FindObjectOfType<TopHeaderUI>();
            if (header != null) _settingsButton = header.AddSettingsButton(OpenAudioSettings);
            Button[] buttons = { _tabTrainingBtn, _tabInventoryBtn, _tabGachaBtn, _tabPartyBtn, _tabGoalsBtn };
            string[] names = { "TRAINING", "EQUIPMENT", "SUMMON", "PARTY", "GOALS" };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                var rect = buttons[i].transform as RectTransform;
                rect.anchorMin = new Vector2(i / (float)buttons.Length, 0.5f);
                rect.anchorMax = new Vector2((i + 1) / (float)buttons.Length, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(-12, 80);
                foreach (var image in buttons[i].GetComponentsInChildren<Image>())
                    if (image.gameObject != buttons[i].gameObject) image.gameObject.SetActive(false);
                var label = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
                label.text = names[i];
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(-10, -8);
                label.enableAutoSizing = true;
                label.fontSizeMin = 18;
                label.fontSizeMax = 26;
                label.raycastTarget = false;
            }
        }

        public void OpenAudioSettings() => _audioSettingsPanel?.Show();

        private void CloseAudioSettings()
        {
            if (_settingsButton != null) _settingsButton.Select();
        }

        public void SwitchTab(NavTab tab)
        {
            bool changed = _currentTab != tab;
            _currentTab = tab;

            if (_trainingPanel != null) _trainingPanel.SetActive(tab == NavTab.Training);
            if (_inventoryPanel != null) _inventoryPanel.SetActive(tab == NavTab.Inventory);
            if (_gachaPanel != null) _gachaPanel.SetActive(tab == NavTab.Gacha);
            if (_partyPanel != null) _partyPanel.SetActive(tab == NavTab.Party);
            if (_goalsPanel != null) _goalsPanel.SetActive(tab == NavTab.Goals);

            UpdateTabButtonVisual(_tabTrainingBtn, tab == NavTab.Training);
            UpdateTabButtonVisual(_tabInventoryBtn, tab == NavTab.Inventory);
            UpdateTabButtonVisual(_tabGachaBtn, tab == NavTab.Gacha);
            UpdateTabButtonVisual(_tabPartyBtn, tab == NavTab.Party);
            UpdateTabButtonVisual(_tabGoalsBtn, tab == NavTab.Goals);
            if (changed)
            {
                GameObject panel = tab == NavTab.Training ? _trainingPanel : tab == NavTab.Inventory ? _inventoryPanel
                    : tab == NavTab.Gacha ? _gachaPanel : tab == NavTab.Party ? _partyPanel : _goalsPanel;
                UIPanelMotion.Reveal(panel);
                // Styling newly created controls must retain the selected tab's appearance.
                Button[] tabs = { _tabTrainingBtn, _tabInventoryBtn, _tabGachaBtn, _tabPartyBtn, _tabGoalsBtn };
                for (int i = 0; i < tabs.Length; i++) CasualUI.Navigation(tabs[i], i, i == (int)tab);
            }
        }

        private void UpdateTabButtonVisual(Button btn, bool isActive)
        {
            if (btn == null) return;
            if (CombatPresentation.Current != null)
            {
                int index = btn == _tabTrainingBtn ? 0 : btn == _tabInventoryBtn ? 1 : btn == _tabGachaBtn ? 2 : btn == _tabPartyBtn ? 3 : 4;
                CasualUI.Navigation(btn, index, isActive);
                return;
            }
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                if (_activeTabSprite != null && _inactiveTabSprite != null)
                {
                    img.sprite = isActive ? _activeTabSprite : _inactiveTabSprite;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                else
                {
                    img.color = isActive ? new Color(1f, 0.85f, 0.4f) : new Color(0.6f, 0.6f, 0.6f);
                }
            }
        }
    }
}
