using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Skills;
using BerserkIdle.Combat;

namespace BerserkIdle.UI
{
    /// <summary>
    /// Displays the 6 skill buttons with radial cooldown fill and the Auto-Cast toggle switch.
    /// Positioned above the bottom navigation panel for easy mobile one-handed access.
    /// </summary>
    public class SkillBarUI : MonoBehaviour
    {
        [Header("Slots")]
        [SerializeField] private SkillSlotUI[] _slots = new SkillSlotUI[SkillManager.MaxSkillSlots];

        [Header("Auto Cast Switch")]
        [SerializeField] private Button _autoToggleBtn;
        [SerializeField] private Image _autoStatusBg;
        [SerializeField] private TextMeshProUGUI _autoStatusText;
        [SerializeField] private Color _autoOnColor = new Color(0.2f, 0.8f, 0.3f);
        [SerializeField] private Color _autoOffColor = new Color(0.4f, 0.4f, 0.4f);
        [SerializeField] private TextMeshProUGUI _castFeedbackText;
        private SkillManager _skills;
        private HeroController _hero;
        private float _feedbackTimer;
        private StageManager _stage;
        private int _unlockedMask;
        private bool _initialized;

        private void Start()
        {
            _skills = SkillManager.Instance;
            _hero = FindObjectOfType<HeroController>();
            var sm = _skills;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null)
                {
                    _slots[i].Initialize(i, OnSlotClicked);
                    if (sm != null && i < sm.EquippedSkills.Count)
                    {
                        _slots[i].SetSkill(sm.EquippedSkills[i]);
                    }
                }
            }

            if (_autoToggleBtn != null)
            {
                _autoToggleBtn.onClick.AddListener(OnAutoToggleClicked);
            }

            if (sm != null)
            {
                sm.OnSkillCooldownTick += HandleCooldownTick;
                sm.OnSkillCast += HandleSkillCast;
                sm.OnAutoCastChanged += UpdateAutoVisual;
                sm.OnSkillAutoCastChanged += RefreshSkillAutomation;
                UpdateAutoVisual(sm.AutoCast);
            }
            _stage = StageManager.Instance;
            if (_stage != null) _stage.OnStageChanged += RefreshUnlocks;
            RefreshUnlocks(_stage != null ? _stage.CurrentStage : 1);
            _initialized = true;
        }

        private void OnDestroy()
        {
            var sm = _skills;
            if (sm != null)
            {
                sm.OnSkillCooldownTick -= HandleCooldownTick;
                sm.OnSkillCast -= HandleSkillCast;
                sm.OnAutoCastChanged -= UpdateAutoVisual;
                sm.OnSkillAutoCastChanged -= RefreshSkillAutomation;
            }
            if (_stage != null) _stage.OnStageChanged -= RefreshUnlocks;
        }

        private void RefreshUnlocks(int stage)
        {
            if (_skills == null) return;
            int mask = 0;
            for (int i = 0; i < _slots.Length && i < _skills.EquippedSkills.Count; i++)
            {
                SkillDataSO skill = _skills.EquippedSkills[i];
                bool unlocked = _skills.IsSkillUnlocked(i);
                if (_slots[i] != null) _slots[i].SetLocked(skill != null && !unlocked);
                if (!unlocked) continue;
                mask |= 1 << i;
                if (_initialized && (_unlockedMask & (1 << i)) == 0 && _castFeedbackText != null)
                {
                    _castFeedbackText.text = "UNLOCKED: " + skill.skillName.ToUpperInvariant();
                    _feedbackTimer = 5f;
                }
            }
            _unlockedMask = mask;
            RefreshSkillAutomation();
            RefreshInterrupts();
        }

        private void RefreshSkillAutomation()
        {
            if (_skills == null) return;
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null) _slots[i].SetManualOnly(!_skills.IsSkillAutoCastEnabled(i));
            UpdateAutoVisual(_skills.AutoCast);
        }

        private void OnSlotClicked(int slotIndex)
        {
            if (_skills == null || slotIndex < 0 || slotIndex >= _skills.EquippedSkills.Count) return;
            SkillDataSO skill = _skills.EquippedSkills[slotIndex];
            if (skill == null) return;
            string message;
            if (!_skills.IsSkillUnlocked(slotIndex)) message = $"Unlocks at stage {skill.unlockStage}.";
            else if (_hero != null && _hero.IsDead) message = "Wait for the hero to respawn before using skills.";
            else if (_skills.GetCooldownRemaining(slotIndex) > 0)
                message = $"Cooldown: {_skills.GetCooldownRemaining(slotIndex):F1}s";
            else if (_skills.TryCastSkill(slotIndex))
                message = skill.skillName.ToUpperInvariant() + "!";
            else message = "Wait for a target in range or try again shortly.";
            if (_castFeedbackText != null) _castFeedbackText.text = message;
            _feedbackTimer = 2f;
        }

        private void Update()
        {
            RefreshInterrupts();
            if (_feedbackTimer <= 0) return;
            _feedbackTimer -= Time.unscaledDeltaTime;
            if (_feedbackTimer <= 0 && _castFeedbackText != null) _castFeedbackText.text = "";
        }

        public void RefreshInterrupts()
        {
            if (_skills == null) return;
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null) _slots[i].SetInterruptReady(_skills.CanInterruptBoss(i));
        }

        private void OnAutoToggleClicked()
        {
            if (_skills != null)
            {
                _skills.ToggleAutoCast();
                BerserkIdle.Save.SaveSystem.Instance.SaveGame();
            }
        }

        private void HandleCooldownTick(int slot, float current, float max)
        {
            if (slot >= 0 && slot < _slots.Length && _slots[slot] != null)
            {
                _slots[slot].UpdateCooldown(current, max);
            }
        }

        private void HandleSkillCast(int slot, SkillDataSO skill)
        {
            if (slot >= 0 && slot < _slots.Length && _slots[slot] != null)
            {
                _slots[slot].UpdateCooldown(skill.cooldown, skill.cooldown);
            }
            RefreshInterrupts();
        }

        private void UpdateAutoVisual(bool isAuto)
        {
            int unlocked = 0, automatic = 0;
            if (_skills != null)
                for (int i = 0; i < SkillManager.MaxSkillSlots; i++)
                    if (_skills.IsSkillUnlocked(i))
                    {
                        unlocked++;
                        if (_skills.IsSkillAutoCastEnabled(i)) automatic++;
                    }
            if (_autoToggleBtn != null)
                CasualUI.SetButtonTone(_autoToggleBtn, isAuto && automatic > 0 ? ButtonTone.Success : ButtonTone.Standard);
            if (_autoStatusBg != null)
            {
                _autoStatusBg.color = isAuto ? _autoOnColor : _autoOffColor;
            }

            if (_autoStatusText != null)
            {
                _autoStatusText.text = !isAuto ? "AUTO: OFF" : automatic == unlocked ? "AUTO: ON" : $"AUTO\n{automatic}/{unlocked}";
            }
        }
    }
}
