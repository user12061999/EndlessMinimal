using BerserkIdle.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace BerserkIdle.Combat
{
    /// <summary>Small, bounded pools of Epic Toon particles adapted to the side-view camera.</summary>
    public class CombatEffects : MonoBehaviour
    {
        private sealed class Effect
        {
            public CombatEffect Kind;
            public GameObject Root;
            public ParticleSystem[] Particles;
            public float Remaining;
        }
        public const int Capacity = 24;
        private readonly Effect[] _pool = new Effect[Capacity];
        private int _count;
        private float _hitThrottle;
        public int PooledCount => _count;
        public int ActiveCount
        {
            get { int count = 0; for (int i = 0; i < _count; i++) if (_pool[i].Root.activeSelf) count++; return count; }
        }

        public static void Emit(CombatEffect kind, Vector2 position, float scale = 1f)
        {
            var skills = BerserkIdle.Skills.SkillManager.Instance;
            var effects = skills != null ? skills.GetComponent<CombatEffects>() : null;
            if (effects != null) effects.Play(kind, position, scale);
        }

        public void Play(CombatEffect kind, Vector2 position, float scale = 1f)
        {
            if (!isActiveAndEnabled) return;
            var data = CombatPresentation.Current;
            int index = (int)kind;
            if (data == null || index < 0 || index >= data.effects.Length || data.effects[index] == null) return;
            if (kind == CombatEffect.Hit && _hitThrottle > 0) return;
            if (kind == CombatEffect.Hit) _hitThrottle = 0.065f;
            Effect chosen = null;
            int matching = 0;
            for (int i = 0; i < _count; i++)
            {
                var entry = _pool[i];
                if (entry.Kind != kind) continue;
                matching++;
                if (!entry.Root.activeSelf) { chosen = entry; break; }
                if (chosen == null || entry.Remaining < chosen.Remaining) chosen = entry;
            }
            if ((chosen == null || chosen.Root.activeSelf && matching < 2) && _count < Capacity)
            {
                var root = Instantiate(data.effects[index], transform);
                root.name = "EpicFX_" + kind;
                root.SetActive(false);
                foreach (var behavior in root.GetComponentsInChildren<MonoBehaviour>(true)) behavior.enabled = false;
                foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
                foreach (var audio in root.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
                var particles = root.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var system in particles)
                {
                    var main = system.main;
                    main.loop = false;
                    main.stopAction = ParticleSystemStopAction.None;
                    main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                    main.maxParticles = Mathf.Min(64, main.maxParticles);
                    var renderer = system.GetComponent<ParticleSystemRenderer>();
                    renderer.sortingOrder = 350;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                chosen = new Effect { Kind = kind, Root = root, Particles = particles };
                _pool[_count++] = chosen;
            }
            if (chosen == null) return;
            foreach (var particle in chosen.Particles) particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            chosen.Root.transform.SetPositionAndRotation(new Vector3(position.x, position.y, -0.1f), Quaternion.identity);
            float configured = index < data.effectScales.Length ? data.effectScales[index] : 0.5f;
            chosen.Root.transform.localScale = Vector3.one * configured * Mathf.Clamp(scale, 0.2f, 2f);
            chosen.Root.SetActive(true);
            foreach (var particle in chosen.Particles) particle.Play(false);
            chosen.Remaining = 2f;
        }

        private void Update() => Tick(Time.deltaTime);
        public void Tick(float deltaTime)
        {
            float dt = Mathf.Max(0, deltaTime);
            _hitThrottle = Mathf.Max(0, _hitThrottle - dt);
            for (int i = 0; i < _count; i++)
            {
                var effect = _pool[i];
                if (!effect.Root.activeSelf) continue;
                effect.Remaining -= dt;
                if (effect.Remaining > 0f) continue;
                foreach (var particle in effect.Particles) particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                effect.Root.SetActive(false);
            }
        }
        private void OnDisable()
        {
            for (int i = 0; i < _count; i++) if (_pool[i].Root != null) _pool[i].Root.SetActive(false);
        }
    }
}
