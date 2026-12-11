using System;
using BerserkIdle.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    /// <summary>A blocking, touch-friendly settings dialog for the ambient track and combat SFX.</summary>
    [DisallowMultipleComponent]
    public sealed class AudioSettingsPanelUI : MonoBehaviour
    {
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private Action _onClose;
        private Slider _musicSlider, _sfxSlider;
        private Button _musicToggle, _sfxToggle, _closeButton, _previewButton;
        private TextMeshProUGUI _musicValue, _sfxValue;

        public bool IsOpen => gameObject.activeSelf;
        public Slider MusicSlider => _musicSlider;
        public Slider SfxSlider => _sfxSlider;
        public Button MusicToggleButton => _musicToggle;
        public Button SfxToggleButton => _sfxToggle;
        public Button CloseButton => _closeButton;
        public Button PreviewButton => _previewButton;

        public void Build(TMP_FontAsset font, Sprite buttonSprite, Action onClose)
        {
            if (_closeButton != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            _onClose = onClose;

            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            var backdropRoot = Area("Backdrop", transform, 0f, 0f, 1f, 1f);
            var dimmer = backdropRoot.gameObject.AddComponent<Image>();
            dimmer.color = new Color(0.012f, 0.025f, 0.055f, 0.82f);
            dimmer.raycastTarget = true;
            var backdrop = backdropRoot.gameObject.AddComponent<Button>();
            backdrop.targetGraphic = dimmer;
            backdrop.transition = Selectable.Transition.None;
            backdrop.navigation = new Navigation { mode = Navigation.Mode.None };
            backdrop.onClick.AddListener(Close);

            var card = Area("Card", transform, 0.105f, 0.345f, 0.895f, 0.655f);
            var cardImage = card.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(cardImage);

            Label("Heading", card, 0.055f, 0.77f, 0.61f, 0.95f, 34, "SETTINGS").color = CasualUI.Gold;
            Label("Intro", card, 0.055f, 0.67f, 0.67f, 0.79f, 18, "Music and combat sound levels").color = CasualUI.Muted;
            _closeButton = Button("Close", card, 0.75f, 0.77f, 0.95f, 0.95f, "CLOSE");
            _closeButton.onClick.AddListener(Close);

            Label("MusicLabel", card, 0.07f, 0.53f, 0.42f, 0.65f, 21, "AMBIENT MUSIC");
            _musicValue = Label("MusicValue", card, 0.75f, 0.53f, 0.93f, 0.65f, 20, "14%");
            _musicValue.alignment = TextAlignmentOptions.MidlineRight;
            _musicSlider = BuildSlider("MusicVolume", card, 0.42f, 0.555f, 0.72f, 0.625f);
            _musicSlider.onValueChanged.AddListener(value =>
            {
                if (AudioManager.Instance == null) return;
                AudioManager.Instance.SetMusicVolume(value);
                RefreshValues();
            });

            Label("SfxLabel", card, 0.07f, 0.35f, 0.42f, 0.47f, 21, "COMBAT SFX");
            _sfxValue = Label("SfxValue", card, 0.75f, 0.35f, 0.93f, 0.47f, 20, "72%");
            _sfxValue.alignment = TextAlignmentOptions.MidlineRight;
            _sfxSlider = BuildSlider("SfxVolume", card, 0.42f, 0.375f, 0.72f, 0.445f);
            _sfxSlider.onValueChanged.AddListener(value =>
            {
                if (AudioManager.Instance == null) return;
                AudioManager.Instance.SetSfxVolume(value);
                RefreshValues();
            });

            _musicToggle = Button("MusicToggle", card, 0.07f, 0.12f, 0.34f, 0.27f, "MUSIC: ON");
            _musicToggle.onClick.AddListener(ToggleMusic);
            _sfxToggle = Button("SfxToggle", card, 0.365f, 0.12f, 0.635f, 0.27f, "SFX: ON");
            _sfxToggle.onClick.AddListener(ToggleSfx);
            _previewButton = Button("PreviewSound", card, 0.66f, 0.12f, 0.93f, 0.27f, "TEST SOUND");
            _previewButton.onClick.AddListener(() => AudioManager.Play(AudioCue.Victory));

            gameObject.SetActive(false);
            CasualUI.Apply(transform);
            RefreshValues();
        }

        public void Show()
        {
            if (_closeButton == null) return;
            RefreshValues();
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            UIPanelMotion.Reveal(gameObject, true);
        }

        public void Close()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SavePreferences();
            gameObject.SetActive(false);
            _onClose?.Invoke();
        }

        private void ToggleMusic()
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            audio.SetMusicEnabled(!audio.MusicEnabled);
            audio.SavePreferences();
            RefreshValues();
        }

        private void ToggleSfx()
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            audio.SetSfxEnabled(!audio.SfxEnabled);
            audio.SavePreferences();
            RefreshValues();
        }

        private void RefreshValues()
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(audio.MusicVolume);
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(audio.SfxVolume);
            if (_musicValue != null) _musicValue.text = Mathf.RoundToInt(audio.MusicVolume * 100f) + "%";
            if (_sfxValue != null) _sfxValue.text = Mathf.RoundToInt(audio.SfxVolume * 100f) + "%";
            if (_musicToggle != null)
            {
                _musicToggle.GetComponentInChildren<TextMeshProUGUI>(true).text = audio.MusicEnabled ? "MUSIC: ON" : "MUSIC: OFF";
                CasualUI.SetButtonTone(_musicToggle, audio.MusicEnabled ? ButtonTone.Success : ButtonTone.Standard);
            }
            if (_sfxToggle != null)
            {
                _sfxToggle.GetComponentInChildren<TextMeshProUGUI>(true).text = audio.SfxEnabled ? "SFX: ON" : "SFX: OFF";
                CasualUI.SetButtonTone(_sfxToggle, audio.SfxEnabled ? ButtonTone.Success : ButtonTone.Standard);
            }
        }

        private Slider BuildSlider(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = Area(name, parent, left, bottom, right, top);
            rect.offsetMin = new Vector2(0f, -16f);
            rect.offsetMax = new Vector2(0f, 16f);
            var background = rect.gameObject.AddComponent<Image>();
            background.sprite = _buttonSprite;
            background.type = Image.Type.Sliced;
            background.color = CasualUI.Navy;
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };

            var fillArea = Area("Fill Area", rect, 0.025f, 0.18f, 0.975f, 0.82f);
            var fill = Area("Fill", fillArea, 0f, 0f, 1f, 1f);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = _buttonSprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = CasualUI.Gold;
            slider.fillRect = fill;

            var handle = Area("Handle", rect, 0f, 0f, 0f, 1f);
            handle.sizeDelta = new Vector2(28f, 0f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = _buttonSprite;
            handleImage.type = Image.Type.Sliced;
            handleImage.color = Color.white;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            return slider;
        }

        private Button Button(string name, Transform parent, float left, float bottom, float right, float top, string caption)
        {
            var rect = Area(name, parent, left, bottom, right, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label("Label", rect, 0.04f, 0.04f, 0.96f, 0.96f, 19, caption);
            label.alignment = TextAlignmentOptions.Center;
            CasualUI.StyleButton(button, false);
            return button;
        }

        private TextMeshProUGUI Label(string name, Transform parent, float left, float bottom, float right, float top,
            float size, string content)
        {
            var label = Area(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.fontSize = size;
            label.fontSizeMin = Mathf.Max(12f, size - 5f);
            label.fontSizeMax = size;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = content;
            return label;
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

        private void Update()
        {
            if (gameObject.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void OnDisable()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SavePreferences();
        }
    }
}
