using System.Collections.Generic;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public class EquipmentLoadoutsUI : MonoBehaviour
    {
        private StatManager _stats;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private readonly TextMeshProUGUI[] _titles = new TextMeshProUGUI[EquipmentLoadouts.Count];
        private readonly TextMeshProUGUI[] _gear = new TextMeshProUGUI[EquipmentLoadouts.Count];
        private readonly TextMeshProUGUI[] _totals = new TextMeshProUGUI[EquipmentLoadouts.Count];
        private readonly Button[] _save = new Button[EquipmentLoadouts.Count];
        private readonly Button[] _apply = new Button[EquipmentLoadouts.Count];
        private TextMeshProUGUI _hint;
        public bool IsOpen => gameObject.activeSelf;
        public Button SaveButton(int index) => EquipmentLoadouts.IsValid(index) ? _save[index] : null;
        public Button ApplyButton(int index) => EquipmentLoadouts.IsValid(index) ? _apply[index] : null;

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_hint != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            var backdrop = Area("Backdrop", transform, 0, 0, 1, 1).gameObject.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.78f);
            var closeBackdrop = backdrop.gameObject.AddComponent<Button>();
            closeBackdrop.targetGraphic = backdrop;
            closeBackdrop.transition = Selectable.Transition.None;
            closeBackdrop.navigation = new Navigation { mode = Navigation.Mode.None };
            closeBackdrop.onClick.AddListener(Close);
            var panel = Area("Card", transform, 0.055f, 0.15f, 0.945f, 0.85f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(panelImage);
            var heading = Label("Heading", panel, 0.04f, 0.93f, 0.74f, 0.99f, 30);
            heading.text = "EQUIPMENT SETS";
            heading.color = new Color(1f, 0.85f, 0.4f);
            Button("Close", panel, 0.78f, 0.935f, 0.96f, 0.985f, "CLOSE").onClick.AddListener(Close);
            for (int i = 0; i < EquipmentLoadouts.Count; i++)
            {
                int index = i;
                float bottom = i == 0 ? 0.515f : 0.115f;
                var card = Area("Set_" + EquipmentLoadouts.Name(i), panel, 0.035f, bottom, 0.965f, bottom + 0.385f);
                card.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.20f, 0.28f);
                _titles[i] = Label("Title", card, 0.03f, 0.85f, 0.97f, 0.98f, 27);
                _titles[i].color = new Color(1f, 0.85f, 0.4f);
                _gear[i] = Label("Equipment", card, 0.03f, 0.41f, 0.97f, 0.84f, 22);
                _gear[i].enableWordWrapping = false;
                _totals[i] = Label("Comparison", card, 0.03f, 0.19f, 0.97f, 0.40f, 23);
                _save[i] = Button("SaveCurrent", card, 0.03f, 0.035f, 0.48f, 0.17f, "SAVE CURRENT");
                _save[i].onClick.AddListener(() => SaveCurrent(index));
                _apply[i] = Button("Apply", card, 0.52f, 0.035f, 0.97f, 0.17f, "APPLY");
                _apply[i].GetComponent<Image>().color = new Color(0.23f, 0.58f, 0.38f);
                _apply[i].onClick.AddListener(() => Apply(index));
            }
            _hint = Label("Hint", panel, 0.04f, 0.02f, 0.96f, 0.10f, 20);
            CasualUI.Apply(transform);
        }

        public void Show()
        {
            _stats = StatManager.Instance;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _hint.text = "SAVE CURRENT replaces that set. APPLY restores its five equipment slots.\nUses current enhancements; stance and party stay as selected.";
            Refresh();
            UIPanelMotion.Reveal(gameObject, true);
        }

        public void Close() => gameObject.SetActive(false);

        private void OnEnable()
        {
            if (_stats == null) return;
            _stats.OnStatsRecalculated += Refresh;
            _stats.OnLoadoutsChanged += Refresh;
        }

        private void OnDisable()
        {
            if (_stats == null) return;
            _stats.OnStatsRecalculated -= Refresh;
            _stats.OnLoadoutsChanged -= Refresh;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Refresh()
        {
            if (_stats == null || _hint == null) return;
            string[] slots = { "WEAPON", "HEADGEAR", "ARMOR", "SHIELD", "MOUNT" };
            for (int i = 0; i < EquipmentLoadouts.Count; i++)
            {
                bool saved = _stats.HasEquipmentLoadout(i);
                bool valid = _stats.TryPreviewEquipmentLoadout(i, out var preview);
                bool current = _stats.IsEquipmentLoadoutCurrent(i);
                _titles[i].text = EquipmentLoadouts.Name(i) + (current ? " · EQUIPPED" : saved ? " · SAVED" : " · EMPTY");
                var lines = new List<string>();
                if (saved)
                    for (int slot = 0; slot < EquipmentLoadouts.SlotCount; slot++)
                    {
                        var item = _stats.GetEquipmentLoadoutItem(i, (EquipmentSlot)slot);
                        lines.Add(slots[slot] + " · " + (item != null ? item.DisplayName + " +" + _stats.GetItemEnhancementLevel(item.itemId) : "Empty"));
                    }
                _gear[i].text = !saved ? "No equipment set saved.\nEquip your preferred gear, then press SAVE CURRENT."
                    : !valid ? "A saved item is unavailable or belongs to another slot.\nEquip your preferred gear and save this set again." : string.Join("\n", lines);
                _totals[i].text = !valid ? "Your current equipment stays equipped."
                    : $"ATK  {BigNumberFormatter.Format(_stats.TotalAtk)} -> {BigNumberFormatter.Format(preview.Attack)}"
                    + $"\nHP  {BigNumberFormatter.Format(_stats.TotalHp)} -> {BigNumberFormatter.Format(preview.Health)}   ·   CRIT  {preview.CritRate:P0}";
                _save[i].interactable = !current;
                _save[i].GetComponentInChildren<TextMeshProUGUI>().text = current ? "SAVED" : "SAVE CURRENT";
                _apply[i].interactable = valid && !current;
                CasualUI.SetButtonTone(_save[i], current ? ButtonTone.Disabled : ButtonTone.Standard);
                CasualUI.SetButtonTone(_apply[i], valid && !current ? ButtonTone.Success : ButtonTone.Disabled);
                _apply[i].GetComponentInChildren<TextMeshProUGUI>().text = !saved ? "NO SAVED SET" : !valid ? "ITEM UNAVAILABLE"
                    : current ? "EQUIPPED" : "APPLY " + EquipmentLoadouts.Name(i);
            }
        }

        private void SaveCurrent(int index)
        {
            if (_stats == null || !_stats.SaveEquipmentLoadout(index)) return;
            SaveSystem.Instance.SaveGame();
            _hint.text = EquipmentLoadouts.Name(index) + " equipment saved. Change gear and apply this set whenever needed.\nEnhancements and collected copies belong to the items.";
        }

        private void Apply(int index)
        {
            if (_stats == null || !_stats.TryApplyEquipmentLoadout(index)) { Refresh(); return; }
            SaveSystem.Instance.SaveGame();
            _hint.text = EquipmentLoadouts.Name(index) + " equipment applied. Current HP percentage is preserved.\nStance, party, skill cooldowns and combat mode stay as selected.";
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
            var label = Area(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 16;
            label.enableAutoSizing = true;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private Button Button(string name, Transform parent, float left, float bottom, float right, float top, string text)
        {
            var rect = Area(name, parent, left, bottom, right, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.24f, 0.4f, 0.65f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label("Label", rect, 0.03f, 0.05f, 0.97f, 0.95f, 24);
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return button;
        }
    }
}
