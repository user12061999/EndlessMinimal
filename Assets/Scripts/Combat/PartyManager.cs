using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;
using BerserkIdle.Skills;

namespace BerserkIdle.Combat
{
    /// <summary>Owns the two support slots. Companions share the leader's survival and follow on foot.</summary>
    public class PartyManager : MonoBehaviour
    {
        private readonly CompanionController[] _companions = new CompanionController[Companions.Count];
        private StatManager _stats;
        private HeroController _hero;
        private SkillVisuals _visuals;

        public int ActiveCount => _stats != null ? _stats.DeployedCompanionCount : 0;
        public CompanionController GetCompanion(CompanionRole role) => Companions.IsValid(role) ? _companions[(int)role] : null;

        private void Start()
        {
            Initialize(GetComponent<HeroController>(), StatManager.Instance);
        }

        public void Initialize(HeroController hero, StatManager stats)
        {
            if (_stats != null) _stats.OnPartyChanged -= RefreshParty;
            _hero = hero;
            _stats = stats;
            if (_stats != null) _stats.OnPartyChanged += RefreshParty;
            _visuals = GetComponent<SkillVisuals>() ?? gameObject.AddComponent<SkillVisuals>();
            RefreshParty();
        }

        public void RefreshParty()
        {
            if (_stats == null || _hero == null) return;
            int slot = 0;
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                bool deployed = _stats.IsCompanionDeployed(role);
                if (deployed && _companions[i] == null)
                {
                    var prefab = Resources.Load<CompanionController>("Party/" + role);
                    if (prefab == null) { Debug.LogError("Missing companion prefab: " + role); continue; }
                    var companion = Instantiate(prefab, transform);
                    companion.transform.SetParent(null, true);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(companion.gameObject, gameObject.scene);
                    _companions[i] = companion;
                }
                if (_companions[i] == null) continue;
                _companions[i].gameObject.SetActive(deployed);
                if (deployed) _companions[i].Configure(role, slot++, _hero, _stats, _visuals);
                else _companions[i].CancelAction();
            }
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (_hero == null || _stats == null) return;
            foreach (var companion in _companions)
                if (companion != null && companion.gameObject.activeSelf) companion.Tick(deltaTime);
        }

        private void OnDestroy()
        {
            if (_stats != null) _stats.OnPartyChanged -= RefreshParty;
            foreach (var companion in _companions)
                if (companion != null) Destroy(companion.gameObject);
        }
    }
}
