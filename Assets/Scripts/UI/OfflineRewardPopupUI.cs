using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Core;
using BerserkIdle.Save;

namespace BerserkIdle.UI
{
    public class OfflineRewardPopupUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private TextMeshProUGUI _durationText;
        [SerializeField] private TextMeshProUGUI _goldRewardText;
        [SerializeField] private Button _claimBtn;
        [SerializeField] private Button _backdropBtn;
        private SaveSystem _save;

        private void Awake()
        {
            SetupListeners();
            if (_panel != null)
            {
                var card = _panel.transform.Find("Card");
                if (card != null) CasualUI.ModalSurface(card.GetComponent<Image>());
                _panel.SetActive(false);
            }
            // The dialog may hide its own GameObject, so subscribe before Start can be skipped.
            _save = SaveSystem.Instance;
            _save.OnOfflineRewardGranted += ShowPopup;
            if (_save.PendingOfflineGold > 0) ShowPopup(_save.PendingOfflineDuration, _save.PendingOfflineGold);
        }

        private void SetupListeners()
        {
            if (_claimBtn != null)
            {
                _claimBtn.onClick.RemoveAllListeners();
                _claimBtn.onClick.AddListener(ClosePopup);
            }
            if (_backdropBtn != null)
            {
                _backdropBtn.onClick.RemoveAllListeners();
                _backdropBtn.onClick.AddListener(ClosePopup);
            }
            else if (_panel != null)
            {
                var btn = _panel.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(ClosePopup);
                }
            }
        }

        private void Start()
        {
            SetupListeners();
        }

        private void OnDestroy()
        {
            if (_save != null)
            {
                _save.OnOfflineRewardGranted -= ShowPopup;
            }
        }

        public void ShowPopup(TimeSpan offlineDuration, BigDouble goldEarned)
        {
            if (_panel == null) return;

            SetupListeners();
            _panel.transform.SetAsLastSibling();

            string durationStr;
            if (offlineDuration.TotalHours >= 1)
            {
                durationStr = $"{(int)offlineDuration.TotalHours}h {offlineDuration.Minutes}m";
            }
            else
            {
                durationStr = $"{offlineDuration.Minutes}m {offlineDuration.Seconds}s";
            }

            if (_durationText != null)
            {
                _durationText.text = $"Time rewarded: {durationStr} · max 12h\n60% of estimated farm gold; based on your build.";
            }

            if (_goldRewardText != null)
            {
                _goldRewardText.text = $"+{BigNumberFormatter.Format(goldEarned)} Gold";
            }

            _panel.SetActive(true);
            UIPanelMotion.Reveal(_panel, true);
        }

        public void ClosePopup()
        {
            if (_save != null) _save.AcknowledgeOfflineReward();
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }
    }
}
