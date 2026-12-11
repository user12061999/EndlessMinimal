using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Handles Hero's Cleave AoE combat mechanics, Hit-Stop game juice, and damage popup spawning.
    /// </summary>
    public class HeroCombat : MonoBehaviour
    {
        [Header("Stats")]
        [SerializeField] private BigDouble _baseAtk = 30;
        [SerializeField] private float _attackRange = 1.8f;
        [SerializeField] private float _cleaveRadius = 2.4f;
        [SerializeField] private float _cleaveAngle = 110f;
        [SerializeField] private float _baseCritChance = 0.25f;
        [SerializeField] private float _critMultiplier = 2.0f;
        [SerializeField] private float _attackInterval = 0.5f;

        [Header("Visual Effects & Prefabs")]
        [SerializeField] private DamagePopup _damagePopupPrefab;
        [SerializeField] private Animator _animator;

        private readonly List<EnemyController> _cleaveHitBuffer = new List<EnemyController>(32);
        private float _attackCooldown = 0f;
        private bool _isHitStopping = false;
        public float AoeMultiplier { get; private set; } = 1f;
        private float _bossDamageMultiplier = 1f;
        private float _lifeSteal;
        private HeroController _hero;

        [Header("Combo")]
        [SerializeField, Min(2)] private int _finisherEvery = 4;
        [SerializeField, Min(0.5f)] private float _comboWindow = 2.5f;
        [SerializeField, Min(1f)] private float _finisherDamageMultiplier = 2.2f;
        private int _comboHits;
        private float _comboTimer;
        private float _finisherFeedbackTimer;
        private float _counterattackTimer;
        private float _counterattackMultiplier = CounterattackMultiplier;
        public const float CounterattackDuration = 4f;
        public const float CounterattackMultiplier = 1.5f;
        public const float PerfectCounterattackMultiplier = 2f;
        public float CounterattackRemaining => _counterattackTimer;
        public float ActiveCounterattackMultiplier => _counterattackTimer > 0f ? _counterattackMultiplier : 1f;
        public bool IsPerfectCounterattack => _counterattackTimer > 0f && _counterattackMultiplier == PerfectCounterattackMultiplier;
        internal void GrantDodgeCounterattack(bool perfect = false)
        {
            _counterattackTimer = CounterattackDuration;
            _counterattackMultiplier = perfect ? PerfectCounterattackMultiplier : CounterattackMultiplier;
            OnComboChanged?.Invoke();
        }
        public int ComboHits => _comboHits;
        public int FinisherEvery => Mathf.Max(2, _finisherEvery);
        public float ComboTimeRemaining => _comboTimer;
        public bool ShowingFinisher => _finisherFeedbackTimer > 0f;
        public event Action OnComboChanged;

        public void ConfigureStats(BigDouble atk, float critChance, float critMultiplier,
            float aoeMultiplier, float bossDamageMultiplier, float lifeSteal)
        {
            _baseAtk = atk;
            _baseCritChance = Mathf.Clamp01(critChance);
            _critMultiplier = Mathf.Max(1f, critMultiplier);
            AoeMultiplier = Mathf.Max(0.1f, aoeMultiplier);
            _bossDamageMultiplier = Mathf.Max(1f, bossDamageMultiplier);
            _lifeSteal = Mathf.Clamp01(lifeSteal);
        }

        public BigDouble DealDamage(EnemyController enemy, BigDouble damage, bool critical, Vector2 direction)
        {
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy || damage <= 0) return BigDouble.Zero;
            if (enemy.IsBoss) damage *= _bossDamageMultiplier;
            BigDouble receivedDamage = damage * enemy.DamageTakenMultiplier;
            BigDouble effectiveDamage = BigDouble.Min(receivedDamage, enemy.CurrentHp);
            enemy.TakeDamage(damage, critical, direction);
            if (_lifeSteal > 0f)
            {
                if (_hero == null) _hero = GetComponent<HeroController>();
                if (_hero != null) _hero.Heal(effectiveDamage * _lifeSteal);
            }
            return receivedDamage;
        }

        public BigDouble BaseAtk
        {
            get => _baseAtk;
            set => _baseAtk = value;
        }

        public float AttackRange => _attackRange;
        public float AttackInterval => _attackInterval;

        public event Action OnAttackExecuted;

        private void Awake()
        {
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }
        }

        public void SetDamagePopupPrefab(DamagePopup prefab)
        {
            _damagePopupPrefab = prefab;
            if (prefab != null)
            {
                PoolManager.Instance.Prewarm(prefab.gameObject, 25);
            }
        }

        public bool CanAttack()
        {
            return _attackCooldown <= 0f && !_isHitStopping;
        }

        public void TickCooldown(float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);
            if (_counterattackTimer > 0f)
            {
                _counterattackTimer = Mathf.Max(0f, _counterattackTimer - deltaTime);
                if (_counterattackTimer == 0f) OnComboChanged?.Invoke();
            }
            if (_attackCooldown > 0f)
            {
                float groundSpeed = StageManager.Instance != null && StageManager.Instance.CurrentBoss != null
                    ? StageManager.Instance.CurrentBoss.GroundAttackSpeedMultiplier(transform.position) : 1f;
                _attackCooldown -= deltaTime * groundSpeed;
            }
            if (_comboTimer > 0f)
            {
                _comboTimer = Mathf.Max(0f, _comboTimer - deltaTime);
                if (_comboTimer == 0f) ResetCombo(false);
            }
            if (_finisherFeedbackTimer > 0f)
            {
                _finisherFeedbackTimer = Mathf.Max(0f, _finisherFeedbackTimer - deltaTime);
                if (_finisherFeedbackTimer == 0f) OnComboChanged?.Invoke();
            }
        }

        public void ResetCombo(bool clearCounterattack = true)
        {
            _comboHits = 0;
            if (clearCounterattack) _counterattackTimer = 0f;
            _comboTimer = _finisherFeedbackTimer = 0f;
            OnComboChanged?.Invoke();
        }

        public void ResetCooldown(float speedMultiplier = 1f)
        {
            _attackCooldown = _attackInterval / Mathf.Max(0.1f, speedMultiplier);
        }

        /// <summary>
        /// Executes wide cleave AoE attack in the forward facing direction.
        /// </summary>
        public int ExecuteCleave(Vector2 facingDir, bool isBerserk, float critBonus, out bool triggeredCrit)
        {
            triggeredCrit = false;
            Vector2 heroPos = transform.position;
            if (_hero == null) _hero = GetComponent<HeroController>();
            if (_hero != null && _hero.IsDead) return 0;
            bool finisher = _comboHits >= FinisherEvery - 1 && _comboTimer > 0f;
            float radius = _cleaveRadius * AoeMultiplier * (finisher ? 1.25f : 1f);

            // Query enemies in fan arc
            EnemyManager.Instance.GetEnemiesInSector(heroPos, facingDir, radius, finisher ? 180f : _cleaveAngle * 0.5f, _cleaveHitBuffer);

            // Fallback: If no enemies caught in fan, check nearest target in range
            if (_cleaveHitBuffer.Count == 0)
            {
                var nearest = EnemyManager.Instance.GetNearestEnemy(heroPos, _attackRange);
                if (nearest != null)
                {
                    _cleaveHitBuffer.Add(nearest);
                }
            }

            int hitCount = _cleaveHitBuffer.Count;
            int actualHits = 0;
            float totalCritChance = Mathf.Clamp01(_baseCritChance + critBonus + (isBerserk ? 0.35f : 0f));
            BigDouble currentAtk = isBerserk ? _baseAtk * 1.5f : _baseAtk;
            if (finisher) currentAtk *= _finisherDamageMultiplier;
            bool counterattack = _counterattackTimer > 0f;
            bool perfectCounterattack = IsPerfectCounterattack;
            if (counterattack) currentAtk *= _counterattackMultiplier;

            for (int i = 0; i < hitCount; i++)
            {
                var enemy = _cleaveHitBuffer[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;

                bool isCrit = UnityEngine.Random.value < totalCritChance;
                if (isCrit) triggeredCrit = true;

                BigDouble dmg = isCrit ? currentAtk * _critMultiplier : currentAtk;
                Vector2 knockbackDir = (enemy.Position - heroPos).normalized;

                dmg = DealDamage(enemy, dmg, isCrit, knockbackDir);
                actualHits++;
                if (finisher && !enemy.IsDead) enemy.Expose(0.2f, 3f);

                // Spawn Damage Popup
                if (_damagePopupPrefab != null)
                {
                    var popup = PoolManager.Instance.Spawn(_damagePopupPrefab, enemy.Position, Quaternion.identity);
                    if (popup != null)
                    {
                        popup.Setup(dmg, isCrit, enemy.Position);
                    }
                }
            }

            if (actualHits == 0) ResetCombo(false);
            else
            {
                if (counterattack) _counterattackTimer = 0f;
                if (Application.isPlaying)
                {
                    CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Dodge, heroPos + facingDir * 0.9f + Vector2.up * 0.65f, finisher || counterattack ? 1.4f : 0.8f);
                    if (counterattack) BerserkIdle.UI.BattleFeedbackUI.Show(
                        perfectCounterattack ? "PERFECT COUNTERSTRIKE +100%" : "COUNTERSTRIKE +50%", perfectCounterattack);
                }
                _comboHits = finisher ? 0 : _comboHits + 1;
                _comboTimer = finisher ? 0f : _comboWindow;
                if (finisher)
                {
                    _finisherFeedbackTimer = 0.75f;
                    var skills = BerserkIdle.Skills.SkillManager.Instance;
                    var visuals = skills != null ? skills.GetComponent<BerserkIdle.Skills.SkillVisuals>() : null;
                    if (visuals != null) visuals.PlayBurst(heroPos, radius, new Color(1f, 0.8f, 0.25f));
                }
                OnComboChanged?.Invoke();
            }

            // Hit-Stop game feel on Crit
            if (triggeredCrit && gameObject.activeInHierarchy)
            {
                StartCoroutine(HitStopRoutine(0.04f));
            }

            OnAttackExecuted?.Invoke();
            return actualHits;
        }

        /// <summary>
        /// Freezes local Animator temporarily without altering global Time.timeScale.
        /// </summary>
        private IEnumerator HitStopRoutine(float duration)
        {
            _isHitStopping = true;
            float prevSpeed = _animator != null ? _animator.speed : 1f;

            if (_animator != null) _animator.speed = 0f;

            yield return new WaitForSeconds(duration);

            if (_animator != null) _animator.speed = prevSpeed;
            _isHitStopping = false;
        }
    }
}
