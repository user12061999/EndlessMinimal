using System;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Animation
{
    /// <summary>
    /// Ultra-lightweight sprite frame animator replacing Unity's Animator for mobs.
    /// Supports centralized updates from EnemyManager to minimize CPU overhead.
    /// Implements IPoolable to automatically reset frame state on spawn.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SimpleSpriteAnimator : MonoBehaviour, IPoolable
    {
        [Header("Data")]
        [SerializeField] private SpriteAnimationData _animationData;
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Header("Config")]
        [SerializeField] private string _defaultClip = "Walk";
        [SerializeField] private bool _useCentralizedUpdate = true;
        [SerializeField] private bool _playOnEnable = true;

        private SpriteAnimationClipData _currentClip;
        private int _currentFrameIndex = 0;
        private float _frameTimer = 0f;
        private bool _isPlaying = false;
        private bool _isFinished = false;

        public event Action<string> OnAnimationFinished;
        public event Action<int> OnFrameChanged;

        public bool IsPlaying => _isPlaying;
        public bool IsFinished => _isFinished;
        public string CurrentClipName => _currentClip != null ? _currentClip.clipName : string.Empty;
        public SpriteAnimationData AnimationData
        {
            get => _animationData;
            set => _animationData = value;
        }

        public bool UseCentralizedUpdate
        {
            get => _useCentralizedUpdate;
            set => _useCentralizedUpdate = value;
        }

        public SpriteRenderer SpriteRenderer
        {
            get => _spriteRenderer != null ? _spriteRenderer : (_spriteRenderer = GetComponent<SpriteRenderer>());
            set => _spriteRenderer = value;
        }

        private void Awake()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            if (_playOnEnable && !string.IsNullOrEmpty(_defaultClip))
            {
                Play(_defaultClip, true);
            }
        }

        private void Update()
        {
            // If centralized update is disabled, tick independently
            if (!_useCentralizedUpdate)
            {
                ManualUpdate(Time.deltaTime);
            }
        }

        /// <summary>
        /// Centralized update loop called from EnemyManager.Update() for 100+ mobs at once.
        /// </summary>
        public void ManualUpdate(float deltaTime)
        {
            if (!_isPlaying || _currentClip == null || _currentClip.frames == null || _currentClip.frames.Length == 0)
            {
                return;
            }

            if (_isFinished) return;

            float frameDuration = 1f / Mathf.Max(1f, _currentClip.frameRate);
            _frameTimer += deltaTime;

            while (_frameTimer >= frameDuration)
            {
                _frameTimer -= frameDuration;
                AdvanceFrame();
            }
        }

        private void AdvanceFrame()
        {
            int totalFrames = _currentClip.frames.Length;
            int nextFrame = _currentFrameIndex + 1;

            if (nextFrame >= totalFrames)
            {
                if (_currentClip.loop)
                {
                    _currentFrameIndex = 0;
                }
                else
                {
                    _currentFrameIndex = totalFrames - 1;
                    _isFinished = true;
                    _isPlaying = false;
                    ApplyCurrentFrame();
                    OnAnimationFinished?.Invoke(_currentClip.clipName);
                    return;
                }
            }
            else
            {
                _currentFrameIndex = nextFrame;
            }

            ApplyCurrentFrame();
            OnFrameChanged?.Invoke(_currentFrameIndex);
        }

        public void Play(string clipName, bool restartIfSame = false)
        {
            if (_animationData == null)
            {
                Debug.LogWarning($"[SimpleSpriteAnimator] AnimationData missing on '{name}'!");
                return;
            }

            if (!restartIfSame && _currentClip != null && _currentClip.clipName.Equals(clipName, StringComparison.OrdinalIgnoreCase) && _isPlaying)
            {
                return;
            }

            if (!_animationData.TryGetClip(clipName, out var clip))
            {
                Debug.LogWarning($"[SimpleSpriteAnimator] Clip '{clipName}' not found in data on '{name}'!");
                return;
            }

            _currentClip = clip;
            _currentFrameIndex = 0;
            _frameTimer = 0f;
            _isPlaying = true;
            _isFinished = false;

            ApplyCurrentFrame();
        }

        public void Stop()
        {
            _isPlaying = false;
            _isFinished = false;
            _currentFrameIndex = 0;
            _frameTimer = 0f;
        }

        public void Pause()
        {
            _isPlaying = false;
        }

        public void Resume()
        {
            if (!_isFinished)
            {
                _isPlaying = true;
            }
        }

        private void ApplyCurrentFrame()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (_spriteRenderer != null && _currentClip != null && _currentClip.frames != null)
            {
                if (_currentFrameIndex >= 0 && _currentFrameIndex < _currentClip.frames.Length)
                {
                    _spriteRenderer.sprite = _currentClip.frames[_currentFrameIndex];
                }
            }
        }

        #region IPoolable

        public void OnSpawn()
        {
            _frameTimer = 0f;
            _currentFrameIndex = 0;
            _isFinished = false;
            if (!string.IsNullOrEmpty(_defaultClip))
            {
                Play(_defaultClip, true);
            }
        }

        public void OnDespawn()
        {
            _isPlaying = false;
            _isFinished = false;
            _frameTimer = 0f;
            _currentFrameIndex = 0;
        }

        #endregion
    }
}
