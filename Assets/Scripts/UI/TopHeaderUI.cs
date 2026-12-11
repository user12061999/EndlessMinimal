using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Core;
using BerserkIdle.Stats;
using BerserkIdle.Combat;

namespace BerserkIdle.UI
{
    /// <summary>
    /// Displays Top Header currencies (Gold, Diamonds), Hero Rage Bar, and Stage title.
    /// </summary>
    public class TopHeaderUI : MonoBehaviour
    {
        [Header("Currencies")]
        [SerializeField] private TextMeshProUGUI _goldText;
        [SerializeField] private TextMeshProUGUI _diamondsText;
        [SerializeField] private TextMeshProUGUI _stageText;

        [Header("Rage / Berserk Bar")]
        [SerializeField] private Slider _rageSlider;
        [SerializeField] private Image _rageFillImage;
        [SerializeField] private TextMeshProUGUI _rageText;
        [SerializeField] private Color _normalRageColor = new Color(1f, 0.5f, 0.1f);
        [SerializeField] private Color _berserkRageColor = new Color(1f, 0.15f, 0.2f);

        private HeroController _hero;
        private StatManager _subscribedStats;
        private HeroCombat _combat;
        private float _combatLineRefreshTimer;

        private void Start()
        {
            _hero = FindObjectOfType<HeroController>();
            _combat = _hero != null ? _hero.GetComponent<HeroCombat>() : null;
            if (_combat != null) _combat.OnComboChanged += RefreshCombatLine;
            if (_rageText != null)
            {
                _rageText.enableAutoSizing = true;
                _rageText.fontSizeMin = 18;
                _rageText.fontSizeMax = 30;
                _rageText.enableWordWrapping = false;
            }

            _subscribedStats = StatManager.Instance;
            if (_subscribedStats != null)
            {
                _subscribedStats.OnCurrenciesChanged += RefreshCurrencies;
                RefreshCurrencies();
            }

            if (_hero != null)
            {
                _hero.OnRageChanged += UpdateRage;
                _hero.OnBerserkStateChanged += HandleBerserkState;
                UpdateRage(_hero.RagePercent);
                HandleBerserkState(_hero.IsBerserk);
            }

            int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
            SetStageText(ExpeditionRegions.StageTitle(stage));
            PolishHeader();
        }

        private void PolishHeader()
        {
            var theme = CombatPresentation.Current;
            if (theme == null) return;
            CasualUI.Apply(transform);
            AddCurrencyPill(_goldText, theme.goldIcon, new Vector2(0.06f, 0.57f), new Vector2(0.49f, 0.76f));
            AddCurrencyPill(_diamondsText, theme.diamondIcon, new Vector2(0.51f, 0.57f), new Vector2(0.94f, 0.76f));
            foreach (var slider in GetComponentsInChildren<Slider>(true))
            {
                var baseImage = slider.GetComponent<Image>();
                if (baseImage != null) { baseImage.sprite = theme.barBackground; baseImage.type = Image.Type.Sliced; baseImage.color = CasualUI.Navy; baseImage.raycastTarget = false; }
                slider.interactable = false;
                slider.transition = Selectable.Transition.None;
                var background = slider.transform.Find("Background")?.GetComponent<Image>();
                if (background != null) { background.sprite = theme.barBackground; background.type = Image.Type.Sliced; background.color = CasualUI.Navy; }
                var fill = slider.fillRect != null ? slider.fillRect.GetComponent<Image>() : null;
                if (fill != null) { fill.sprite = theme.barFill; fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 3f; }
            }
        }

        private void AddCurrencyPill(TextMeshProUGUI label, Sprite icon, Vector2 min, Vector2 max)
        {
            if (label == null) return;
            var pill = new GameObject(label.name + "Pill", typeof(RectTransform), typeof(Image));
            pill.layer = gameObject.layer; pill.transform.SetParent(transform, false);
            pill.transform.SetAsFirstSibling();
            var rect = (RectTransform)pill.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            CasualUI.SurfaceImage(pill.GetComponent<Image>(), true);
            pill.GetComponent<Image>().raycastTarget = false;
            CasualUI.Icon(pill.transform, "CurrencyIcon", icon, new Vector2(0.035f, 0.1f), new Vector2(0.18f, 0.9f));
            label.transform.SetParent(pill.transform, false);
            label.rectTransform.anchorMin = new Vector2(0.21f, 0.1f); label.rectTransform.anchorMax = new Vector2(0.95f, 0.9f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true; label.fontSizeMin = 18; label.fontSizeMax = 27;
        }

        private void OnDestroy()
        {
            if (_combat != null) _combat.OnComboChanged -= RefreshCombatLine;
            if (_subscribedStats != null)
            {
                _subscribedStats.OnCurrenciesChanged -= RefreshCurrencies;
            }

            if (_hero != null)
            {
                _hero.OnRageChanged -= UpdateRage;
                _hero.OnBerserkStateChanged -= HandleBerserkState;
            }
        }

        private void Update()
        {
            if (_combat == null || _combat.CounterattackRemaining <= 0f) return;
            _combatLineRefreshTimer -= Time.deltaTime;
            if (_combatLineRefreshTimer > 0f) return;
            _combatLineRefreshTimer = 0.1f;
            RefreshCombatLine();
        }

        public void SetStageText(string stageTitle)
        {
            if (_stageText != null)
            {
                _stageText.enableAutoSizing = true;
                _stageText.fontSizeMin = 18;
                _stageText.fontSizeMax = 28;
                _stageText.enableWordWrapping = false;
                _stageText.raycastTarget = false;
                _stageText.text = stageTitle;
            }
        }

        public Button AddSettingsButton(Action onClick)
        {
            if (_stageText == null) return null;
            var stageRect = _stageText.rectTransform;
            stageRect.anchorMin = new Vector2(0.035f, 1f);
            stageRect.anchorMax = new Vector2(0.82f, 1f);
            stageRect.pivot = new Vector2(0.5f, 1f);
            stageRect.anchoredPosition = new Vector2(0f, -25f);
            stageRect.sizeDelta = new Vector2(0f, 40f);

            Transform existing = transform.Find("SettingsButton");
            var buttonObject = existing != null ? existing.gameObject
                : new GameObject("SettingsButton", typeof(RectTransform), typeof(Image));
            buttonObject.layer = gameObject.layer;
            if (buttonObject.transform.parent != transform) buttonObject.transform.SetParent(transform, false);
            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0.84f, 1f);
            rect.anchorMax = new Vector2(0.98f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -10f);
            rect.sizeDelta = new Vector2(0f, 50f);

            var image = buttonObject.GetComponent<Image>();
            var theme = CombatPresentation.Current;
            if (theme != null)
            {
                image.sprite = theme.button;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 3f;
            }
            var button = buttonObject.GetComponent<Button>() ?? buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.RemoveAllListeners();
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var labelObject = buttonObject.transform.Find("Label") != null
                ? buttonObject.transform.Find("Label").gameObject
                : new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.layer = gameObject.layer;
            if (labelObject.transform.parent != buttonObject.transform) labelObject.transform.SetParent(buttonObject.transform, false);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 2f);
            label.rectTransform.offsetMax = new Vector2(-4f, -2f);
            label.font = _stageText.font;
            label.fontSize = 18f;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 18f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = "AUDIO";
            CasualUI.StyleButton(button);
            return button;
        }

        public void RefreshCurrencies()
        {
            if (StatManager.Instance == null) return;

            if (_goldText != null)
            {
                _goldText.text = BigNumberFormatter.Format(StatManager.Instance.Gold);
            }

            if (_diamondsText != null)
            {
                _diamondsText.text = $"{StatManager.Instance.Diamonds:N0}";
            }
        }

        private void UpdateRage(float percent)
        {
            if (_rageSlider != null)
            {
                _rageSlider.value = percent;
            }

            RefreshCombatLine();
        }

        private void RefreshCombatLine()
        {
            if (_rageText == null || _hero == null) return;
            string rage = _hero.IsBerserk ? "BERSERK!" : $"RAGE {Mathf.RoundToInt(_hero.RagePercent * 100f)}%";
            string combo = _combat == null ? "" : _combat.ShowingFinisher ? "FINISHER!"
                : _combat.CounterattackRemaining > 0f ? (_combat.IsPerfectCounterattack ? "PERFECT " : "COUNTER ") + $"{_combat.CounterattackRemaining:F1}s"
                : $"COMBO {_combat.ComboHits}/{_combat.FinisherEvery}";
            _rageText.text = rage + "   ·   " + combo;
        }

        private void HandleBerserkState(bool isBerserk)
        {
            if (_rageFillImage != null)
            {
                _rageFillImage.color = isBerserk ? _berserkRageColor : _normalRageColor;
            }
            if (_hero != null)
            {
                UpdateRage(_hero.RagePercent);
            }
        }
    }
}
