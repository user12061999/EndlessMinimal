using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace BerserkIdle.Combat
{
    /// <summary>Reused by pooled elites and bosses; driven by the centralized enemy loop.</summary>
    public class EnemyIntentView : MonoBehaviour
    {
        private const int Segments = 48;
        private readonly Vector3[] _points = new Vector3[Segments];
        private LineRenderer _ring;
        private TextMeshPro _label;
        private Material _material;
        private SpriteRenderer _sprite;

        private void Awake()
        {
            _sprite = GetComponent<SpriteRenderer>();
            var ringObject = new GameObject("Combat Intent Ring");
            ringObject.transform.SetParent(transform, false);
            _ring = ringObject.AddComponent<LineRenderer>();
            _material = new Material(Shader.Find("Sprites/Default"));
            _ring.sharedMaterial = _material;
            _ring.useWorldSpace = true;
            _ring.loop = true;
            _ring.positionCount = Segments;
            _ring.startWidth = _ring.endWidth = 0.055f;
            _ring.sortingOrder = 490;
            _ring.shadowCastingMode = ShadowCastingMode.Off;
            _ring.receiveShadows = false;
            var labelObject = new GameObject("Combat Intent Label");
            labelObject.transform.SetParent(transform, false);
            _label = labelObject.AddComponent<TextMeshPro>();
            _label.font = TMP_Settings.defaultFontAsset;
            _label.fontSize = 2.6f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.enableWordWrapping = false;
            _label.rectTransform.sizeDelta = new Vector2(7f, 0.7f);
            _label.GetComponent<MeshRenderer>().sortingOrder = 600;
            Hide();
        }

        public void Refresh(EnemyController enemy, Vector2 heroPosition)
        {
            bool charging = enemy.IsWindingUp;
            bool exposed = enemy.VulnerabilityRemaining > 0f;
            bool trait = enemy.IsBoss && enemy.Trait != BossTrait.None;
            if (enemy.IsDead || (!enemy.IsElite && !charging && !exposed && !trait)) { Hide(); return; }

            Color color = charging ? new Color(1f, 0.25f, 0.15f)
                : exposed ? new Color(1f, 0.85f, 0.25f)
                : trait && enemy.Trait == BossTrait.Bulwark ? new Color(0.45f, 0.8f, 1f)
                : trait && enemy.Trait == BossTrait.Blooddrinker ? new Color(0.85f, 0.35f, 0.7f)
                : trait ? new Color(1f, 0.5f, 0.25f)
                : enemy.Affix == EliteAffix.Armored ? new Color(0.45f, 0.8f, 1f)
                : enemy.Affix == EliteAffix.Frenzied ? new Color(1f, 0.4f, 0.3f)
                : new Color(0.45f, 1f, 0.6f);
            Vector2 center = charging ? enemy.HeavyAttackCenter : enemy.Position;
            float radius = charging ? EnemyController.HeavyAttackRadius : 0.8f;
            float urgency = charging
                ? 1f - Mathf.Clamp01(enemy.WindupRemaining / Mathf.Max(0.01f, enemy.WindupDuration))
                : 0f;
            if (charging)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f + urgency * Mathf.PI);
                color = Color.Lerp(color, new Color(1f, 0.72f, 0.18f), urgency * 0.8f);
                _ring.startWidth = _ring.endWidth = 0.045f + urgency * 0.075f + pulse * 0.015f;
            }
            else
            {
                _ring.startWidth = _ring.endWidth = 0.055f;
            }
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                _points[i] = new Vector3(center.x + Mathf.Cos(angle) * radius,
                    BattleLane.GroundY + Mathf.Sin(angle) * radius * 0.08f, -0.05f);
            }
            _ring.SetPositions(_points);
            _ring.startColor = _ring.endColor = color;
            _ring.enabled = true;
            _label.gameObject.SetActive(true);
            _label.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.x)),
                1f / Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y)), 1f);
            // Baked frames have generous transparent padding above the visible character.
            float topOffset = _sprite != null && _sprite.sprite != null ? _sprite.bounds.max.y - enemy.Position.y : 2.5f;
            float labelX = enemy.Position.x;
            if (charging)
            {
                // Keep the windup callout clear of the boss's health bar and on the side away from the hero.
                float direction = heroPosition.x <= center.x ? 1f : -1f;
                labelX = center.x + direction * radius * 0.55f;
            }
            _label.transform.position = new Vector3(labelX,
                enemy.Position.y + Mathf.Max(0.8f, topOffset * 0.45f) + 0.92f, -0.1f);
            _label.color = color;
            _label.text = charging ? $"CHARGING {enemy.WindupRemaining:F1}s"
                : exposed ? $"EXPOSED +{enemy.VulnerabilityBonus:P0}"
                : trait && enemy.SlamHealRemaining > 0f ? "BLOOD DRAIN"
                : trait && enemy.Trait == BossTrait.Bulwark ? enemy.IsGuarded ? "BULWARK · ARMORED" : "GUARD BROKEN"
                : trait ? BossTraits.Name(enemy.Trait)
                : enemy.AffixName;
        }

        public void Hide()
        {
            if (_ring != null) _ring.enabled = false;
            if (_label != null) _label.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
