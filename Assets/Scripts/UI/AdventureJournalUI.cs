using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public class AdventureJournalUI : MonoBehaviour
    {
        private StatManager _stats;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private TextMeshProUGUI _heading, _summary;
        private readonly TextMeshProUGUI[] _titles = new TextMeshProUGUI[AdventurePath.Count];
        private readonly TextMeshProUGUI[] _instructions = new TextMeshProUGUI[AdventurePath.Count];
        private readonly TextMeshProUGUI[] _progress = new TextMeshProUGUI[AdventurePath.Count];
        private readonly TextMeshProUGUI[] _rewards = new TextMeshProUGUI[AdventurePath.Count];
        private readonly Image[] _cards = new Image[AdventurePath.Count];
        private Button _claim, _follow;
        private ScrollRect _scroll;
        private float _refreshTimer;
        private int _displayedClaim = -1;
        private const float RowHeight = 150, RowSpacing = 14;
        public bool IsOpen => gameObject.activeSelf;
        public Button ClaimButton => _claim;
        public Button FollowButton => _follow;
        public ScrollRect Scroll => _scroll;

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_heading != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            var backdrop = Area("Backdrop", transform, 0, 0, 1, 1).gameObject.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.78f);
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = backdrop;
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(Close);
            var panel = Area("Card", transform, 0.055f, 0.10f, 0.945f, 0.90f);
            var panelImage = panel.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(panelImage);
            _heading = Label("Heading", panel, 0.035f, 0.94f, 0.77f, 0.99f, 30);
            _heading.color = new Color(1f, 0.85f, 0.4f);
            Button("Close", panel, 0.80f, 0.945f, 0.97f, 0.99f, "CLOSE").onClick.AddListener(Close);
            Label("Hint", panel, 0.035f, 0.895f, 0.97f, 0.935f, 21).text =
                "Follow the journey to boss 100. Rewards are claimed in order, once per objective.";
            var scrollArea = Area("Objectives", panel, 0.035f, 0.18f, 0.965f, 0.885f);
            _scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
            var viewport = Area("Viewport", scrollArea, 0, 0, 1, 1);
            viewport.offsetMax = new Vector2(-16, 0);
            viewport.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.1f, 0.2f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Area("Content", viewport, 0, 1, 1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, AdventurePath.Count * (RowHeight + RowSpacing) - RowSpacing);
            for (int i = 0; i < AdventurePath.Count; i++)
            {
                var row = Area("Objective_" + i, content, 0, 1, 1, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -i * (RowHeight + RowSpacing));
                row.sizeDelta = new Vector2(0, RowHeight);
                _cards[i] = row.gameObject.AddComponent<Image>();
                _cards[i].raycastTarget = false;
                _titles[i] = Label("Title", row, 0.025f, 0.72f, 0.975f, 0.98f, 25);
                _titles[i].enableWordWrapping = false;
                _instructions[i] = Label("Instruction", row, 0.025f, 0.36f, 0.975f, 0.72f, 21);
                _progress[i] = Label("Progress", row, 0.025f, 0.035f, 0.43f, 0.34f, 20);
                _rewards[i] = Label("Reward", row, 0.44f, 0.035f, 0.975f, 0.34f, 21);
                _rewards[i].alignment = TextAlignmentOptions.MidlineRight;
            }
            _scroll.content = content;
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;
            var track = Area("Scrollbar", scrollArea, 1, 0, 1, 1);
            track.pivot = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(10, 0);
            track.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.09f);
            var handle = Area("Handle", track, 0, 0, 1, 1);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(0.8f, 0.76f, 0.6f);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            _scroll.verticalScrollbar = scrollbar;
            _summary = Label("Summary", panel, 0.035f, 0.11f, 0.965f, 0.17f, 23);
            _claim = Button("Claim", panel, 0.035f, 0.025f, 0.48f, 0.10f, "CLAIM");
            _claim.GetComponent<Image>().color = new Color(0.23f, 0.58f, 0.38f);
            _claim.onClick.AddListener(Claim);
            _follow = Button("Follow", panel, 0.52f, 0.025f, 0.965f, 0.10f, "CONTINUE");
            _follow.onClick.AddListener(Follow);
            CasualUI.Apply(transform);
        }

        public void Show()
        {
            _stats = StatManager.Instance;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
            UIPanelMotion.Reveal(gameObject, true);
            FocusCurrent();
        }

        public void Close() => gameObject.SetActive(false);

        private void OnEnable()
        {
            if (_stats == null) return;
            _stats.OnAdventureChanged += Refresh;
        }

        private void OnDisable()
        {
            if (_stats != null) _stats.OnAdventureChanged -= Refresh;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0) return;
            _refreshTimer = 0.25f;
            Refresh();
        }

        public void Refresh()
        {
            if (_stats == null || _heading == null) return;
            int claimed = _stats.AdventureClaims;
            _heading.text = $"JOURNEY · {claimed}/{AdventurePath.Count} CLAIMED";
            for (int i = 0; i < AdventurePath.Count; i++)
            {
                bool past = i < claimed, current = i == claimed;
                int target = AdventurePath.Target(i);
                int progress = Mathf.Clamp(AdventurePath.Progress(_stats, i), 0, target);
                var reward = AdventurePath.Reward(i);
                _titles[i].text = $"{i + 1}. {AdventurePath.Title(i)}";
                _titles[i].color = current ? new Color(1f, 0.85f, 0.4f) : past ? new Color(0.55f, 0.85f, 0.65f) : Color.white;
                _instructions[i].text = AdventurePath.Instruction(i);
                _progress[i].text = past ? "REWARD CLAIMED" : $"{progress:N0}/{target:N0} · " + (current ? progress >= target ? "READY TO CLAIM" : "CURRENT" : "UPCOMING");
                _rewards[i].text = $"{BigNumberFormatter.Format(reward.Gold)} GOLD · {reward.Diamonds} DIAMONDS";
                _cards[i].color = current ? new Color(0.25f, 0.23f, 0.15f) : new Color(0.15f, 0.19f, 0.26f);
            }
            bool complete = claimed >= AdventurePath.Count;
            _summary.text = complete ? "JOURNEY COMPLETE · Keep exploring and collecting milestone equipment."
                : $"NEXT: {AdventurePath.Title(claimed)}\n{AdventurePath.Instruction(claimed)}";
            _claim.interactable = _stats.CanClaimAdventure;
            CasualUI.SetButtonTone(_claim, _stats.CanClaimAdventure ? ButtonTone.Success : ButtonTone.Disabled);
            _claim.GetComponentInChildren<TextMeshProUGUI>().text = complete ? "ALL REWARDS CLAIMED"
                : _stats.CanClaimAdventure ? "CLAIM REWARD" : "OBJECTIVE IN PROGRESS";
            _follow.interactable = !complete;
            CasualUI.SetButtonTone(_follow, complete ? ButtonTone.Disabled : ButtonTone.Primary);
            _follow.GetComponentInChildren<TextMeshProUGUI>().text = complete ? "JOURNEY COMPLETE" : AdventureNavigation.Label(claimed);
            if (_displayedClaim != claimed)
            {
                _displayedClaim = claimed;
                FocusCurrent();
            }
        }

        private void FocusCurrent()
        {
            if (_scroll == null || _stats == null) return;
            Canvas.ForceUpdateCanvases();
            _scroll.StopMovement();
            float maximum = Mathf.Max(0, _scroll.content.rect.height - _scroll.viewport.rect.height);
            _scroll.content.anchoredPosition = new Vector2(0, Mathf.Clamp(_stats.AdventureClaims * (RowHeight + RowSpacing), 0, maximum));
        }

        private void Claim()
        {
            if (_stats != null && _stats.TryClaimAdventure()) SaveSystem.Instance.SaveGame();
            Refresh();
        }

        private void Follow()
        {
            if (_stats == null || !AdventurePath.IsValid(_stats.AdventureClaims)) return;
            int step = _stats.AdventureClaims;
            Close();
            AdventureNavigation.Follow(step);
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
            label.fontSizeMin = 15;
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
