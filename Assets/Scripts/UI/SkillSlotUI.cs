using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Skills;

namespace BerserkIdle.UI
{
    public class SkillSlotUI : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private Image _icon;
        [SerializeField] private Image _cooldownOverlay;
        [SerializeField] private TextMeshProUGUI _cooldownText;
        [SerializeField] private Button _button;
        [SerializeField] private TextMeshProUGUI _skillLabel;

        private int _slotIndex;
        private Action<int> _onClicked;
        private SkillDataSO _skill;
        private bool _locked;
        private float _cooldownCurrent;
        private float _cooldownMax;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(() => _onClicked?.Invoke(_slotIndex));
            }
        }

        public void Initialize(int slotIndex, Action<int> onClicked)
        {
            _slotIndex = slotIndex;
            _onClicked = onClicked;
        }

        public void SetSkill(SkillDataSO skill)
        {
            _skill = skill;
            _locked = false;
            _cooldownCurrent = 0;
            if (skill == null)
            {
                if (_icon != null) _icon.enabled = false;
                if (_cooldownOverlay != null) _cooldownOverlay.fillAmount = 0f;
                if (_cooldownText != null) _cooldownText.text = "";
                if (_button != null) _button.interactable = false;
                if (_skillLabel != null)
                {
                    _skillLabel.text = "EMPTY";
                    _skillLabel.enabled = true;
                }
                if (_button != null && _button.targetGraphic != null)
                    _button.targetGraphic.color = new Color(0.18f, 0.18f, 0.22f);
                return;
            }

            if (_icon != null)
            {
                _icon.sprite = skill.skillIcon;
                _icon.enabled = skill.skillIcon != null;
                _icon.color = skill.skillThemeColor;
            }

            if (_cooldownOverlay != null) _cooldownOverlay.fillAmount = 0f;
            if (_cooldownText != null) _cooldownText.text = "";
            if (_button != null) _button.interactable = true;
            if (_skillLabel != null)
            {
                _skillLabel.text = GetDisplayName(skill);
                _skillLabel.enabled = skill.skillIcon == null;
            }
            ApplyPresentationIcon();
            if (_button != null && _button.targetGraphic != null)
                _button.targetGraphic.color = Color.Lerp(new Color(0.08f, 0.1f, 0.15f), skill.skillThemeColor, 0.5f);
        }

        public void SetLocked(bool locked)
        {
            _locked = locked;
            if (_skillLabel != null)
            {
                _skillLabel.text = GetDisplayName(_skill) + (locked && _skill != null ? $"\nSTAGE {_skill.unlockStage}" : "");
                _skillLabel.enabled = _skill == null || _skill.skillIcon == null || locked;
                _skillLabel.color = locked ? new Color(0.65f, 0.68f, 0.75f) : Color.white;
            }
            if (_cooldownOverlay != null)
                _cooldownOverlay.fillAmount = locked ? 1f : _cooldownMax > 0 ? Mathf.Clamp01(_cooldownCurrent / _cooldownMax) : 0f;
            if (_button != null) _button.interactable = !locked && _skill != null && _cooldownCurrent <= 0;
            if (locked && _cooldownText != null) _cooldownText.text = "";
            ApplyPresentationIcon();
        }

        private void ApplyPresentationIcon()
        {
            var theme = CombatPresentation.Current;
            if (theme == null || _skill == null || _icon == null) return;
            int index = (int)_skill.skillType;
            if (index < 0 || index >= theme.skillIcons.Length) return;
            _icon.sprite = theme.skillIcons[index];
            _icon.enabled = true; _icon.preserveAspect = true; _icon.raycastTarget = false;
            _icon.color = _locked ? CasualUI.Muted : Color.Lerp(_skill.skillThemeColor, Color.white, 0.6f);
            _icon.rectTransform.anchorMin = new Vector2(0.24f, 0.4f);
            _icon.rectTransform.anchorMax = new Vector2(0.76f, 0.92f);
            _icon.rectTransform.offsetMin = _icon.rectTransform.offsetMax = Vector2.zero;
            if (_cooldownText != null)
            {
                _cooldownText.rectTransform.anchorMin = new Vector2(0.04f, 0.4f);
                _cooldownText.rectTransform.anchorMax = new Vector2(0.96f, 0.92f);
                _cooldownText.rectTransform.offsetMin = _cooldownText.rectTransform.offsetMax = Vector2.zero;
                _cooldownText.alignment = TextAlignmentOptions.Center;
                _cooldownText.enableAutoSizing = true;
                _cooldownText.fontSizeMin = 20;
                _cooldownText.fontSizeMax = 26;
                _cooldownText.raycastTarget = false;
            }
            if (_skillLabel != null)
            {
                _skillLabel.enabled = true;
                _skillLabel.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
                _skillLabel.rectTransform.anchorMax = new Vector2(0.97f, 0.37f);
                _skillLabel.rectTransform.offsetMin = _skillLabel.rectTransform.offsetMax = Vector2.zero;
                _skillLabel.enableAutoSizing = true; _skillLabel.fontSizeMin = 10; _skillLabel.fontSizeMax = 15;
            }
            if (_button != null)
            {
                var background = _button.GetComponent<Image>();
                background.sprite = theme.secondaryButton; background.type = Image.Type.Sliced;
                background.pixelsPerUnitMultiplier = 3f;
            }
        }

        public static string GetDisplayName(SkillDataSO skill)
        {
            if (skill == null) return "EMPTY";
            switch (skill.skillType)
            {
                case SkillType.Whirlwind: return "WHIRL\nWIND";
                case SkillType.ThunderStrike: return "THUNDER\nSTRIKE";
                case SkillType.GroundSlam: return "GROUND\nSLAM";
                case SkillType.BloodRush: return "BLOOD\nRUSH";
                case SkillType.BladeStorm: return "BLADE\nSTORM";
                default: return "BERSERK\nROAR";
            }
        }

        public void UpdateCooldown(float current, float max)
        {
            if (max <= 0f) return;
            _cooldownCurrent = current;
            _cooldownMax = max;

            float ratio = _locked ? 1f : Mathf.Clamp01(current / max);
            if (_cooldownOverlay != null)
            {
                _cooldownOverlay.fillAmount = ratio;
            }

            if (_cooldownText != null)
            {
                if (!_locked && current > 0.05f)
                {
                    _cooldownText.text = current.ToString("F1");
                }
                else
                {
                    _cooldownText.text = "";
                }
            }

            if (_button != null)
            {
                _button.interactable = !_locked && _skill != null && current <= 0f;
            }
        }
    }
}
