using DG.Tweening;
using UnityEngine;

namespace BerserkIdle.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public class UIPanelMotion : MonoBehaviour
    {
        private CanvasGroup _group;
        private Tween _fade, _scale;
        private Transform _card;

        public bool IsAnimating => (_fade.IsActive() && _fade.IsPlaying())
            || (_scale.IsActive() && _scale.IsPlaying());

        public static void Reveal(GameObject panel, bool modal = false)
        {
            if (panel == null || !Application.isPlaying || !panel.activeInHierarchy) return;
            CasualUI.Apply(panel.transform);
            var motion = panel.GetComponent<UIPanelMotion>();
            if (motion == null) motion = panel.AddComponent<UIPanelMotion>();
            motion.Play(modal);
        }

        private void Play(bool modal)
        {
            ResetMotion();
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (_group == null) return;
            _group.alpha = 0.4f;
            _fade = _group.DOFade(1f, 0.16f).SetEase(Ease.OutQuad).SetUpdate(true);
            if (!modal) return;
            _card = transform.Find("Card");
            if (_card == null) _card = transform;
            _card.localScale = Vector3.one * 0.96f;
            _scale = _card.DOScale(1f, 0.2f).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void ResetMotion()
        {
            _fade?.Kill(); _scale?.Kill();
            _group = GetComponent<CanvasGroup>();
            if (_group != null) _group.alpha = 1f;
            if (_card != null) _card.localScale = Vector3.one;
        }
        private void OnDisable() => ResetMotion();
        private void OnDestroy() => ResetMotion();
    }
}
