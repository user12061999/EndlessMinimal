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

        public int RequestedCount => _requestedCount;

        private void Start()
        {
            EnsureCombatStanceControls();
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
        }

        private void Update()
        {
            _stanceRefreshTimer -= Time.unscaledDeltaTime;
            if (_stanceRefreshTimer > 0f) return;
            _stanceRefreshTimer = 0.1f;
            RefreshStance();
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
                rect.offsetMin = new Vector2(6f, -460f);
                rect.offsetMax = new Vector2(-6f, -408f);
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
            descriptionRect.offsetMin = new Vector2(8f, -516f);
            descriptionRect.offsetMax = new Vector2(-8f, -464f);
            _stanceDescription.fontSizeMax = 23f;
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
                _stanceButtons[i].GetComponent<Image>().color = selected ? new Color(0.42f, 0.32f, 0.12f) : new Color(0.23f, 0.3f, 0.42f);
                _stanceLabels[i].color = selected ? new Color(1f, 0.85f, 0.35f) : ready ? Color.white : new Color(0.65f, 0.65f, 0.65f);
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
                StatManager.Instance.PurchaseUpgrades(TrainingStat.Attack, _requestedCount);
            }
        }

        private void OnHpUpgradeClicked()
        {
            if (StatManager.Instance != null)
            {
                StatManager.Instance.PurchaseUpgrades(TrainingStat.Health, _requestedCount);
            }
        }

        private void OnCritUpgradeClicked()
        {
            if (StatManager.Instance != null)
            {
                StatManager.Instance.PurchaseUpgrades(TrainingStat.CritRate, _requestedCount);
            }
        }
    }
}
