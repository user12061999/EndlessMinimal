using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public class SkillTrainingUI : MonoBehaviour
    {
        private StatManager _stats;
        private SkillManager _skills;
        private StageManager _stage;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private TextMeshProUGUI _gold, _hint;
        private readonly TextMeshProUGUI[] _titles = new TextMeshProUGUI[SkillManager.MaxSkillSlots];
        private readonly TextMeshProUGUI[] _details = new TextMeshProUGUI[SkillManager.MaxSkillSlots];
        private readonly Button[] _upgrade = new Button[SkillManager.MaxSkillSlots];
        private readonly Button[] _autoCast = new Button[SkillManager.MaxSkillSlots];
        public bool IsOpen => gameObject.activeSelf;
        public Button UpgradeButton(int slot) => slot >= 0 && slot < _upgrade.Length ? _upgrade[slot] : null;
        public Button AutoCastButton(int slot) => slot >= 0 && slot < _autoCast.Length ? _autoCast[slot] : null;

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_hint != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            var backdrop = Area("Backdrop", transform, 0, 0, 1, 1).gameObject.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.78f);
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = backdrop;
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(Close);
            var panel = Area("Card", transform, 0.055f, 0.07f, 0.945f, 0.93f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(panelImage);
            var title = Label("Heading", panel, 0.035f, 0.95f, 0.5f, 0.99f, 30);
            title.text = "SKILL TRAINING";
            title.color = new Color(1f, 0.85f, 0.4f);
            _gold = Label("Gold", panel, 0.49f, 0.95f, 0.78f, 0.99f, 23);
            _gold.alignment = TextAlignmentOptions.MidlineRight;
            Button("Close", panel, 0.81f, 0.95f, 0.97f, 0.99f, "CLOSE").onClick.AddListener(Close);
            Label("Introduction", panel, 0.035f, 0.90f, 0.97f, 0.947f, 23).text =
                "Train Lv.1 to 10 (+10% base damage/level). Choose Auto or manual casting for each skill.";
            for (int i = 0; i < SkillManager.MaxSkillSlots; i++)
            {
                int slot = i;
                float top = 0.89f - i * 0.132f;
                var row = Area("Skill_" + i, panel, 0.03f, top - 0.122f, 0.97f, top);
                row.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.20f, 0.28f);
                _titles[i] = Label("Name", row, 0.025f, 0.70f, 0.71f, 0.98f, 27);
                _titles[i].enableWordWrapping = false;
                _details[i] = Label("Preview", row, 0.025f, 0.04f, 0.71f, 0.69f, 23);
                _autoCast[i] = Button("SkillAutoCast", row, 0.735f, 0.65f, 0.975f, 0.96f, "AUTO: ON");
                _autoCast[i].onClick.AddListener(() => ToggleSkillAutoCast(slot));
                _upgrade[i] = Button("Upgrade", row, 0.735f, 0.05f, 0.975f, 0.59f, "UPGRADE");
                _upgrade[i].GetComponent<Image>().color = new Color(0.23f, 0.58f, 0.38f);
                _upgrade[i].onClick.AddListener(() => Upgrade(slot));
            }
            _hint = Label("Hint", panel, 0.035f, 0.015f, 0.97f, 0.10f, 22);
            CasualUI.Apply(transform);
        }

        public void Show()
        {
            _stats = StatManager.Instance;
            _skills = SkillManager.Instance;
            _stage = StageManager.Instance;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
            UIPanelMotion.Reveal(gameObject, true);
        }

        public void Close() => gameObject.SetActive(false);

        private void OnEnable()
        {
            if (_stats == null) return;
            _stats.OnCurrenciesChanged += Refresh;
            _stats.OnSkillTrainingChanged += Refresh;
            if (_skills != null)
            {
                _skills.OnSkillAutoCastChanged += Refresh;
                _skills.OnAutoCastChanged += GlobalAutoChanged;
            }
            if (_stage != null) _stage.OnStageChanged += StageChanged;
        }

        private void OnDisable()
        {
            if (_stats == null) return;
            _stats.OnCurrenciesChanged -= Refresh;
            _stats.OnSkillTrainingChanged -= Refresh;
            if (_skills != null)
            {
                _skills.OnSkillAutoCastChanged -= Refresh;
                _skills.OnAutoCastChanged -= GlobalAutoChanged;
            }
            if (_stage != null) _stage.OnStageChanged -= StageChanged;
        }

        private void StageChanged(int stage) => Refresh();
        private void GlobalAutoChanged(bool enabled) => Refresh();

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Refresh()
        {
            if (_stats == null || _gold == null) return;
            _gold.text = "GOLD: " + BigNumberFormatter.Format(_stats.Gold);
            _hint.text = "AUTO uses selected skills; MANUAL ONLY reserves them for taps.\n"
                + "Keep both stun skills manual to practice Perfect Dodge. Global Auto: " + (_skills != null && _skills.AutoCast ? "ON." : "OFF.")
                + "\nTraining keeps cooldowns and active effects; Blood Rush gains 0.5s/level.";
            for (int i = 0; i < _upgrade.Length; i++)
            {
                var skill = _skills != null && i < _skills.EquippedSkills.Count ? _skills.EquippedSkills[i] : null;
                if (skill == null || !SkillTraining.IsValid(skill.skillType))
                {
                    _titles[i].text = "EMPTY SKILL SLOT";
                    _details[i].text = "No skill assigned.";
                    _upgrade[i].interactable = false;
                    _upgrade[i].GetComponentInChildren<TextMeshProUGUI>().text = "UNAVAILABLE";
                    _autoCast[i].interactable = false;
                    _autoCast[i].GetComponentInChildren<TextMeshProUGUI>().text = "UNAVAILABLE";
                    CasualUI.SetButtonTone(_autoCast[i], ButtonTone.Disabled);
                    continue;
                }
                int level = _stats.GetSkillLevel(skill.skillType);
                bool maximum = level >= SkillTraining.MaxLevel;
                bool unlocked = _skills.IsSkillUnlocked(i);
                bool automatic = _skills.IsSkillAutoCastEnabled(i);
                _autoCast[i].interactable = unlocked;
                _autoCast[i].GetComponentInChildren<TextMeshProUGUI>().text = !unlocked ? "LOCKED" : automatic ? "AUTO: ON" : "MANUAL ONLY";
                CasualUI.SetButtonTone(_autoCast[i], !unlocked ? ButtonTone.Disabled : automatic ? ButtonTone.Success : ButtonTone.Standard);
                double damage = skill.damageMultiplier * SkillTraining.DamageMultiplier(level);
                double nextDamage = skill.damageMultiplier * SkillTraining.DamageMultiplier(level + 1);
                _titles[i].text = skill.skillName.ToUpperInvariant() + $" · Lv.{level}/{SkillTraining.MaxLevel}";
                _titles[i].color = unlocked ? skill.skillThemeColor : new Color(0.65f, 0.68f, 0.75f);
                _details[i].text = $"Damage: x{damage:F2}" + (maximum ? " ATK" : $" -> x{nextDamage:F2} ATK")
                    + $"\nCooldown: {skill.cooldown:F1}s";
                if (skill.skillType == SkillType.BloodRush)
                    _details[i].text += $" · Speed: {skill.bloodRushDuration + SkillTraining.RushDurationBonus(level):F1}s"
                        + (maximum ? "" : $" -> {skill.bloodRushDuration + SkillTraining.RushDurationBonus(level + 1):F1}s");
                else if (skill.skillType == SkillType.ThunderStrike || skill.skillType == SkillType.BerserkRoar)
                    _details[i].text += $" · Stun: {skill.stunDuration:F1}s";
                else _details[i].text += $" · Area: {skill.aoeRadius:F1}";
                _upgrade[i].interactable = unlocked && _stats.CanUpgradeSkill(skill);
                _upgrade[i].GetComponentInChildren<TextMeshProUGUI>().text = !unlocked ? $"UNLOCKS\nSTAGE {Mathf.Max(1, skill.unlockStage)}"
                    : maximum ? "MAX LEVEL\nLv.10"
                    : (_upgrade[i].interactable ? "UPGRADE +1" : "NEED GOLD") + "\n" + BigNumberFormatter.Format(_stats.GetSkillUpgradeCost(skill.skillType)) + " GOLD";
            }
        }

        private void Upgrade(int slot)
        {
            var skill = _skills != null && slot >= 0 && slot < _skills.EquippedSkills.Count ? _skills.EquippedSkills[slot] : null;
            if (_stats != null && _stats.TryUpgradeSkill(skill)) SaveSystem.Instance.SaveGame();
            Refresh();
        }

        private void ToggleSkillAutoCast(int slot)
        {
            if (_skills != null && _skills.SetSkillAutoCastEnabled(slot, !_skills.IsSkillAutoCastEnabled(slot)))
                SaveSystem.Instance.SaveGame();
        }

        private RectTransform Area(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TextMeshProUGUI Label(string name, Transform parent, float left, float bottom, float right, float top, float size)
        {
            var text = Area(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = 16;
            text.enableAutoSizing = true;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }

        private Button Button(string name, Transform parent, float left, float bottom, float right, float top, string caption)
        {
            var rect = Area(name, parent, left, bottom, right, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.24f, 0.4f, 0.65f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var text = Label("Label", rect, 0.03f, 0.05f, 0.97f, 0.95f, 23);
            text.alignment = TextAlignmentOptions.Center;
            text.text = caption;
            return button;
        }
    }
}
