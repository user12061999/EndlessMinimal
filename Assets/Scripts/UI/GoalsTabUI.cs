using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    public class GoalsTabUI : MonoBehaviour
    {
        private readonly Button[] _claim = new Button[ExpeditionGoals.Count];
        private readonly TextMeshProUGUI[] _titles = new TextMeshProUGUI[ExpeditionGoals.Count];
        private readonly TextMeshProUGUI[] _descriptions = new TextMeshProUGUI[ExpeditionGoals.Count];
        private readonly TextMeshProUGUI[] _progress = new TextMeshProUGUI[ExpeditionGoals.Count];
        private readonly TextMeshProUGUI[] _rewards = new TextMeshProUGUI[ExpeditionGoals.Count];
        private readonly RectTransform[] _fills = new RectTransform[ExpeditionGoals.Count];
        private TextMeshProUGUI _header;
        private TextMeshProUGUI _footer;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private StatManager _stats;
        private float _feedbackTimer;
        private Button _journalButton;
        private AdventureJournalUI _journal;
        public Button JournalButton => _journalButton;

        public Button ClaimButton(ExpeditionGoal goal) => ExpeditionGoals.IsValid(goal) ? _claim[(int)goal] : null;

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_header != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            _header = Label("GoalsHeader", transform, 0, 0, 0.72f, 40, 29);
            _header.text = "EXPEDITION GOALS";
            _header.alignment = TextAlignmentOptions.Center;
            var hint = Label("GoalsHint", transform, 0, 50, 1, 24, 20);
            hint.text = "Earn gold and diamonds by reaching milestones.";
            hint.alignment = TextAlignmentOptions.Center;
            _journalButton = CreateButton("OpenJourney", transform, 0.74f, 0, 0.25f, 48);
            _journalButton.GetComponentInChildren<TextMeshProUGUI>().text = "JOURNEY";
            _journalButton.onClick.AddListener(ShowJournal);
            for (int i = 0; i < ExpeditionGoals.Count; i++)
            {
                var goal = (ExpeditionGoal)i;
                var card = Rect("Goal_" + goal, transform, 0, 80 + i * 120, 1, 110);
                var background = card.gameObject.AddComponent<Image>();
                background.color = new Color(0.13f, 0.16f, 0.22f, 0.96f);
                background.raycastTarget = false;
                _titles[i] = Label("Title", card, 0.025f, 4, 0.6f, 28, 24);
                _titles[i].color = GoalColor(goal);
                _descriptions[i] = Label("Description", card, 0.025f, 35, 0.6f, 25, 19);
                _progress[i] = Label("Progress", card, 0.025f, 66, 0.205f, 30, 19);
                var track = Rect("ProgressTrack", card, 0.23f, 80, 0.37f, 10);
                var trackImage = track.gameObject.AddComponent<Image>();
                trackImage.color = new Color(0.04f, 0.06f, 0.09f);
                trackImage.raycastTarget = false;
                var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fill.layer = gameObject.layer;
                fill.transform.SetParent(track, false);
                _fills[i] = fill.GetComponent<RectTransform>();
                _fills[i].anchorMin = Vector2.zero;
                _fills[i].anchorMax = Vector2.one;
                _fills[i].offsetMin = _fills[i].offsetMax = Vector2.zero;
                fill.GetComponent<Image>().color = GoalColor(goal);
                fill.GetComponent<Image>().raycastTarget = false;
                _rewards[i] = Label("Reward", card, 0.65f, 5, 0.325f, 46, 20);
                _rewards[i].alignment = TextAlignmentOptions.Center;
                _rewards[i].color = new Color(1f, 0.85f, 0.4f);
                _claim[i] = CreateButton("Claim_" + goal, card, 0.65f, 59, 0.325f, 42);
                _claim[i].onClick.AddListener(() => Claim(goal));
            }
            _footer = Label("GoalsFooter", transform, 0, 562, 1, 30, 19);
            _footer.alignment = TextAlignmentOptions.Center;
            CasualUI.Apply(transform);
        }

        private void OnEnable()
        {
            if (_header == null) return;
            _stats = StatManager.Instance;
            _stats.OnGoalsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_stats != null) _stats.OnGoalsChanged -= Refresh;
            if (_journal != null) _journal.Close();
            _feedbackTimer = 0;
        }

        private void OnDestroy()
        {
            if (_journal != null) Destroy(_journal.gameObject);
        }

        public void ShowJournal()
        {
            if (!isActiveAndEnabled) return;
            if (_journal == null)
            {
                var popup = new GameObject("AdventureJournalPopup", typeof(RectTransform));
                popup.layer = gameObject.layer;
                popup.SetActive(false);
                popup.transform.SetParent(GetComponentInParent<Canvas>().rootCanvas.transform, false);
                var rect = (RectTransform)popup.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                _journal = popup.AddComponent<AdventureJournalUI>();
                _journal.Build(_font, _buttonSprite);
            }
            _journal.Show();
        }

        private void Update()
        {
            if (_feedbackTimer <= 0) return;
            _feedbackTimer -= Time.unscaledDeltaTime;
            if (_feedbackTimer <= 0) Refresh();
        }

        public void Refresh()
        {
            if (_stats == null || _header == null) return;
            int claimed = 0;
            for (int i = 0; i < ExpeditionGoals.Count; i++)
            {
                var goal = (ExpeditionGoal)i;
                int tier = _stats.GetClaimedGoalTiers(goal);
                bool complete = tier >= ExpeditionGoals.TierCount;
                int displayTier = Mathf.Min(tier, ExpeditionGoals.TierCount - 1);
                int target = ExpeditionGoals.Target(goal, displayTier);
                int progress = Mathf.Min(target, _stats.GetGoalProgress(goal));
                bool ready = _stats.CanClaimGoal(goal);
                claimed += tier;
                _titles[i].text = ExpeditionGoals.Name(goal) + (complete ? " · COMPLETE" : $" · {tier + 1}/{ExpeditionGoals.TierCount}");
                _descriptions[i].text = ExpeditionGoals.Description(goal, displayTier);
                _progress[i].text = $"{progress:N0} / {target:N0}";
                _fills[i].anchorMax = new Vector2((float)progress / target, 1f);
                GoalReward reward = ExpeditionGoals.Reward(goal, displayTier);
                _rewards[i].text = complete ? "ALL REWARDS\nCLAIMED"
                    : $"{BigNumberFormatter.Format(reward.Gold)} GOLD\n{reward.Diamonds} DIAMONDS";
                _claim[i].interactable = ready;
                _claim[i].GetComponentInChildren<TextMeshProUGUI>().text = complete ? "COMPLETE" : ready ? "CLAIM" : "IN PROGRESS";
                CasualUI.SetButtonTone(_claim[i], ready ? ButtonTone.Success : ButtonTone.Disabled);
            }
            if (_feedbackTimer <= 0)
                _footer.text = $"CLAIMED {claimed}/{ExpeditionGoals.Count * ExpeditionGoals.TierCount} · Progress carries over to the next tier.";
        }

        private void Claim(ExpeditionGoal goal)
        {
            if (_stats == null) return;
            GoalReward reward = ExpeditionGoals.Reward(goal, _stats.GetClaimedGoalTiers(goal));
            if (!_stats.TryClaimGoal(goal)) return;
            SaveSystem.Instance.SaveGame();
            _feedbackTimer = 3f;
            _footer.text = $"CLAIMED: +{BigNumberFormatter.Format(reward.Gold)} GOLD · +{reward.Diamonds} DIAMONDS";
        }

        private static Color GoalColor(ExpeditionGoal goal) => goal == ExpeditionGoal.Enemies ? new Color(1f, 0.85f, 0.4f)
            : goal == ExpeditionGoal.Bosses ? new Color(1f, 0.55f, 0.4f)
            : goal == ExpeditionGoal.Training ? new Color(0.45f, 0.8f, 1f) : new Color(0.8f, 0.6f, 1f);

        private RectTransform Rect(string name, Transform parent, float x, float top, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, 1f);
            rect.anchorMax = new Vector2(x + width, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -top);
            rect.sizeDelta = new Vector2(0, height);
            return rect;
        }

        private TextMeshProUGUI Label(string name, Transform parent, float x, float top, float width, float height, float size)
        {
            var text = Rect(name, parent, x, top, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = size;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(string name, Transform parent, float x, float top, float width, float height)
        {
            var rect = Rect(name, parent, x, top, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label("Label", rect, 0.03f, 3, 0.94f, height - 6, 21);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
