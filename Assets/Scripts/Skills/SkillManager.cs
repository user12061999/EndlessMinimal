using System;
using System.Collections.Generic;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Combat;
using BerserkIdle.Stats;

namespace BerserkIdle.Skills
{
    /// <summary>
    /// Manages the 6 active skill slots, cooldowns, Auto-Cast logic, and skill AoE executions.
    /// </summary>
    public class SkillManager : MonoBehaviour
    {
        private static SkillManager _instance;
        public static SkillManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<SkillManager>();
                return _instance;
            }
        }

        public const int MaxSkillSlots = 6;

        [Header("Config")]
        [SerializeField] private bool _autoCast = true;
        [SerializeField] private SkillDataSO[] _equippedSkills = new SkillDataSO[MaxSkillSlots];

        [Header("References")]
        [SerializeField] private HeroController _hero;
        [SerializeField] private HeroCombat _heroCombat;
        [SerializeField] private DamagePopup _damagePopupPrefab;

        private readonly float[] _cooldownTimers = new float[MaxSkillSlots];
        private readonly List<EnemyController> _skillHitBuffer = new List<EnemyController>(64);
        [SerializeField] private float _globalCastInterval = 0.4f;
        private float _castLock;
        private int _nextAutoSlot;
        private SkillVisuals _visuals;
        private StatManager _stats;
        // Preferences follow SkillType, so moving a skill to another slot cannot enable Auto again.
        private int _manualSkillMask;

        public bool AutoCast => _autoCast;
        public int ManualSkillMask => _manualSkillMask;
        public IReadOnlyList<SkillDataSO> EquippedSkills => _equippedSkills;

        public event Action<int, float, float> OnSkillCooldownTick; // slot, current, max
        public event Action<int, SkillDataSO> OnSkillCast;          // slot, skill
        public event Action<bool> OnAutoCastChanged;
        public event Action OnSkillAutoCastChanged;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            EnsureInitialized();
            if (Application.isPlaying)
            {
                _visuals = GetComponent<SkillVisuals>() ?? gameObject.AddComponent<SkillVisuals>();
                if (GetComponent<CombatEffects>() == null) gameObject.AddComponent<CombatEffects>();
            }
        }

        private void EnsureInitialized()
        {
            if (_hero == null) _hero = FindObjectOfType<HeroController>();
            if (_heroCombat == null) _heroCombat = FindObjectOfType<HeroCombat>();
            if (_stats == null) _stats = FindObjectOfType<StatManager>();
        }

        public void SetSkill(int slot, SkillDataSO skill)
        {
            if (slot >= 0 && slot < MaxSkillSlots)
            {
                _equippedSkills[slot] = skill;
                _cooldownTimers[slot] = 0f;
            }
        }

        public void SetAutoCast(bool enabled)
        {
            _autoCast = enabled;
            OnAutoCastChanged?.Invoke(_autoCast);
        }

        public void ToggleAutoCast()
        {
            SetAutoCast(!_autoCast);
        }

        public bool IsSkillAutoCastEnabled(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots) return false;
            var skill = _equippedSkills[slot];
            return skill != null && SkillTraining.IsValid(skill.skillType)
                && (_manualSkillMask & (1 << (int)skill.skillType)) == 0;
        }

        public bool SetSkillAutoCastEnabled(int slot, bool enabled)
        {
            if (!IsSkillUnlocked(slot) || !SkillTraining.IsValid(_equippedSkills[slot].skillType)) return false;
            int bit = 1 << (int)_equippedSkills[slot].skillType;
            int mask = enabled ? _manualSkillMask & ~bit : _manualSkillMask | bit;
            if (mask == _manualSkillMask) return false;
            _manualSkillMask = mask;
            OnSkillAutoCastChanged?.Invoke();
            return true;
        }

        public void LoadSkillAutoCastPreferences(int manualSkillMask)
        {
            int mask = manualSkillMask < 0 ? 0 : manualSkillMask & ((1 << SkillTraining.Count) - 1);
            if (_manualSkillMask == mask) return;
            _manualSkillMask = mask;
            OnSkillAutoCastChanged?.Invoke();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            _castLock = Mathf.Max(0f, _castLock - dt);

            // Tick Cooldowns
            for (int i = 0; i < MaxSkillSlots; i++)
            {
                var skill = _equippedSkills[i];
                if (skill == null) continue;

                if (_cooldownTimers[i] > 0f)
                {
                    _cooldownTimers[i] -= dt;
                    if (_cooldownTimers[i] < 0f) _cooldownTimers[i] = 0f;
                    OnSkillCooldownTick?.Invoke(i, _cooldownTimers[i], skill.cooldown);
                }
            }

            // Auto-Cast Logic
            if (_autoCast && _hero != null && !_hero.IsDead && _castLock <= 0f)
            {
                // React to a telegraphed attack before spending the cast window on damage.
                var boss = StageManager.Instance != null ? StageManager.Instance.CurrentBoss : null;
                if (boss != null && boss.IsWindingUp)
                    for (int i = 0; i < MaxSkillSlots; i++)
                        if (IsSkillAutoCastEnabled(i) && TryInterruptBoss(i)) return;
                if (boss != null && boss.IsInsideGroundHazard(_hero.transform.position))
                    for (int i = 0; i < MaxSkillSlots; i++)
                        if (IsSkillAutoCastEnabled(i) && TryDispelBossGround(i)) return;
                // Only cast when enemies are active near Hero
                Vector2 heroPos = _hero.transform.position;
                var nearestEnemy = EnemyManager.Instance != null ? EnemyManager.Instance.GetNearestEnemy(heroPos, GetAutoCastRange()) : null;

                if (nearestEnemy != null)
                {
                    for (int offset = 0; offset < MaxSkillSlots; offset++)
                    {
                        int i = (_nextAutoSlot + offset) % MaxSkillSlots;
                        if (IsSkillReady(i) && CanAutoCast(i))
                        {
                            if (TryCastSkill(i)) _nextAutoSlot = (i + 1) % MaxSkillSlots;
                            break;
                        }
                    }
                }
            }
        }

        public bool IsSkillReady(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots) return false;
            return IsSkillUnlocked(slot) && _cooldownTimers[slot] <= 0f;
        }

        public bool IsSkillUnlocked(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots || _equippedSkills[slot] == null) return false;
            var stage = StageManager.Instance;
            return (stage != null ? stage.CurrentStage : 1) >= Mathf.Max(1, _equippedSkills[slot].unlockStage);
        }

        private float GetAutoCastRange()
        {
            float range = 0f;
            for (int i = 0; i < MaxSkillSlots; i++)
                if (IsSkillUnlocked(i)) range = Mathf.Max(range, _equippedSkills[i].aoeRadius);
            return Mathf.Max(2.5f, range) * (_heroCombat != null ? _heroCombat.AoeMultiplier : 1f);
        }

        private bool CanAutoCast(int slot)
        {
            var skill = _equippedSkills[slot];
            if (skill == null || _hero == null || !IsSkillAutoCastEnabled(slot)) return false;
            var stage = StageManager.Instance;
            bool bossFight = stage != null && stage.State == StageState.BossFight;
            if (bossFight && stage.CurrentBoss != null && stage.CurrentBoss.BossAbilityEnabled && IsInterruptSkill(skill))
                return CanInterruptBoss(slot) || CanDispelBossGround(slot);
            if (skill.preferBoss && !bossFight) return false;
            if (skill.skillType == SkillType.BloodRush && _hero.IsBerserk) return false;

            int targets = 0;
            float radius = skill.aoeRadius * (_heroCombat != null ? _heroCombat.AoeMultiplier : 1f);
            float radiusSqr = radius * radius;
            var enemies = EnemyManager.Instance != null ? EnemyManager.Instance.ActiveEnemies : null;
            if (enemies != null)
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i] != null && !enemies[i].IsDead && enemies[i].gameObject.activeInHierarchy && (enemies[i].Position - (Vector2)_hero.transform.position).sqrMagnitude <= radiusSqr) targets++;
            if (skill.skillType == SkillType.BloodRush && _hero.RagePercent > 0.65f) return false;
            return targets >= (bossFight ? 1 : Mathf.Max(1, skill.minTargetsForAutoCast));
        }

        private static bool IsInterruptSkill(SkillDataSO skill) => skill != null && skill.stunDuration > 0f
            && (skill.skillType == SkillType.ThunderStrike || skill.skillType == SkillType.BerserkRoar);

        public bool CanInterruptBoss(int slot)
        {
            var boss = StageManager.Instance != null ? StageManager.Instance.CurrentBoss : null;
            return boss != null && boss.IsWindingUp && CanStunBoss(slot, boss);
        }

        public bool CanDispelBossGround(int slot)
        {
            EnsureInitialized();
            var boss = StageManager.Instance != null ? StageManager.Instance.CurrentBoss : null;
            return boss != null && _hero != null && boss.IsInsideGroundHazard(_hero.transform.position) && CanStunBoss(slot, boss);
        }

        private bool CanStunBoss(int slot, EnemyController boss)
        {
            EnsureInitialized();
            if (!IsSkillReady(slot) || !IsInterruptSkill(_equippedSkills[slot]) || _hero == null || _hero.IsDead || _castLock > 0f)
                return false;
            var stage = StageManager.Instance;
            if (stage == null || stage.State != StageState.BossFight || boss == null || boss.IsDead || !boss.gameObject.activeInHierarchy) return false;
            float radius = _equippedSkills[slot].aoeRadius * (_heroCombat != null ? _heroCombat.AoeMultiplier : 1f);
            return radius > 0f && (boss.Position - (Vector2)_hero.transform.position).sqrMagnitude < radius * radius;
        }

        public int GetReadyBossInterruptSlot()
        {
            for (int i = 0; i < MaxSkillSlots; i++)
                if (CanInterruptBoss(i)) return i;
            return -1;
        }

        public bool TryInterruptBoss(int slot) => CanInterruptBoss(slot) && TryCastSkill(slot);
        public int GetReadyGroundDispelSlot()
        {
            for (int i = 0; i < MaxSkillSlots; i++) if (CanDispelBossGround(i)) return i;
            return -1;
        }
        public bool TryDispelBossGround(int slot) => CanDispelBossGround(slot) && TryCastSkill(slot);

        public float GetCooldownRemaining(int slot)
        {
            if (slot < 0 || slot >= MaxSkillSlots) return 0f;
            return _cooldownTimers[slot];
        }

        public bool TryCastSkill(int slot)
        {
            EnsureInitialized();
            if (!IsSkillReady(slot) || _hero == null || _hero.IsDead || _castLock > 0f) return false;

            var skill = _equippedSkills[slot];
            float radius = skill.aoeRadius * (_heroCombat != null ? _heroCombat.AoeMultiplier : 1f);
            // Offensive skills cannot spend cooldown without an actual target in range.
            if (skill.skillType != SkillType.BloodRush && EnemyManager.Instance.GetNearestEnemy(_hero.transform.position, radius) == null) return false;
            _cooldownTimers[slot] = skill.cooldown;
            _castLock = Mathf.Max(0.1f, _globalCastInterval);
            if (Application.isPlaying) AudioManager.Play(AudioCue.Skill);
            if (_visuals != null) _visuals.Play(skill, _hero.transform.position, radius);

            ExecuteSkillEffect(skill);

            OnSkillCast?.Invoke(slot, skill);
            OnSkillCooldownTick?.Invoke(slot, skill.cooldown, skill.cooldown);
            return true;
        }

        private void ExecuteSkillEffect(SkillDataSO skill)
        {
            if (_hero == null) return;
            Vector2 heroPos = _hero.transform.position;

            // Special: Blood Rush fills rage immediately
            if (skill.skillType == SkillType.BloodRush)
            {
                _hero.AddRage(skill.rageInstantGrant);
                int level = _stats != null ? _stats.GetSkillLevel(skill.skillType) : 1;
                _hero.GrantBloodRush(skill.bloodRushDuration + SkillTraining.RushDurationBonus(level), skill.bloodRushSpeedMultiplier);
            }

            // Query AoE targets around Hero
            _skillHitBuffer.Clear();
            if (EnemyManager.Instance != null)
            {
                var activeMobs = EnemyManager.Instance.ActiveEnemies;
                float radius = skill.aoeRadius * (_heroCombat != null ? _heroCombat.AoeMultiplier : 1f);
                float rSqr = radius * radius;

                for (int i = 0; i < activeMobs.Count; i++)
                {
                    var mob = activeMobs[i];
                    if (mob == null || mob.IsDead || !mob.gameObject.activeInHierarchy) continue;

                    if ((mob.Position - heroPos).sqrMagnitude <= rSqr)
                    {
                        _skillHitBuffer.Add(mob);
                    }
                }
            }

            BigDouble baseAtk = _heroCombat != null ? _heroCombat.BaseAtk : 25;
            int skillLevel = _stats != null ? _stats.GetSkillLevel(skill.skillType) : 1;
            BigDouble skillDamage = baseAtk * skill.damageMultiplier * SkillTraining.DamageMultiplier(skillLevel);

            // Deliver massive skill damage
            for (int i = 0; i < _skillHitBuffer.Count; i++)
            {
                var mob = _skillHitBuffer[i];
                if (mob == null || mob.IsDead || !mob.gameObject.activeInHierarchy) continue;

                Vector2 knockbackDir = BattleLane.Direction(mob.Position.x - heroPos.x);

                // Whirlwind pulls enemies towards center, others push away
                if (skill.skillType == SkillType.Whirlwind)
                {
                    knockbackDir = -knockbackDir;
                }

                if (skill.skillType == SkillType.ThunderStrike || skill.skillType == SkillType.BerserkRoar) mob.Stun(skill.stunDuration);
                if (skill.skillType == SkillType.GroundSlam)
                    mob.transform.position = BattleLane.Position(mob.Position.x + knockbackDir.x * (mob.IsBoss ? 0.2f : 1f));
                BigDouble delivered = _heroCombat != null ? _heroCombat.DealDamage(mob, skillDamage, false, knockbackDir) : skillDamage;

                // World-space damage popup
                if (_damagePopupPrefab != null)
                {
                    var popup = PoolManager.Instance.Spawn(_damagePopupPrefab, mob.Position, Quaternion.identity);
                    if (popup != null)
                    {
                        popup.Setup(delivered, false, mob.Position);
                    }
                }

                // Grant rage
                _hero.AddRage(2f);
            }
        }
    }
}
