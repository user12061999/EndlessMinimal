using System.Collections;
using UnityEngine;
using TMPro;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// World-space pooled damage text renderer using 3D TextMeshPro.
    /// Avoids Canvas UI rebuilds to guarantee high performance with hundreds of active popups.
    /// </summary>
    [RequireComponent(typeof(TextMeshPro))]
    public class DamagePopup : MonoBehaviour, IPoolable
    {
        [Header("References")]
        [SerializeField] private TextMeshPro _textMesh;

        [Header("Animation Config")]
        [SerializeField] private float _lifetime = 0.65f;
        [SerializeField] private float _moveSpeedY = 2.2f;
        [SerializeField] private float _horizontalDrift = 0.5f;

        [Header("Visual Config")]
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _critColor = new Color(1f, 0.35f, 0.1f, 1f); // Vibrant Orange-Red
        [SerializeField] private float _normalFontSize = 4.5f;
        [SerializeField] private float _critFontSize = 6.2f;

        private float _elapsed = 0f;
        private Vector3 _velocity;
        private Color _baseColor;
        private Vector3 _initialScale;
        private bool _isActive = false;

        private void Awake()
        {
            if (_textMesh == null)
            {
                _textMesh = GetComponent<TextMeshPro>();
            }
            _initialScale = transform.localScale;
        }

        public void Setup(BigDouble damage, bool isCritical, Vector3 position)
        {
            transform.position = position + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.2f, 0.5f), 0f);
            
            // Random horizontal drift direction
            float driftX = Random.Range(-_horizontalDrift, _horizontalDrift);
            _velocity = new Vector3(driftX, _moveSpeedY, 0f);

            if (_textMesh == null) _textMesh = GetComponent<TextMeshPro>();

            string formattedValue = BigNumberFormatter.Format(damage);
            if (isCritical)
            {
                _textMesh.text = $"CRIT! {formattedValue}";
                _textMesh.fontSize = _critFontSize;
                _baseColor = _critColor;
                transform.localScale = _initialScale * 1.35f;
            }
            else
            {
                _textMesh.text = formattedValue;
                _textMesh.fontSize = _normalFontSize;
                _baseColor = _normalColor;
                transform.localScale = _initialScale;
            }

            _textMesh.color = _baseColor;
            _elapsed = 0f;
            _isActive = true;
        }

        private void Update()
        {
            if (!_isActive) return;

            _elapsed += Time.deltaTime;

            // Move upwards
            transform.position += _velocity * Time.deltaTime;
            _velocity.y = Mathf.Max(0.5f, _velocity.y - Time.deltaTime * 2.0f); // Slight deceleration

            // Scale punch effect (shrink back to normal)
            if (transform.localScale.x > _initialScale.x)
            {
                transform.localScale = Vector3.MoveTowards(transform.localScale, _initialScale, Time.deltaTime * 3f);
            }

            // Fade out towards the end
            float fadeStart = _lifetime * 0.6f;
            if (_elapsed > fadeStart)
            {
                float alpha = Mathf.Clamp01(1f - ((_elapsed - fadeStart) / (_lifetime - fadeStart)));
                Color c = _baseColor;
                c.a = alpha;
                _textMesh.color = c;
            }

            if (_elapsed >= _lifetime)
            {
                _isActive = false;
                PoolManager.Instance.Despawn(gameObject);
            }
        }

        #region IPoolable

        public void OnSpawn()
        {
            _elapsed = 0f;
            _isActive = true;
            transform.localScale = _initialScale;
            if (_textMesh != null)
            {
                _textMesh.alpha = 1f;
            }
        }

        public void OnDespawn()
        {
            _isActive = false;
            _elapsed = 0f;
        }

        #endregion
    }
}
