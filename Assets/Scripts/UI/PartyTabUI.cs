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
        private TextMeshProUGUI _synergy;
        private StatManager _stats;
        private StageManager _stage;
        private TMP_FontAsset _font;
        private Sprite _buttonSprite;
        private Button _purchaseModeButton;
        private int _requestedCount = 1;
        public Button PurchaseModeButton => _purchaseModeButton;
        public int RequestedCount => _requestedCount;
        public Button TrainingButton(CompanionRole role) => _train[(int)role];
        public Button DeploymentButton(CompanionRole role) => _deploy[(int)role];

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_header != null) return;
            _font = font;
            _buttonSprite = buttonSprite;
            _header = Label("PartyHeader", transform, 0, 0, 0.72f, 48, 29);
            _purchaseModeButton = Button("PartyPurchaseMode", transform, 0.74f, 0, 0.25f, 56);
            _purchaseModeButton.onClick.AddListener(CyclePurchaseMode);
            _synergy = Label("PartySynergy", transform, 0, 60, 1, 50, 22);
            _synergy.color = new Color(1f, 0.85f, 0.45f);
            _hint = Label("PartyHint", transform, 0, 116, 1, 24, 19);
            _hint.text = "Choose x1 / x10 / Max · recruitment always starts at Lv.1";
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                var card = Rect("Companion_" + role, transform, 0, 144 + i * 138, 1, 126);
                var background = card.gameObject.AddComponent<Image>();
                background.color = new Color(0.13f, 0.16f, 0.22f, 0.96f);
                background.raycastTarget = false;
                _titles[i] = Label("Name", card, 0.025f, 6, 0.56f, 30, 26);
                _titles[i].alignment = TextAlignmentOptions.MidlineLeft;
                _titles[i].color = Companions.Color(role);
                var description = Label("Description", card, 0.025f, 38, 0.59f, 30, 20);
                description.alignment = TextAlignmentOptions.MidlineLeft;
                description.text = Companions.Description(role);
                _values[i] = Label("Power", card, 0.025f, 74, 0.59f, 48, 22);
                _values[i].alignment = TextAlignmentOptions.MidlineLeft;
                _train[i] = Button("Train_" + role, card, 0.64f, 10, 0.335f, 58);
                _deploy[i] = Button("Deploy_" + role, card, 0.64f, 76, 0.335f, 48);
                _train[i].onClick.AddListener(() => Train(role));
                _deploy[i].onClick.AddListener(() => Deploy(role));
            }
            var footer = Label("PartyFooter", transform, 0, 552, 1, 50, 18);
            footer.text = "Ranger + Mage: ATK +15% · Ranger + Priest: HP +15%\nMage + Priest: Damage reduction +8%";
            CasualUI.Apply(transform);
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
            var synergy = PartySynergies.Get(_stats.ActivePartySynergy);
            _synergy.text = "SYNERGY: " + synergy.Name + " · " + synergy.Description;
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                int level = _stats.GetCompanionLevel(role);
                bool deployed = _stats.IsCompanionDeployed(role);
                bool locked = level == 0 && (_stage != null ? _stage.CurrentStage : 1) < Companions.UnlockStage(role);
                UpgradeQuote quote = _stats.GetCompanionTrainingQuote(role, _requestedCount);
                _titles[i].text = Companions.Name(role) + (level > 0 ? $" · Lv.{level}" : " · NOT RECRUITED");
                RefreshPower(role, level, quote.Count);
                _train[i].interactable = quote.Count > 0;
                _train[i].GetComponentInChildren<TextMeshProUGUI>().text = locked ? $"UNLOCKS AT STAGE {Companions.UnlockStage(role)}"
                    : level >= Companions.MaxLevel ? "MAX LEVEL"
                    : (quote.Count == 0 ? "NEED GOLD" : level == 0 ? "RECRUIT" : $"UPGRADE +{quote.Count}")
                        + $"\n{BigNumberFormatter.Format(quote.Count > 0 ? quote.Cost : Companions.Cost(role, level))} GOLD";
                _deploy[i].interactable = level > 0 && (deployed || _stats.DeployedCompanionCount < Companions.Capacity);
                _deploy[i].GetComponentInChildren<TextMeshProUGUI>().text = deployed ? "BENCH"
                    : level == 0 ? "NOT OWNED" : _stats.DeployedCompanionCount >= Companions.Capacity ? "PARTY FULL" : "DEPLOY";
                CasualUI.SetButtonTone(_deploy[i], !_deploy[i].interactable ? ButtonTone.Disabled
                    : deployed ? ButtonTone.Success : ButtonTone.Standard);
            }
            _purchaseModeButton.GetComponentInChildren<TextMeshProUGUI>().text = _requestedCount == int.MaxValue ? "BUY: MAX" : $"BUY: x{_requestedCount}";
        }

        private void RefreshPower(CompanionRole role, int level, int count)
        {
            int nextLevel = Mathf.Min(Companions.MaxLevel, level + Mathf.Max(1, count));
            bool maximum = level >= Companions.MaxLevel;
            if (role == CompanionRole.Priest)
            {
                float current = Companions.HealingFraction(level), next = Companions.HealingFraction(nextLevel);
                string health = BigNumberFormatter.Format(_stats.TotalHp * current);
                _values[(int)role].text = current >= 0.15f
                    ? $"HEAL {current:P1} HP · HEALING CAP\n{health} HP per heal"
                    : $"HEAL {current:P1} -> {next:P1} HP\n{health} -> {BigNumberFormatter.Format(_stats.TotalHp * next)} HP per heal";
                return;
            }
            string damage = BigNumberFormatter.Format(level > 0 ? _stats.TotalAtk * Companions.Power(role, level) : BigDouble.Zero);
            string nextDamage = BigNumberFormatter.Format(_stats.TotalAtk * Companions.Power(role, nextLevel));
            _values[(int)role].text = maximum ? $"DAMAGE {damage} per hit\nMAX LEVEL {Companions.MaxLevel}"
                : $"DAMAGE {damage} -> {nextDamage}\nLv.{level} -> Lv.{nextLevel} · per hit";
        }

        public void CyclePurchaseMode()
        {
            _requestedCount = _requestedCount == 1 ? 10 : _requestedCount == 10 ? int.MaxValue : 1;
            Refresh();
        }

        private void Train(CompanionRole role)
        {
            if (_stats != null && _stats.PurchaseCompanionTraining(role, _requestedCount) > 0) SaveSystem.Instance.SaveGame();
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
