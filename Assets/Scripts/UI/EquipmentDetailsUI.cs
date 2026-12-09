using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    public class EquipmentDetailsUI : MonoBehaviour
    {
        private StatManager _stats;
        private string _itemId;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private Image _icon;
        private TextMeshProUGUI _title, _identity, _gold, _bonuses, _effects, _ownership, _comparison, _note;
        private TextMeshProUGUI _equipText, _enhanceText;
        private Button _equipBtn, _enhanceBtn, _closeBtn;
        private readonly Button[] _qualityButtons = new Button[WeaponQuality.Count];
        private readonly TextMeshProUGUI[] _qualityLabels = new TextMeshProUGUI[WeaponQuality.Count];

        public bool IsOpen => gameObject.activeSelf;
        public string SelectedItemId => _itemId;
        public Button QualityButton(Rarity rarity) => WeaponQuality.IsValid(rarity) ? _qualityButtons[(int)rarity] : null;

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            _font = font;
            _buttonSprite = buttonSprite;
            var backdropArea = Area("Backdrop", transform, 0, 0, 1, 1);
            var backdrop = backdropArea.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.78f);
            var backdropButton = backdropArea.gameObject.AddComponent<Button>();
            backdropButton.targetGraphic = backdrop;
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backdropButton.onClick.AddListener(Close);

            var panel = Area("Card", transform, 0.055f, 0.2f, 0.945f, 0.83f);
            var image = panel.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(image);
            var heading = Label("Heading", panel, 0.05f, 0.95f, 0.48f, 0.99f, 23);
            heading.text = "ITEM DETAILS";
            heading.color = new Color(1f, 0.85f, 0.4f);
            _gold = Label("Gold", panel, 0.45f, 0.95f, 0.77f, 0.99f, 20);
            _gold.alignment = TextAlignmentOptions.MidlineRight;
            _closeBtn = CreateButton("Close", panel, 0.8f, 0.95f, 0.95f, 0.99f, "CLOSE", out _);
            _closeBtn.onClick.AddListener(Close);
            _icon = Area("Icon", panel, 0.06f, 0.825f, 0.2f, 0.94f).gameObject.AddComponent<Image>();
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            _title = Label("ItemName", panel, 0.24f, 0.855f, 0.94f, 0.94f, 34);
            _identity = Label("Identity", panel, 0.24f, 0.805f, 0.94f, 0.855f, 23);
            for (int i = 0; i < WeaponQuality.Count; i++)
            {
                var quality = (Rarity)i;
                _qualityButtons[i] = CreateButton("Quality_" + quality, panel, 0.06f + i * 0.176f, 0.76f,
                    0.228f + i * 0.176f, 0.8f, quality.ToString().ToUpperInvariant(), out _qualityLabels[i]);
                _qualityLabels[i].fontSizeMax = 19;
                _qualityLabels[i].fontSizeMin = 12;
                _qualityButtons[i].onClick.AddListener(() => SelectQuality(quality));
            }
            _bonuses = Label("Bonuses", panel, 0.06f, 0.655f, 0.94f, 0.79f, 27);
            _effects = Label("Effects", panel, 0.06f, 0.535f, 0.94f, 0.65f, 22);
            _ownership = Label("Ownership", panel, 0.06f, 0.435f, 0.94f, 0.53f, 22);
            _comparison = Label("Comparison", panel, 0.06f, 0.235f, 0.94f, 0.425f, 25);
            _note = Label("EnhancementNote", panel, 0.06f, 0.15f, 0.94f, 0.225f, 20);
            _note.color = new Color(0.74f, 0.79f, 0.86f);
            _equipBtn = CreateButton("Equip", panel, 0.06f, 0.055f, 0.47f, 0.14f, "EQUIP", out _equipText);
            _equipBtn.onClick.AddListener(ToggleEquip);
            _enhanceBtn = CreateButton("Enhance", panel, 0.53f, 0.055f, 0.94f, 0.14f, "ENHANCE +1", out _enhanceText);
            _enhanceBtn.GetComponent<Image>().color = new Color(0.25f, 0.65f, 0.4f);
            _enhanceBtn.onClick.AddListener(Enhance);
            CasualUI.Apply(transform);
        }

        public void Show(string itemId)
        {
            _stats = StatManager.Instance;
            if (_stats.GetOwnedEquipment(itemId) == null) return;
            _itemId = itemId;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
            UIPanelMotion.Reveal(gameObject, true);
        }

        public void Close() => gameObject.SetActive(false);

        private void OnEnable()
        {
            if (_stats == null) return;
            _stats.OnStatsRecalculated += Refresh;
            _stats.OnCurrenciesChanged += Refresh;
        }

        private void OnDisable()
        {
            if (_stats == null) return;
            _stats.OnStatsRecalculated -= Refresh;
            _stats.OnCurrenciesChanged -= Refresh;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Refresh()
        {
            if (_stats == null || _title == null) return;
            var item = _stats.Database != null ? _stats.Database.GetItemById(_itemId) : null;
            if (item == null) { Close(); return; }
            bool owned = _stats.OwnedItems.TryGetValue(item.itemId, out int count) && count > 0;
            int level = _stats.GetItemEnhancementLevel(item.itemId);
            bool maximum = level >= EquipmentEnhancement.MaxLevel;
            double next = EquipmentEnhancement.StatMultiplier(level + 1);
            bool equipped = _stats.EquippedItems.TryGetValue(item.slot, out var current) && current != null && current.itemId == item.itemId;
            _title.text = item.itemName + $" +{level}";
            _title.color = EquipmentDataSO.GetRarityColor(item.rarity);
            string slot = item.slot == EquipmentSlot.Outfit ? "ARMOR" : item.slot.ToString().ToUpperInvariant();
            _identity.text = $"{item.rarity.ToString().ToUpperInvariant()} · {slot}" + (equipped ? " · EQUIPPED" : owned ? " · OWNED" : " · NOT OWNED");
            _icon.sprite = item.DisplaySprite;
            _icon.enabled = item.DisplaySprite != null;
            RefreshQualities(item);
            _gold.text = $"GOLD: {BigNumberFormatter.Format(_stats.Gold)}";
            string attack = BigNumberFormatter.Format(_stats.GetEquippedItemAttack(item));
            string health = BigNumberFormatter.Format(_stats.GetEquippedItemHealth(item));
            _bonuses.text = $"EQUIPPED BONUSES · +{level}/{EquipmentEnhancement.MaxLevel}"
                + $"\nATK  {attack}" + (maximum ? "" : $"  ->  {BigNumberFormatter.Format(item.equipAtkBonus * next)}")
                + $"\nHP    {health}" + (maximum ? "" : $"  ->  {BigNumberFormatter.Format(item.equipHpBonus * next)}");
            var effects = new List<string>();
            if (item.equipCritRateBonus > 0) effects.Add($"Crit rate +{item.equipCritRateBonus:P0}");
            if (item.rageGainBonus > 0) effects.Add($"Rage gain +{item.rageGainBonus:P0}");
            if (item.aoeRadiusBonus > 0) effects.Add($"Area radius +{item.aoeRadiusBonus:P0}");
            if (item.bossDamageBonus > 0) effects.Add($"Boss damage +{item.bossDamageBonus:P0}");
            if (item.damageReduction > 0) effects.Add($"Damage reduction +{item.damageReduction:P0}");
            if (item.lifeSteal > 0) effects.Add($"Life steal +{item.lifeSteal:P0}");
            _effects.text = "BUILD EFFECTS\n" + (effects.Count == 0 ? "None" : string.Join(" · ", effects));
            _ownership.text = $"OWNED x{count} · COLLECTION BONUSES (ALWAYS ACTIVE)"
                + $"\nATK +{BigNumberFormatter.Format(item.ownAtkBonus * count)}% · HP +{BigNumberFormatter.Format(item.ownHpBonus * count)}%";
            var preview = _stats.PreviewEquipment(item.itemId);
            _comparison.text = (equipped ? "CURRENT HERO TOTALS" : "HERO TOTALS IF EQUIPPED")
                + $"\nATK  {BigNumberFormatter.Format(_stats.TotalAtk)} -> {BigNumberFormatter.Format(preview.Attack)} ({Signed(preview.Attack - _stats.TotalAtk)})"
                + $"\nHP    {BigNumberFormatter.Format(_stats.TotalHp)} -> {BigNumberFormatter.Format(preview.Health)} ({Signed(preview.Health - _stats.TotalHp)})"
                + $"\nCRIT  {_stats.TotalCritRate:P0} -> {preview.CritRate:P0}";
            if (!owned) _comparison.text = "QUALITY NOT OWNED\nCollect this quality in Summon to equip or enhance it.\nEach quality has separate copies and enhancement levels.";
            _note.text = maximum ? "MAX ENHANCEMENT · Equipped ATK/HP are at 300% of base."
                : "NEXT LEVEL PREVIEW ABOVE · +10% of base equipped ATK/HP per level.\nCopies, collection bonuses and build effects stay unchanged.";
            _equipBtn.interactable = owned;
            _equipText.text = !owned ? "NOT OWNED" : equipped ? "UNEQUIP" : "EQUIP";
            _enhanceBtn.interactable = owned && _stats.CanEnhanceItem(item.itemId);
            _enhanceText.text = !owned ? "SUMMON TO UNLOCK" : maximum ? "MAX LEVEL +20"
                : (_enhanceBtn.interactable ? "ENHANCE +1" : "NEED GOLD") + $"\n{BigNumberFormatter.Format(_stats.GetItemEnhancementCost(item.itemId))} GOLD";
        }

        private void RefreshQualities(EquipmentDataSO item)
        {
            bool weapon = item.slot == EquipmentSlot.Weapon;
            var max = _bonuses.rectTransform.anchorMax;
            _bonuses.rectTransform.anchorMax = new Vector2(max.x, weapon ? 0.75f : 0.79f);
            for (int i = 0; i < _qualityButtons.Length; i++)
            {
                _qualityButtons[i].gameObject.SetActive(weapon);
                if (!weapon) continue;
                var quality = (Rarity)i;
                var variant = _stats.Database.GetWeaponQuality(item.FamilyId, quality);
                bool owned = variant != null && _stats.GetOwnedEquipment(variant.itemId) != null;
                bool selected = variant == item;
                _qualityButtons[i].interactable = variant != null && !selected;
                _qualityButtons[i].GetComponent<Image>().color = Color.Lerp(new Color(0.12f, 0.15f, 0.21f),
                    EquipmentDataSO.GetRarityColor(quality), selected ? 0.6f : 0.25f);
                _qualityLabels[i].text = quality.ToString().ToUpperInvariant() + (owned ? "" : "\nLOCKED");
                _qualityLabels[i].color = owned ? Color.white : new Color(0.7f, 0.73f, 0.8f);
            }
        }

        private void SelectQuality(Rarity rarity)
        {
            var item = _stats.Database.GetItemById(_itemId);
            var variant = item != null ? _stats.Database.GetWeaponQuality(item.FamilyId, rarity) : null;
            if (variant == null) return;
            _itemId = variant.itemId;
            Refresh();
        }

        private static string Signed(BigDouble value) => (value > 0 ? "+" : "") + BigNumberFormatter.Format(value);

        private void ToggleEquip()
        {
            var item = _stats.GetOwnedEquipment(_itemId);
            if (item == null) return;
            if (_stats.EquippedItems.TryGetValue(item.slot, out var equipped) && equipped != null && equipped.itemId == item.itemId)
                _stats.UnequipItem(item.slot);
            else _stats.EquipItem(item);
            SaveSystem.Instance.SaveGame();
        }

        private void Enhance()
        {
            if (_stats != null && _stats.TryEnhanceItem(_itemId))
            {
                SaveSystem.Instance.SaveGame();
                BattleFeedbackUI.Show("EQUIPMENT ENHANCED");
            }
        }

        private RectTransform Area(string name, Transform parent, float xMin, float yMin, float xMax, float yMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TextMeshProUGUI Label(string name, Transform parent, float xMin, float yMin, float xMax, float yMax, float size)
        {
            var label = Area(name, parent, xMin, yMin, xMax, yMax).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.color = Color.white;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = size;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private Button CreateButton(string name, Transform parent, float xMin, float yMin, float xMax, float yMax,
            string text, out TextMeshProUGUI label)
        {
            var rect = Area(name, parent, xMin, yMin, xMax, yMax);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.24f, 0.4f, 0.65f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            label = Label("Label", rect, 0.03f, 0.06f, 0.97f, 0.94f, 25);
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
