using System;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Pooled physical gold coin that pops out on enemy kill and flies towards the top-left HUD.
    /// Provides addictive tactile reward feedback.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class GoldCoinDrop : MonoBehaviour, IPoolable
    {
        [Header("Config")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private float _popDuration = 0.25f;
        [SerializeField] private float _flyDuration = 0.45f;

        private BigDouble _rewardValue = 1;
        private Vector3 _startPos;
        private Vector3 _popTargetPos;
        private Vector3 _hudTargetPos;
        private float _elapsed = 0f;
        private int _phase = 0; // 0 = Pop, 1 = Fly to HUD

        private void Awake()
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Setup(BigDouble goldValue, Vector3 spawnPos, Vector3 hudWorldPos)
        {
            _rewardValue = goldValue;
            _startPos = spawnPos;
            _hudTargetPos = hudWorldPos;
            transform.position = spawnPos;

            // Random pop burst
            float popAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float popDist = UnityEngine.Random.Range(0.6f, 1.2f);
            _popTargetPos = spawnPos + new Vector3(Mathf.Cos(popAngle), Mathf.Sin(popAngle) + 0.5f, 0f) * popDist;

            _elapsed = 0f;
            _phase = 0;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;

            if (_phase == 0)
            {
                // Pop arc
                float t = Mathf.Clamp01(_elapsed / _popDuration);
                transform.position = Vector3.Lerp(_startPos, _popTargetPos, t);

                if (t >= 1f)
                {
                    _phase = 1;
                    _elapsed = 0f;
                    _startPos = transform.position;
                }
            }
            else if (_phase == 1)
            {
                // Accelerate fly towards HUD
                float t = Mathf.Clamp01(_elapsed / _flyDuration);
                float easeIn = t * t * t; // Smooth cubic acceleration
                transform.position = Vector3.Lerp(_startPos, _hudTargetPos, easeIn);

                // Shrink slightly as it enters HUD
                transform.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.4f, easeIn);

                if (t >= 1f)
                {
                    // Reached HUD
                    PoolManager.Instance.Despawn(gameObject);
                }
            }
        }

        #region IPoolable

        public void OnSpawn()
        {
            transform.localScale = Vector3.one;
            _elapsed = 0f;
            _phase = 0;
        }

        public void OnDespawn()
        {
            _elapsed = 0f;
            _phase = 0;
        }

        #endregion
    }
}
