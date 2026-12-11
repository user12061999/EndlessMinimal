using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public enum ButtonTone { Standard, Primary, Success, Danger, Disabled }

    public static class CasualUI
    {
        public static readonly Color Navy = new Color(0.035f, 0.09f, 0.18f);
        public static readonly Color Surface = new Color(0.075f, 0.19f, 0.34f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.30f);
        public static readonly Color Mint = new Color(0.40f, 0.94f, 0.76f);
        public static readonly Color Muted = new Color(0.68f, 0.80f, 0.91f);

        public static void SurfaceImage(Image image, bool card = false)
        {
            var theme = CombatPresentation.Current;
            if (image == null || theme == null) return;
            image.sprite = card ? theme.card : theme.panel;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = card ? Color.white : Surface;
        }

        public static void ModalSurface(Image image)
        {
            var theme = CombatPresentation.Current;
            if (image == null) return;
            image.color = Surface;
            image.raycastTarget = true;
            if (theme == null) return;
            // The decorative panel sprite has a translucent center. Modal bodies need a solid fill.
            image.sprite = theme.barBackground;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
        }

        public static void StyleButton(Button button, bool primary = false)
        {
            var theme = CombatPresentation.Current;
            if (theme == null || button == null || button.name == "Backdrop" || button.name.Contains("Backdrop")
                || IsModalRoot(button.name)) return;
            primary |= button.name.StartsWith("Train_");
            bool success = !primary && (button.name.StartsWith("Claim") || button.name.StartsWith("Apply"));
            bool danger = button.name.Contains("Retreat") || button.name.Contains("Delete");
            var image = button.GetComponent<Image>();
            if (image == null) return;
            image.sprite = danger && theme.dangerButton != null ? theme.dangerButton
                : success && theme.successButton != null ? theme.successButton
                : primary ? theme.goldButton : theme.button;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3f;
            image.color = Color.white;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(1f, 0.97f, 0.86f);
            colors.pressedColor = new Color(0.76f, 0.85f, 0.95f);
            colors.disabledColor = new Color(0.46f, 0.52f, 0.64f, 0.82f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;
            if (Application.isPlaying && button.GetComponent<UIPressFeedback>() == null) button.gameObject.AddComponent<UIPressFeedback>();
            foreach (var text in button.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = primary ? Navy : Color.white;
                text.fontStyle = FontStyles.Bold;
                if (theme.headingFont != null) text.font = theme.headingFont;
                text.raycastTarget = false;
            }
        }

        public static void SetButtonTone(Button button, ButtonTone tone)
        {
            var theme = CombatPresentation.Current;
            if (theme == null || button == null) return;
            var image = button.GetComponent<Image>();
            if (image == null) return;
            Sprite sprite = tone == ButtonTone.Success && theme.successButton != null ? theme.successButton
                : tone == ButtonTone.Danger && theme.dangerButton != null ? theme.dangerButton
                : tone == ButtonTone.Primary ? theme.goldButton
                : tone == ButtonTone.Disabled ? theme.secondaryButton : theme.button;
            if (image.sprite != sprite) image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3f;
            Color tint = tone == ButtonTone.Disabled ? new Color(0.58f, 0.66f, 0.76f, 0.72f) : Color.white;
            if (image.color != tint) image.color = tint;
            var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                Color textColor = tone == ButtonTone.Primary ? Navy : tone == ButtonTone.Disabled ? Muted : Color.white;
                if (text.color != textColor) text.color = textColor;
                if (theme.headingFont != null && text.font != theme.headingFont) text.font = theme.headingFont;
                text.fontStyle = FontStyles.Bold;
                text.raycastTarget = false;
            }
        }

        public static void Apply(Transform root)
        {
            var theme = CombatPresentation.Current;
            if (theme == null || root == null) return;
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.GetComponent<Button>() != null) continue;
                string name = image.name;
                if (name == "TopHeader" || name == "BottomPanels" || name == "NavigationBar" || name == "SkillBar"
                    || name == "TrainingPanel" || name == "InventoryPanel" || name == "GachaPanel")
                { image.sprite = theme.panel; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 2f; image.color = Navy; }
                else if (name == "BossPanel" || name == "WaveProgressPanel")
                { image.sprite = theme.panel; image.type = Image.Type.Sliced; image.color = Surface; }
                else if (name == "Card" && image.transform.parent != null && IsModalRoot(image.transform.parent.name))
                    ModalSurface(image);
                else if (name == "Card" || name.StartsWith("Companion_") || name.StartsWith("Goal_")
                    || name.StartsWith("Objective_") || name.StartsWith("Set_") || name.StartsWith("Skill_")
                    || name == "AdventureGuide" || name == "InventoryToolbar" || name == "InventorySearch") SurfaceImage(image, true);
            }
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (Application.isPlaying && button.GetComponent<UIPressFeedback>() != null) continue;
                bool primary = button.name.Contains("Upgrade") || button.name.StartsWith("Claim_") || button.name == "Enhance"
                    || button.name.Contains("Pull10") || button.name.Contains("Summon10");
                StyleButton(button, primary);
            }
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                string name = text.name;
                if (name.Contains("Header") || name == "Heading" || name == "StageText" || name == "Title")
                {
                    text.color = Gold;
                    string copy = text.text ?? "";
                    if (theme.headingFont != null && copy.Length > 0 && !copy.Contains("—") && !copy.Contains("·")) text.font = theme.headingFont;
                }
                else if (name.Contains("Hint") || name.Contains("Footer") || name == "Description") text.color = Muted;
            }
        }

        private static bool IsModalRoot(string name) => name == "AdventureJournalPopup"
            || name == "EquipmentDetailsPopup" || name == "EquipmentLoadoutsPopup"
            || name == "SkillTrainingPopup" || name == "OfflineRewardPopup" || name == "GachaResultDialog"
            || name == "AudioSettingsPanel";

        public static Image Icon(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
        {
            var existing = parent.Find(name);
            var icon = existing != null ? existing.GetComponent<Image>()
                : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.gameObject.layer = parent.gameObject.layer;
            if (icon.transform.parent != parent) icon.transform.SetParent(parent, false);
            var rect = icon.rectTransform;
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            icon.sprite = sprite; icon.color = Color.white; icon.preserveAspect = true; icon.raycastTarget = false;
            return icon;
        }

        public static void Navigation(Button button, int index, bool selected)
        {
            var theme = CombatPresentation.Current;
            if (button == null || theme == null) return;
            var image = button.GetComponent<Image>();
            image.sprite = selected ? theme.goldButton : theme.secondaryButton;
            image.color = Color.white;
            var icon = Icon(button.transform, "ThemeIcon", theme.navigationIcons[index], new Vector2(0.38f, 0.43f), new Vector2(0.62f, 0.9f));
            icon.color = selected ? Navy : Muted;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.anchorMin = new Vector2(0.02f, 0.07f);
            label.rectTransform.anchorMax = new Vector2(0.98f, 0.4f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.fontSizeMin = 16; label.fontSizeMax = 21;
            label.color = selected ? Navy : Color.white;
        }
    }
}
