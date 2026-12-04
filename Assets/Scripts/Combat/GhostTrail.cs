using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Lightweight afterimage/ghost trail effect for Dash and Berserk modes.
    /// Reuses a bounded set of fading sprites without per-emission coroutines.
    /// </summary>
    public class GhostTrail : MonoBehaviour
    {
        public const int Capacity = 128;
        private sealed class Ghost
        {
            public SpriteRenderer Renderer;
            public Color Color;
            public float Age;
            public float Lifetime;
        }

        [Header("Config")]
        [SerializeField] private float _spawnInterval = 0.04f;
        [SerializeField] private float _ghostLifetime = 0.25f;
        [SerializeField] private Color _normalGhostColor = new Color(0.2f, 0.6f, 1f, 0.5f);
        [SerializeField] private Color _berserkGhostColor = new Color(1f, 0.15f, 0.15f, 0.7f);

        private float _timer = 0f;
        private bool _isEmitting = false;
        private bool _isBerserk = false;
        private readonly Ghost[] _ghosts = new Ghost[Capacity];
        private readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(32);
        private GameObject _root;
        private int _next;
        public int PooledGhostCount { get; private set; }
        public int ActiveGhostCount
        {
            get
            {
                int count = 0;
                foreach (var ghost in _ghosts)
                    if (ghost != null && ghost.Renderer != null && ghost.Renderer.enabled) count++;
                return count;
            }
        }

        public bool IsEmitting
        {
            get => _isEmitting;
            set => _isEmitting = value;
        }

        public bool IsBerserk
        {
            get => _isBerserk;
            set => _isBerserk = value;
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            foreach (var ghost in _ghosts)
            {
                if (ghost == null || ghost.Renderer == null || !ghost.Renderer.enabled) continue;
                ghost.Age += dt;
                Color color = ghost.Color;
                color.a *= 1f - Mathf.Clamp01(ghost.Age / ghost.Lifetime);
                ghost.Renderer.color = color;
                if (ghost.Age >= ghost.Lifetime) ghost.Renderer.enabled = false;
            }
            if (!_isEmitting || dt == 0f) return;

            _timer += dt;
            if (_timer >= Mathf.Max(0.01f, _spawnInterval))
            {
                _timer = 0f;
                EmitGhost();
            }
        }

        private void EmitGhost()
        {
            GetComponentsInChildren(false, _renderers);
            Color tint = _isBerserk ? _berserkGhostColor : _normalGhostColor;

            for (int i = 0; i < _renderers.Count; i++)
            {
                var sr = _renderers[i];
                if (sr == null || sr.sprite == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                Ghost ghost = _ghosts[_next];
                if (ghost == null || ghost.Renderer == null)
                {
                    if (_root == null)
                    {
                        _root = new GameObject("[GhostTrail] " + name);
                        SceneManager.MoveGameObjectToScene(_root, gameObject.scene);
                        _root.hideFlags = HideFlags.DontSaveInEditor;
                        var sourceGroup = GetComponentInParent<SortingGroup>();
                        if (sourceGroup != null)
                        {
                            var group = _root.AddComponent<SortingGroup>();
                            group.sortingLayerID = sourceGroup.sortingLayerID;
                            group.sortingOrder = sourceGroup.sortingOrder - 1;
                        }
                    }
                    var ghostObject = new GameObject("GhostFrame");
                    ghostObject.transform.SetParent(_root.transform, false);
                    ghostObject.hideFlags = HideFlags.DontSaveInEditor;
                    ghost = new Ghost { Renderer = ghostObject.AddComponent<SpriteRenderer>() };
                    if (_ghosts[_next] == null) PooledGhostCount++;
                    _ghosts[_next] = ghost;
                }
                _next = (_next + 1) % Capacity;
                ghost.Color = tint;
                ghost.Age = 0f;
                ghost.Lifetime = Mathf.Max(0.01f, _ghostLifetime);
                var ghostSr = ghost.Renderer;
                ghostSr.transform.SetPositionAndRotation(sr.transform.position, sr.transform.rotation);
                ghostSr.transform.localScale = sr.transform.lossyScale;
                ghostSr.sprite = sr.sprite;
                ghostSr.color = tint;
                ghostSr.sortingLayerID = sr.sortingLayerID;
                ghostSr.sortingOrder = sr.sortingOrder - 1;
                ghostSr.flipX = sr.flipX;
                ghostSr.flipY = sr.flipY;
                ghostSr.enabled = true;
            }
        }

        private void OnDisable()
        {
            _timer = 0f;
            foreach (var ghost in _ghosts)
                if (ghost != null && ghost.Renderer != null) ghost.Renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_root == null) return;
            if (Application.isPlaying) Destroy(_root);
            else DestroyImmediate(_root);
        }
    }
}
