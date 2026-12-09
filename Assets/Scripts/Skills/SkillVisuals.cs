using UnityEngine;
using UnityEngine.Rendering;

namespace BerserkIdle.Skills
{
    /// <summary>Reuses a small set of world-space pulses to make skill casts visible.</summary>
    public class SkillVisuals : MonoBehaviour
    {
        private sealed class Pulse
        {
            public LineRenderer Line;
            public float Age;
            public float Duration;
            public float Radius;
            public Color Color;
        }

        private const int Capacity = 6;
        private const int Segments = 48;
        public const float BossImpactDuration = 0.42f;
        private readonly Pulse[] _pulses = new Pulse[Capacity];
        private readonly Vector3[] _points = new Vector3[Segments];
        private Material _material;
        private int _next;

        private void Awake()
        {
            if (_pulses[0] != null) return;
            _material = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < Capacity; i++)
            {
                var go = new GameObject("Skill Pulse " + i);
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _material;
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = Segments;
                line.startWidth = line.endWidth = 0.065f;
                line.numCornerVertices = 2;
                line.alignment = LineAlignment.View;
                line.sortingOrder = 500;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _pulses[i] = new Pulse { Line = line };
            }
        }

        public void Play(SkillDataSO skill, Vector2 origin, float radius)
        {
            if (Application.isPlaying)
                BerserkIdle.Combat.CombatEffects.Emit((BerserkIdle.UI.CombatEffect)((int)skill.skillType + 2), origin + Vector2.up * 0.65f);
            PlayPulse(origin, skill.skillType == SkillType.BloodRush ? 1.4f : radius,
                skill.skillThemeColor, skill.skillType == SkillType.BloodRush ? 0.7f : 0.5f,
                skill.skillType == SkillType.BladeStorm);
        }

        public void PlayBurst(Vector2 origin, float radius, Color color)
        {
            PlayPulse(origin, radius, color, 0.45f, false);
        }

        public void PlayBossImpact(Vector2 origin, float radius)
        {
            if (Application.isPlaying) BerserkIdle.Combat.CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Slam, origin, 1.4f);
            PlayPulse(origin, radius, new Color(1f, 0.36f, 0.08f), BossImpactDuration, false, 0f);
        }

        private void PlayPulse(Vector2 origin, float radius, Color color, float duration, bool jagged, float heightOffset = 0.08f)
        {
            if (_pulses[0] == null) Awake();
            Pulse pulse = _pulses[_next];
            _next = (_next + 1) % Capacity;
            pulse.Age = 0;
            pulse.Duration = duration;
            pulse.Radius = Mathf.Max(0.5f, radius);
            pulse.Color = color;
            pulse.Line.transform.position = new Vector3(origin.x, origin.y + heightOffset, -0.05f);
            SetPulseScale(pulse, pulse.Radius * 0.15f);
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2 / Segments;
                float shape = jagged && i % 6 != 0 ? 0.6f : 1f;
                _points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * shape;
            }
            pulse.Line.SetPositions(_points);
            pulse.Line.startColor = pulse.Line.endColor = pulse.Color;
            pulse.Line.enabled = true;
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            foreach (Pulse pulse in _pulses)
            {
                if (!pulse.Line.enabled) continue;
                pulse.Age += Mathf.Max(0, deltaTime);
                float progress = Mathf.Clamp01(pulse.Age / pulse.Duration);
                SetPulseScale(pulse, pulse.Radius * Mathf.Lerp(0.15f, 1, progress));
                Color color = pulse.Color;
                color.a *= (1 - progress) * 0.9f;
                pulse.Line.startColor = pulse.Line.endColor = color;
                if (progress >= 1) pulse.Line.enabled = false;
            }
        }

        private static void SetPulseScale(Pulse pulse, float radius)
        {
            pulse.Line.transform.localScale = new Vector3(radius, radius * 0.08f, 1f);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
