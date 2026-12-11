using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BerserkIdle.Combat;

namespace BerserkIdle.UI
{
    [DisallowMultipleComponent]
    public class UIPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Button _button;
        private Tween _motion;
        private void Awake() => _button = GetComponent<Button>();
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || _button == null || !_button.IsInteractable()) return;
            AudioManager.Play(AudioCue.UiClick);
            Animate(0.96f, 0.07f, Ease.OutQuad);
        }
        public void OnPointerUp(PointerEventData data) => Animate(1f, 0.16f, Ease.OutBack);
        public void OnPointerExit(PointerEventData data) => Animate(1f, 0.12f, Ease.OutQuad);
        private void Animate(float scale, float duration, Ease ease)
        {
            if (!isActiveAndEnabled) return;
            _motion?.Kill();
            _motion = transform.DOScale(scale, duration).SetEase(ease).SetUpdate(true);
        }
        private void OnDisable()
        {
            _motion?.Kill();
            _motion = null;
            transform.localScale = Vector3.one;
        }
        private void OnDestroy() => _motion?.Kill();
    }
}
