using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    public class PartyTabUI : MonoBehaviour
    {
        private readonly Button[] _train = new Button[Companions.Count];
        private readonly Button[] _deploy = new Button[Companions.Count];
        private readonly TextMeshProUGUI[] _titles = new TextMeshProUGUI[Companions.Count];
        private readonly TextMeshProUGUI[] _values = new TextMeshProUGUI[Companions.Count];
        private TextMeshProUGUI _header;
        private TextMeshProUGUI _hint;
        private StatManager _stats;
        private StageManager _stage;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        public Button TrainingButton(CompanionRole role) => _train[(int)role];
        public Button DeploymentButton(CompanionRole role) => _deploy[(int)role];

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_header != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            _header = Label("PartyHeader", transform, 0, 0, 1, 48, 29);
            _hint = Label("PartyHint", transform, 0, 48, 1, 42, 21);
            _hint.text = "The leader holds the front · companions support from behind";
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                var card = Rect("Companion_" + role, transform, 0, 100 + i * 154, 1, 144);
                var background = card.gameObject.AddComponent<Image>();
                background.color = new Color(0.13f, 0.16f, 0.22f, 0.96f);
                background.raycastTarget = false;
                _titles[i] = Label("Name", card, 0.025f, 6, 0.56f, 34, 26);
                _titles[i].alignment = TextAlignmentOptions.MidlineLeft;
                _titles[i].color = Companions.Color(role);
                var description = Label("Description", card, 0.025f, 43, 0.59f, 35, 20);
                description.alignment = TextAlignmentOptions.MidlineLeft;
                description.text = Companions.Description(role);
                _values[i] = Label("Power", card, 0.025f, 80, 0.59f, 48, 22);
                _values[i].alignment = TextAlignmentOptions.MidlineLeft;
                _train[i] = Button("Train_" + role, card, 0.64f, 10, 0.335f, 58);
                _deploy[i] = Button("Deploy_" + role, card, 0.64f, 80, 0.335f, 48);
                _train[i].onClick.AddListener(() => Train(role));
                _deploy[i].onClick.AddListener(() => Deploy(role));
            }
            var footer = Label("PartyFooter", transform, 0, 570, 1, 32, 19);
            footer.text = "Upgrading the leader's ATK / HP also strengthens companions";
        }

        private void OnEnable()
        {
            if (_header == null) return;
            _stats = StatManager.Instance;
            _stage = StageManager.Instance;
            _stats.OnPartyChanged += Refresh;
            _stats.OnCurrenciesChanged += Refresh;
            _stats.OnStatsRecalculated += Refresh;
            if (_stage != null) _stage.OnStageChanged += StageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_stats != null)
            {
                _stats.OnPartyChanged -= Refresh;
                _stats.OnCurrenciesChanged -= Refresh;
                _stats.OnStatsRecalculated -= Refresh;
            }
            if (_stage != null) _stage.OnStageChanged -= StageChanged;
        }

        private void StageChanged(int stage) => Refresh();

        public void Refresh()
        {
            if (_stats == null || _header == null) return;
            _header.text = $"EXPEDITION PARTY · {_stats.DeployedCompanionCount}/{Companions.Capacity} COMPANIONS";
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                int level = _stats.GetCompanionLevel(role);
                bool deployed = _stats.IsCompanionDeployed(role);
                bool locked = level == 0 && (_stage != null ? _stage.CurrentStage : 1) < Companions.UnlockStage(role);
                _titles[i].text = Companions.Name(role) + (level > 0 ? $" · Lv.{level}" : " · NOT RECRUITED");
                _values[i].text = role == CompanionRole.Priest
                    ? $"Heals {Mathf.Min(0.15f, Companions.Power(role, Mathf.Max(1, level))):P0} of the leader's max HP"
                    : $"Damage: {BigNumberFormatter.Format(_stats.TotalAtk * Companions.Power(role, Mathf.Max(1, level)))}";
                _train[i].interactable = _stats.CanTrainCompanion(role);
                _train[i].GetComponentInChildren<TextMeshProUGUI>().text = locked ? $"UNLOCKS AT STAGE {Companions.UnlockStage(role)}"
                    : level >= Companions.MaxLevel ? "MAX LEVEL"
                    : (level == 0 ? "RECRUIT" : "UPGRADE") + $"\n{BigNumberFormatter.Format(Companions.Cost(role, level))} GOLD";
                _deploy[i].interactable = level > 0 && (deployed || _stats.DeployedCompanionCount < Companions.Capacity);
                _deploy[i].GetComponentInChildren<TextMeshProUGUI>().text = deployed ? "BENCH"
                    : level == 0 ? "NOT OWNED" : _stats.DeployedCompanionCount >= Companions.Capacity ? "PARTY FULL" : "DEPLOY";
                _deploy[i].GetComponent<Image>().color = deployed ? new Color(0.3f, 0.62f, 0.42f) : new Color(0.3f, 0.4f, 0.55f);
            }
        }

        private void Train(CompanionRole role)
        {
            if (_stats != null && _stats.TryTrainCompanion(role)) SaveSystem.Instance.SaveGame();
        }

        private void Deploy(CompanionRole role)
        {
            if (_stats != null && _stats.SetCompanionDeployed(role, !_stats.IsCompanionDeployed(role))) SaveSystem.Instance.SaveGame();
        }

        private RectTransform Rect(string name, Transform parent, float x, float top, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, 1);
            rect.anchorMax = new Vector2(x + width, 1);
            rect.pivot = new Vector2(0.5f, 1);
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
            text.fontSizeMin = 15;
            text.fontSizeMax = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private Button Button(string name, Transform parent, float x, float top, float width, float height)
        {
            var rect = Rect(name, parent, x, top, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.32f, 0.55f, 0.84f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Label("Label", rect, 0.03f, 3, 0.94f, height - 6, 22);
            return button;
        }
    }
}
