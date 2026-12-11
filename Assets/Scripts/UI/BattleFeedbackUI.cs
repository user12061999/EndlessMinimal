using BerserkIdle.Combat;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public class BattleFeedbackUI : MonoBehaviour
    {
        private static BattleFeedbackUI _instance;
        private TextMeshProUGUI _label;
        private CanvasGroup _group;
        private Sequence _sequence;
        private HeroController _hero;
        private HeroCombat _combat;
        private StageManager _stage;
        private void Start()
        {
            _instance = this;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.anchoredPosition = new Vector2(0, 1400);
            rect.sizeDelta = new Vector2(650, 74);
            var image = gameObject.AddComponent<Image>();
            CasualUI.SurfaceImage(image, true);
            image.raycastTarget = false;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false; _group.interactable = false; _group.alpha = 0;
            _label = new GameObject("FeedbackText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _label.transform.SetParent(transform, false);
            _label.gameObject.layer = gameObject.layer;
            _label.rectTransform.anchorMin = Vector2.zero; _label.rectTransform.anchorMax = Vector2.one;
            _label.rectTransform.offsetMin = new Vector2(16, 8); _label.rectTransform.offsetMax = new Vector2(-16, -8);
            _label.font = CombatPresentation.Current != null ? CombatPresentation.Current.headingFont : TMP_Settings.defaultFontAsset;
            _label.fontSize = 32; _label.fontSizeMin = 22; _label.fontSizeMax = 32; _label.enableAutoSizing = true;
            _label.alignment = TextAlignmentOptions.Center; _label.raycastTarget = false;
            _hero = FindObjectOfType<HeroController>();
            _combat = _hero != null ? _hero.GetComponent<HeroCombat>() : null;
            _stage = StageManager.Instance;
            if (_hero != null) { _hero.OnBerserkStateChanged += Berserk; _hero.OnDodgeCounterattackReady += Dodge; }
            if (_combat != null) _combat.OnComboChanged += Combo;
            if (_stage != null) _stage.OnBossFightEnded += BossEnded;
        }

        public static void Show(string message, bool positive = true)
        {
            if (_instance == null || !_instance.isActiveAndEnabled || _instance._group == null) return;
            var view = _instance;
            view._sequence?.Kill();
            view._label.text = message;
            view._label.color = positive ? CasualUI.Gold : CasualUI.Mint;
            view._group.alpha = 0;
            view.transform.localScale = Vector3.one * 0.93f;
            view._sequence = DOTween.Sequence().SetUpdate(true)
                .Append(view._group.DOFade(1, 0.12f))
                .Join(view.transform.DOScale(1, 0.2f).SetEase(Ease.OutBack))
                .AppendInterval(0.95f).Append(view._group.DOFade(0, 0.2f));
        }
        public static void Dismiss()
        {
            if (_instance == null) return;
            _instance._sequence?.Kill();
            _instance._sequence = null;
            if (_instance._group != null) _instance._group.alpha = 0f;
            _instance.transform.localScale = Vector3.one;
        }
        private void Berserk(bool enabled) { if (enabled) Show("BERSERK UNLEASHED"); }
        private void Dodge() => Show(_combat != null && _combat.IsPerfectCounterattack
            ? "PERFECT DODGE!  NEXT STRIKE +100%" : "DODGE!  NEXT STRIKE +50%", _combat != null && _combat.IsPerfectCounterattack);
        private void Combo() { if (_combat.ShowingFinisher) Show("FINISHER!  ARMOR BREAK"); }
        private void BossEnded(int stage, bool victory) { if (victory) Show("STAGE " + stage + " CLEAR!"); }
        private void OnDisable() { if (_instance == this) Dismiss(); }
        private void OnDestroy()
        {
            _sequence?.Kill();
            if (_hero != null) { _hero.OnBerserkStateChanged -= Berserk; _hero.OnDodgeCounterattackReady -= Dodge; }
            if (_combat != null) _combat.OnComboChanged -= Combo;
            if (_stage != null) _stage.OnBossFightEnded -= BossEnded;
            if (_instance == this) _instance = null;
        }
    }
}
