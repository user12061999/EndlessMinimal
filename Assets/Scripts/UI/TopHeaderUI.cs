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

        public void RefreshCurrencies()
        {
            if (StatManager.Instance == null) return;

            if (_goldText != null)
            {
                _goldText.text = $"GOLD: {BigNumberFormatter.Format(StatManager.Instance.Gold)}";
            }

            if (_diamondsText != null)
            {
                _diamondsText.text = $"DIAMONDS: {StatManager.Instance.Diamonds:N0}";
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
