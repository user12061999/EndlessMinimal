using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Core;
using BerserkIdle.Stats;
using BerserkIdle.Save;

namespace BerserkIdle.UI
{
    /// <summary>
    /// UI for upgrading character core stats (ATK, HP, Crit Rate) using Gold.
    /// </summary>
    public class TrainingTabUI : MonoBehaviour
    {
        [Header("ATK Upgrade")]
        [SerializeField] private TextMeshProUGUI _atkLevelText;
        [SerializeField] private TextMeshProUGUI _atkValueText;
        [SerializeField] private TextMeshProUGUI _atkCostText;
        [SerializeField] private Button _atkUpgradeBtn;

        [Header("HP Upgrade")]
        [SerializeField] private TextMeshProUGUI _hpLevelText;
        [SerializeField] private TextMeshProUGUI _hpValueText;
        [SerializeField] private TextMeshProUGUI _hpCostText;
        [SerializeField] private Button _hpUpgradeBtn;

        [Header("Crit Rate Upgrade")]
        [SerializeField] private TextMeshProUGUI _critLevelText;
        [SerializeField] private TextMeshProUGUI _critValueText;
        [SerializeField] private TextMeshProUGUI _critCostText;
        [SerializeField] private Button _critUpgradeBtn;

        [Header("Bulk Training")]
        [SerializeField] private Button _purchaseModeBtn;
        [SerializeField] private TextMeshProUGUI _purchaseModeText;
        private int _requestedCount = 1;
        private StatManager _subscribedStats;
        private readonly Button[] _stanceButtons = new Button[4];
        private readonly TextMeshProUGUI[] _stanceLabels = new TextMeshProUGUI[4];
        private TextMeshProUGUI _stanceDescription;
        private float _stanceRefreshTimer;
        private Button _automationButton;
        private TextMeshProUGUI _automationLabel;
        private TextMeshProUGUI _automationHint;
        private Button _skillTrainingButton;
        private SkillTrainingUI _skillTrainingPopup;
        public Button SkillTrainingButton => _skillTrainingButton;

        public int RequestedCount => _requestedCount;

        private void Start()
        {
            EnsureCombatStanceControls();
            EnsureAutomationControls();
            EnsureSkillTrainingControl();
            if (_atkUpgradeBtn != null) _atkUpgradeBtn.onClick.AddListener(OnAtkUpgradeClicked);
            if (_hpUpgradeBtn != null) _hpUpgradeBtn.onClick.AddListener(OnHpUpgradeClicked);
            if (_critUpgradeBtn != null) _critUpgradeBtn.onClick.AddListener(OnCritUpgradeClicked);
            if (_purchaseModeBtn != null) _purchaseModeBtn.onClick.AddListener(CyclePurchaseMode);

            _subscribedStats = StatManager.Instance;
            if (_subscribedStats != null)
            {
                _subscribedStats.OnStatsRecalculated += RefreshUI;
                _subscribedStats.OnCurrenciesChanged += RefreshUI;
                RefreshUI();
            }
            PolishRows();
        }

        private void PolishRows()
        {
            var theme = CombatPresentation.Current;
            if (theme == null) return;
            Button[] buttons = { _atkUpgradeBtn, _hpUpgradeBtn, _critUpgradeBtn };
            TextMeshProUGUI[] levels = { _atkLevelText, _hpLevelText, _critLevelText };
            TextMeshProUGUI[] values = { _atkValueText, _hpValueText, _critValueText };
            Sprite[] icons = { theme.attackIcon, theme.healthIcon, theme.critIcon };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                var row = buttons[i].transform.parent;
                CasualUI.SurfaceImage(row.GetComponent<Image>(), true);
                CasualUI.Icon(row, "StatIcon", icons[i], new Vector2(0.035f, 0.18f), new Vector2(0.14f, 0.82f));
                var buttonRect = (RectTransform)buttons[i].transform;
                buttonRect.anchorMin = new Vector2(0.7f, 0.16f); buttonRect.anchorMax = new Vector2(0.98f, 0.84f);
                buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;
                SetStatLabel(levels[i], new Vector2(0.19f, 0.55f), new Vector2(0.66f, 0.88f), CasualUI.Gold);
                SetStatLabel(values[i], new Vector2(0.19f, 0.16f), new Vector2(0.66f, 0.52f), Color.white);
            }
            CasualUI.Apply(transform);
            RefreshStance();
            RefreshAutomation();
        }

        private static void SetStatLabel(TextMeshProUGUI label, Vector2 min, Vector2 max, Color color)
        {
            if (label == null) return;
            label.rectTransform.anchorMin = min; label.rectTransform.anchorMax = max;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = color;
        }

        private void Update()
        {
            _stanceRefreshTimer -= Time.unscaledDeltaTime;
            if (_stanceRefreshTimer > 0f) return;
            _stanceRefreshTimer = 0.1f;
            RefreshStance();
            RefreshAutomation();
        }

        private void EnsureAutomationControls()
        {
            if (_automationButton != null || _purchaseModeBtn == null || _atkCostText == null) return;
            var control = new GameObject("AutoTraining", typeof(RectTransform), typeof(Image), typeof(Button));
            control.layer = gameObject.layer;
            control.transform.SetParent(transform, false);
            var rect = control.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(12, 8);
            rect.sizeDelta = new Vector2(380, 62);
            var image = control.GetComponent<Image>();
            var template = _purchaseModeBtn.GetComponent<Image>();
            image.sprite = template.sprite;
            image.type = template.type;
            image.color = new Color(0.25f, 0.4f, 0.5f);
            _automationButton = control.GetComponent<Button>();
            _automationButton.targetGraphic = image;
            _automationButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _automationButton.onClick.AddListener(CycleTrainingAutomation);
            _automationLabel = CreateStanceLabel("Label", rect, Vector2.zero, Vector2.one);
            _automationLabel.alignment = TextAlignmentOptions.Center;
            _automationLabel.fontSizeMin = 16;
            _automationLabel.fontSizeMax = 23;
            var hint = transform.Find("PurchaseHint");
            if (hint != null)
            {
                _automationHint = hint.GetComponent<TextMeshProUGUI>();
                if (_automationHint != null)
                {
                    _automationHint.rectTransform.anchoredPosition = new Vector2(410, 6);
                    _automationHint.rectTransform.sizeDelta = new Vector2(290, 66);
                    _automationHint.fontSizeMin = 14;
                    _automationHint.fontSizeMax = 20;
                }
            }
        }

        private void CycleTrainingAutomation()
        {
            var stats = StatManager.Instance;
            if (stats == null) return;
            var stage = BerserkIdle.Combat.StageManager.Instance;
            var next = stage != null && stage.CurrentStage >= TrainingAutomation.UnlockStage
                ? (TrainingAutomationMode)(((int)stats.AutomationMode + 1) % 4) : TrainingAutomationMode.Off;
            if (stats.SetTrainingAutomation(next)) SaveSystem.Instance.SaveGame();
            RefreshAutomation();
        }

        private void RefreshAutomation()
        {
            if (_automationButton == null || _subscribedStats == null) return;
            var stage = BerserkIdle.Combat.StageManager.Instance;
            bool unlocked = stage != null && stage.CurrentStage >= TrainingAutomation.UnlockStage;
            var mode = _subscribedStats.AutomationMode;
            _automationButton.interactable = unlocked || mode != TrainingAutomationMode.Off;
            _automationLabel.text = !unlocked ? $"AUTO TRAINING\nUNLOCKS AT STAGE {TrainingAutomation.UnlockStage}"
                : "AUTO TRAINING: " + TrainingAutomation.Name(mode);
            CasualUI.SetButtonTone(_automationButton, !unlocked ? ButtonTone.Disabled
                : mode == TrainingAutomationMode.Off ? ButtonTone.Standard : ButtonTone.Success);
            if (_automationHint != null) _automationHint.text = !unlocked ? "Manual training:\nx1 / x10 / Max"
                : mode == TrainingAutomationMode.Off ? "Tap Auto to cycle modes.\nManual: x1 / x10 / Max"
                : "1 level / 2s while farming\nKeeps 100 gold in reserve";
        }

        private void EnsureCombatStanceControls()
        {
            if (_stanceButtons[0] != null || _atkUpgradeBtn == null || _atkCostText == null) return;
            // Retain the existing upgrade rows and reserve one row for build choices.
            Button[] upgrades = { _atkUpgradeBtn, _hpUpgradeBtn, _critUpgradeBtn };
            for (int i = 0; i < upgrades.Length; i++)
            {
                if (upgrades[i] == null) continue;
                var row = upgrades[i].transform.parent as RectTransform;
                if (row == null) continue;
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -5f - i * 135f);
                row.sizeDelta = new Vector2(row.sizeDelta.x, 120f);
            }

            for (int i = 0; i < _stanceButtons.Length; i++)
            {
                CombatStance stance = (CombatStance)i;
                var buttonObject = new GameObject("CombatStance_" + stance, typeof(RectTransform), typeof(Image), typeof(Button));
                buttonObject.layer = gameObject.layer;
                buttonObject.transform.SetParent(transform, false);
                var rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(i / 4f, 1f);
                rect.anchorMax = new Vector2((i + 1) / 4f, 1f);
                rect.offsetMin = new Vector2(6f, -450f);
                rect.offsetMax = new Vector2(-6f, -398f);
                Image image = buttonObject.GetComponent<Image>();
                Image template = _atkUpgradeBtn.GetComponent<Image>();
                image.sprite = template != null ? template.sprite : null;
                image.type = Image.Type.Sliced;
                var button = buttonObject.GetComponent<Button>();
                button.targetGraphic = image;
                ColorBlock colors = _atkUpgradeBtn.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SelectCombatStance(stance));
                _stanceButtons[i] = button;
                _stanceLabels[i] = CreateStanceLabel("Label", buttonObject.transform, Vector2.zero, Vector2.one);
                _stanceLabels[i].alignment = TextAlignmentOptions.Center;
                _stanceLabels[i].fontSizeMax = 23f;
                _stanceLabels[i].text = CombatStances.Get(stance).Name;
            }
            _stanceDescription = CreateStanceLabel("CombatStanceDescription", transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            RectTransform descriptionRect = _stanceDescription.rectTransform;
            descriptionRect.pivot = new Vector2(0f, 1f);
            descriptionRect.offsetMin = new Vector2(8f, -506f);
            descriptionRect.offsetMax = new Vector2(-8f, -454f);
            _stanceDescription.fontSizeMax = 23f;
        }

        private void EnsureSkillTrainingControl()
        {
            if (_skillTrainingButton != null || _purchaseModeBtn == null || _stanceDescription == null) return;
            _stanceDescription.rectTransform.anchorMax = Vector2.one;
            _stanceDescription.rectTransform.offsetMax = new Vector2(-248, -454);
            var control = new GameObject("SkillTraining", typeof(RectTransform), typeof(Image), typeof(Button));
            control.layer = gameObject.layer;
            control.transform.SetParent(transform, false);
            var rect = (RectTransform)control.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-6, -454);
            rect.sizeDelta = new Vector2(230, 52);
            var image = control.GetComponent<Image>();
            var template = _purchaseModeBtn.GetComponent<Image>();
            image.sprite = template.sprite;
            image.type = template.type;
            image.color = new Color(0.35f, 0.30f, 0.55f);
            _skillTrainingButton = control.GetComponent<Button>();
            _skillTrainingButton.targetGraphic = image;
            _skillTrainingButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _skillTrainingButton.onClick.AddListener(ShowSkillTraining);
            var label = CreateStanceLabel("Label", rect, Vector2.zero, Vector2.one);
            label.fontSizeMax = 23;
            label.alignment = TextAlignmentOptions.Center;
            label.text = "SKILL TRAINING";
        }

        public void ShowSkillTraining()
        {
            if (!isActiveAndEnabled) return;
            if (_skillTrainingPopup == null)
            {
                var popup = new GameObject("SkillTrainingPopup", typeof(RectTransform));
                popup.layer = gameObject.layer;
                popup.SetActive(false);
                popup.transform.SetParent(GetComponentInParent<Canvas>().rootCanvas.transform, false);
                var rect = (RectTransform)popup.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                _skillTrainingPopup = popup.AddComponent<SkillTrainingUI>();
                _skillTrainingPopup.Build(_atkCostText.font, _purchaseModeBtn.GetComponent<Image>().sprite);
            }
            _skillTrainingPopup.Show();
        }

        private TextMeshProUGUI CreateStanceLabel(string labelName, Transform parent, Vector2 min, Vector2 max)
        {
            var labelObject = new GameObject(labelName, typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.layer = gameObject.layer;
            labelObject.transform.SetParent(parent, false);
            TextMeshProUGUI text = labelObject.GetComponent<TextMeshProUGUI>();
            text.rectTransform.anchorMin = min;
            text.rectTransform.anchorMax = max;
            text.rectTransform.offsetMin = new Vector2(8f, 3f);
            text.rectTransform.offsetMax = new Vector2(-8f, -3f);
            text.font = _atkCostText.font;
            text.color = Color.white;
            text.fontSizeMin = 18f;
            text.fontSizeMax = 25f;
            text.enableAutoSizing = true;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }

        private void RefreshStance()
        {
            var stats = _subscribedStats;
            if (stats == null || _stanceButtons[0] == null) return;
            CombatStanceProfile profile = CombatStances.Get(stats.SelectedStance);
            bool ready = stats.StanceSwitchRemaining <= 0f;
            for (int i = 0; i < _stanceButtons.Length; i++)
            {
                bool selected = i == (int)stats.SelectedStance;
                _stanceButtons[i].interactable = ready && !selected;
                var image = _stanceButtons[i].GetComponent<Image>();
                if (CombatPresentation.Current != null)
                {
                    image.sprite = selected ? CombatPresentation.Current.goldButton : CombatPresentation.Current.secondaryButton;
                    image.color = Color.white;
                }
                else image.color = selected ? new Color(0.42f, 0.32f, 0.12f) : new Color(0.23f, 0.3f, 0.42f);
                _stanceLabels[i].color = selected && CombatPresentation.Current != null ? CasualUI.Navy
                    : selected ? new Color(1f, 0.85f, 0.35f) : ready ? Color.white : CasualUI.Muted;
            }
            _stanceDescription.text = "STANCE: " + profile.Description
                + (ready ? "" : $" · Switch in {stats.StanceSwitchRemaining:F1}s");
        }

        public bool SelectCombatStance(CombatStance stance)
        {
            var stats = StatManager.Instance;
            bool changed = stats != null && stats.TrySetCombatStance(stance);
            if (changed) SaveSystem.Instance.SaveGame();
            RefreshStance();
            return changed;
        }

        public void CycleCombatStance()
        {
            var stats = StatManager.Instance;
            if (stats == null) return;
            var next = (CombatStance)(((int)stats.SelectedStance + 1) % 4);
            SelectCombatStance(next);
        }

        private void OnDestroy()
        {
            if (_skillTrainingPopup != null) Destroy(_skillTrainingPopup.gameObject);
            if (_subscribedStats != null)
            {
                _subscribedStats.OnStatsRecalculated -= RefreshUI;
                _subscribedStats.OnCurrenciesChanged -= RefreshUI;
            }
        }

        private void OnEnable()
        {
            RefreshUI();
        }

        private void OnDisable()
        {
            if (_skillTrainingPopup != null) _skillTrainingPopup.Close();
        }

        public void RefreshUI()
        {
            var sm = StatManager.Instance;
            if (sm == null) return;

            // 1. ATK
            if (_atkLevelText != null) _atkLevelText.text = $"Lv.{sm.AtkLevel}";
            if (_atkValueText != null) _atkValueText.text = $"ATK: {BigNumberFormatter.Format(sm.TotalAtk)}";
            RefreshPurchase(sm, TrainingStat.Attack, _atkCostText, _atkUpgradeBtn);

            // 2. HP
            if (_hpLevelText != null) _hpLevelText.text = $"Lv.{sm.HpLevel}";
            if (_hpValueText != null) _hpValueText.text = $"HP: {BigNumberFormatter.Format(sm.TotalHp)}";
            RefreshPurchase(sm, TrainingStat.Health, _hpCostText, _hpUpgradeBtn);

            // 3. Crit Rate
            if (_critLevelText != null) _critLevelText.text = $"Lv.{sm.CritRateLevel}";
            if (_critValueText != null) _critValueText.text = $"CRIT: {(sm.TotalCritRate * 100f):F1}%";
            RefreshPurchase(sm, TrainingStat.CritRate, _critCostText, _critUpgradeBtn);
            if (_purchaseModeText != null)
                _purchaseModeText.text = _requestedCount == int.MaxValue ? "BUY: MAX" : $"BUY: x{_requestedCount}";
            RefreshStance();
            RefreshAutomation();
        }

        private void RefreshPurchase(StatManager sm, TrainingStat stat, TextMeshProUGUI text, Button button)
        {
            UpgradeQuote quote = sm.GetUpgradeQuote(stat, _requestedCount);
            bool capped = stat == TrainingStat.CritRate && sm.TotalCritRate >= 0.95f;
            if (button != null) button.interactable = quote.Count > 0 && !capped;
            if (text == null) return;
            if (capped)
            {
                text.text = "MAX LEVEL";
                return;
            }
            BigDouble cost = quote.Count > 0 ? quote.Cost : sm.GetUpgradeCost(stat);
            int count = Math.Max(1, quote.Count);
            text.text = $"+{count} LV\n{BigNumberFormatter.Format(cost)} GOLD";
        }

        public void CyclePurchaseMode()
        {
            _requestedCount = _requestedCount == 1 ? 10 : _requestedCount == 10 ? int.MaxValue : 1;
            RefreshUI();
        }

        private void OnAtkUpgradeClicked()
        {
            if (StatManager.Instance != null)
            {
                if (StatManager.Instance.PurchaseUpgrades(TrainingStat.Attack, _requestedCount) > 0)
                {
                    SaveSystem.Instance.SaveGame();
                    BattleFeedbackUI.Show("ATTACK TRAINED");
                }
            }
        }

        private void OnHpUpgradeClicked()
        {
            if (StatManager.Instance != null)
            {
                if (StatManager.Instance.PurchaseUpgrades(TrainingStat.Health, _requestedCount) > 0)
                {
                    SaveSystem.Instance.SaveGame();
                    BattleFeedbackUI.Show("HEALTH TRAINED", false);
                }
            }
        }

        private void OnCritUpgradeClicked()
        {
            if (StatManager.Instance != null)
            {
                if (StatManager.Instance.PurchaseUpgrades(TrainingStat.CritRate, _requestedCount) > 0)
                {
                    SaveSystem.Instance.SaveGame();
                    BattleFeedbackUI.Show("CRITICAL CHANCE UP");
                }
            }
        }
    }
}
