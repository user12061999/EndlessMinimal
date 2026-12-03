using System.Collections;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Lightweight afterimage/ghost trail effect for Dash and Berserk modes.
    /// Emits fading ghost sprites from the object pool.
    /// </summary>
    public class GhostTrail : MonoBehaviour
    {
        [Header("Config")]
        [SerializeField] private float _spawnInterval = 0.04f;
        [SerializeField] private float _ghostLifetime = 0.25f;
        [SerializeField] private Color _normalGhostColor = new Color(0.2f, 0.6f, 1f, 0.5f);
        [SerializeField] private Color _berserkGhostColor = new Color(1f, 0.15f, 0.15f, 0.7f);

        private float _timer = 0f;
        private bool _isEmitting = false;
        private bool _isBerserk = false;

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

        private void Update()
        {
            if (!_isEmitting) return;

            _timer += Time.deltaTime;
            if (_timer >= _spawnInterval)
            {
                _timer = 0f;
                EmitGhost();
            }
        }

        private void EmitGhost()
        {
            var renderers = GetComponentsInChildren<SpriteRenderer>();
            if (renderers == null || renderers.Length == 0) return;

            Color tint = _isBerserk ? _berserkGhostColor : _normalGhostColor;

            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];
                if (sr == null || sr.sprite == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

                // Spawn a simple ghost GameObject
                GameObject ghostGo = new GameObject("GhostFrame");
                ghostGo.transform.position = sr.transform.position;
                ghostGo.transform.rotation = sr.transform.rotation;
                ghostGo.transform.localScale = sr.transform.lossyScale;

                var ghostSr = ghostGo.AddComponent<SpriteRenderer>();
                ghostSr.sprite = sr.sprite;
                ghostSr.color = tint;
                ghostSr.sortingLayerID = sr.sortingLayerID;
                ghostSr.sortingOrder = sr.sortingOrder - 1;
                ghostSr.flipX = sr.flipX;
                ghostSr.flipY = sr.flipY;

                StartCoroutine(FadeAndDestroy(ghostGo, ghostSr, tint, _ghostLifetime));
            }
        }

        private IEnumerator FadeAndDestroy(GameObject ghostGo, SpriteRenderer sr, Color startColor, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                if (sr != null)
                {
                    Color c = startColor;
                    c.a = Mathf.Lerp(startColor.a, 0f, t);
                    sr.color = c;
                }
                yield return null;
            }

            if (ghostGo != null)
            {
                Destroy(ghostGo);
            }
        }
    }
}
