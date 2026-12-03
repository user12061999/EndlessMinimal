using System.Collections;
using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Smooth camera shake controller providing juicy feedback on Crits, Berserk activation, and Boss fights.
    /// Cooperates with CameraFollow2D.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        private static CameraShake _instance;
        public static CameraShake Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<CameraShake>();
                return _instance;
            }
        }

        [SerializeField] private Camera _targetCamera;
        private CameraFollow2D _follow;
        private Vector3 _originalPos;
        private float _shakeTimer = 0f;
        private float _shakeDuration = 0f;
        private float _shakeIntensity = 0f;

        public bool IsShaking => _shakeTimer > 0f;
        public Vector3 CurrentShakeOffset { get; private set; } = Vector3.zero;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            if (_targetCamera == null) _targetCamera = Camera.main;
            _follow = GetComponent<CameraFollow2D>();
            if (_targetCamera != null) _originalPos = _targetCamera.transform.position;
        }

        public void Shake(float duration = 0.15f, float intensity = 0.2f)
        {
            _shakeDuration = duration;
            _shakeTimer = duration;
            _shakeIntensity = intensity;
        }

        private void LateUpdate()
        {
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float progress = _shakeDuration > 0f ? _shakeTimer / _shakeDuration : 0f;
                float currentIntensity = _shakeIntensity * progress;

                float offsetX = (Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f) * 2f * currentIntensity;
                float offsetY = (Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f) * 2f * currentIntensity;

                CurrentShakeOffset = new Vector3(offsetX, offsetY, 0f);

                // If CameraFollow2D is NOT attached, apply offset locally
                if (_follow == null && _targetCamera != null)
                {
                    _targetCamera.transform.position = _originalPos + CurrentShakeOffset;
                    if (_shakeTimer <= 0f)
                    {
                        _targetCamera.transform.position = _originalPos;
                    }
                }
            }
            else
            {
                CurrentShakeOffset = Vector3.zero;
            }
        }
    }
}
