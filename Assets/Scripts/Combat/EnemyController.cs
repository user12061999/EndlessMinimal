using System;
using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Animation;

namespace BerserkIdle.Combat
{
    public enum EliteAffix { None, Armored, Frenzied, Regenerating }
    public enum EnemySpecies { Goblin, Skeleton }

    /// <summary>
    /// Ultra-optimized mob controller designed for 100+ instances at 60 FPS.
    /// Does NOT have its own Update() loop - updated centrally by EnemyManager.
    /// Uses MaterialPropertyBlock for zero-alloc hit flash and integrates with PoolManager.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(BoxCollider2D))]
    [RequireComponent(typeof(SimpleSpriteAnimator))]
    public class EnemyController : MonoBehaviour, IPoolable
    {
        [Header("Stats")]
        [SerializeField] private BigDouble _maxHp = 100;
        [SerializeField] private BigDouble _currentHp = 100;
        [SerializeField] private BigDouble _atk = 10;
        [SerializeField] private float _moveSpeed = 1.2f;
        [SerializeField] private float _attackRange = 0.8f;
        [SerializeField] private float _attackInterval = 1.2f;

        [Header("Mob Progression")]
        [SerializeField, Min(1)] private int _unlockStage = 1;
        [SerializeField, Min(0.1f)] private float _mobHealthMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float _mobAttackMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float _mobSpeedMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float _mobGoldMultiplier = 1f;
        [SerializeField] private EnemySpecies _species;
        public EnemySpecies Species => _species;
        public int UnlockStage => Mathf.Max(1, _unlockStage);
        public float MobHealthMultiplier => Mathf.Max(0.1f, _mobHealthMultiplier);
        public float MobAttackMultiplier => Mathf.Max(0.1f, _mobAttackMultiplier);
        public float MobSpeedMultiplier => Mathf.Max(0.1f, _mobSpeedMultiplier);
        public float MobGoldMultiplier => Mathf.Max(0.1f, _mobGoldMultiplier);

        [Header("Visual & Flash")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private SimpleSpriteAnimator _animator;
        [SerializeField] private Collider2D _collider;
        [SerializeField, Min(0.1f)] private float _visualScale = 1.65f;
        [SerializeField, Min(0.1f)] private float _bossVisualScale = 1.65f;

        private static readonly int FlashAmountProp = Shader.PropertyToID("_FlashAmount");
        private MaterialPropertyBlock _propBlock;
        private float _flashTimer = 0f;
        private const float FlashDuration = 0.05f;

        private float _attackCooldown = 0f;
        private bool _isDead = false;
        private float _deathTimer = 0f;
        private Vector3 _deathVelocity;
        private float _stunTimer;
        private Vector3 _spawnScale;
        private Color _spawnColor;
        private EliteAffix _eliteAffix;
        private float _vulnerabilityTimer;
        private float _vulnerabilityBonus;
        private bool _bossAbilityEnabled;
        private float _heavyAttackCooldown;
        private float _windupTimer;
        private float _activeWindupDuration;
        private Vector2 _heavyAttackCenter;
        private EnemyIntentView _intentView;
        private float _slamHealTimer;
        private RegionalEnemyVariant _regionalVariant;
        private RegionalBossProfile _regionalBoss;
        private float _hazardTimer;
        private Vector2 _hazardCenter;
        public const float HeavyAttackRadius = 2.8f;
        public const float HeavyAttackDamageMultiplier = 2.4f;
        public bool IsBoss { get; private set; }
        public bool IsEnraged { get; private set; }
        public BossTrait Trait { get; private set; }
        public RegionalBossProfile RegionalBoss => _regionalBoss;
        public string BossName => _regionalBoss.Name ?? "BOSS";
        public string HeavyAttackName => _regionalBoss.AttackName ?? "GROUND SLAM";
        public bool HasGroundHazard => IsBoss && !_isDead && gameObject.activeInHierarchy && _hazardTimer > 0f;
        public float HazardRemaining => _hazardTimer;
        public Vector2 HazardCenter => _hazardCenter;
        public bool IsInsideGroundHazard(Vector2 position) => HasGroundHazard
            && Mathf.Abs(position.x - _hazardCenter.x) <= RegionalBosses.HazardRadius;
        public float GroundMovementMultiplier(Vector2 position) => IsInsideGroundHazard(position) ? _regionalBoss.MovementMultiplier : 1f;
        public float GroundAttackSpeedMultiplier(Vector2 position) => IsInsideGroundHazard(position) ? _regionalBoss.AttackSpeedMultiplier : 1f;
        public bool IsGuarded => IsBoss && Trait == BossTrait.Bulwark && !_isDead
            && _stunTimer <= 0f && _vulnerabilityTimer <= 0f;
        public float GuardBreakRemaining => IsBoss && Trait == BossTrait.Bulwark
            ? Mathf.Max(_stunTimer, _vulnerabilityTimer) : 0f;
        public float SlamHealRemaining => _slamHealTimer;
        public int SlamHeals { get; private set; }
        public EliteAffix Affix => _eliteAffix;
        public bool IsElite => !IsBoss && _eliteAffix != EliteAffix.None;
        public string RegionalVariantName => _regionalVariant.Name ?? string.Empty;
        public bool HasRegionalVariant => _regionalVariant.IsValid && !IsBoss;
        public Color RegionalVariantTint => _regionalVariant.Tint;
        public float RegionalHealthMultiplier => HasRegionalVariant ? _regionalVariant.HealthMultiplier : 1f;
        public float RegionalAttackMultiplier => HasRegionalVariant ? _regionalVariant.AttackMultiplier : 1f;
        public float RegionalSpeedMultiplier => HasRegionalVariant ? _regionalVariant.SpeedMultiplier : 1f;
        public bool BossAbilityEnabled => IsBoss && _bossAbilityEnabled;
        public bool IsWindingUp => BossAbilityEnabled && _windupTimer > 0f && !_isDead;
        public float WindupRemaining => _windupTimer;
        public float WindupDuration => IsEnraged ? 1.1f : 1.6f;
        public float ActiveWindupDuration => IsWindingUp ? _activeWindupDuration : WindupDuration;
        public bool IsPerfectDodgeWindow => IsWindingUp && _windupTimer <= HeroController.PerfectDodgeWindow;
        public Vector2 HeavyAttackCenter => _heavyAttackCenter;
        public int InterruptCount { get; private set; }
        public int HeavyAttacksExecuted { get; private set; }
        public bool LastHeavyAttackHitHero { get; private set; }
        public uint SpawnVersion { get; private set; }
        public float VulnerabilityRemaining => _vulnerabilityTimer;
        public float VulnerabilityBonus => _vulnerabilityTimer > 0f ? _vulnerabilityBonus : 0f;
        public float DamageTakenMultiplier => (IsElite && _eliteAffix == EliteAffix.Armored ? 0.65f : 1f)
            * (HasRegionalVariant ? 1f - Mathf.Clamp01(_regionalVariant.DamageReduction) : 1f)
            * (IsGuarded ? BossTraits.GuardDamageMultiplier : 1f)
            * (1f + VulnerabilityBonus);
        public float GoldRewardMultiplier => MobGoldMultiplier * (IsElite ? 4f : 1f);
        public int DiamondReward => IsElite ? 2 : 0;
        public string AffixName => _eliteAffix == EliteAffix.Armored ? "ARMORED"
            : _eliteAffix == EliteAffix.Frenzied ? "FRENZIED"
            : _eliteAffix == EliteAffix.Regenerating ? "REGENERATING" : "";
        public string AffixDescription => _eliteAffix == EliteAffix.Armored ? "Takes 35% less damage"
            : _eliteAffix == EliteAffix.Frenzied ? "Moves and attacks faster"
            : _eliteAffix == EliteAffix.Regenerating ? "Regenerates HP; expose or stun to stop healing" : "";

        public void SetBoss(bool boss)
        {
            IsBoss = boss;
            _regionalBoss = default;
            _hazardTimer = 0f;
            Trait = BossTrait.None;
            _slamHealTimer = 0f;
            SlamHeals = 0;
            if (boss) _eliteAffix = EliteAffix.None;
            else _bossAbilityEnabled = false;
            if (boss) ClearRegionalVariant();
            _windupTimer = 0f;
            _heavyAttackCenter = transform.position;
            if (_spawnScale != Vector3.zero)
                transform.localScale = Vector3.one * (boss ? _bossVisualScale : _visualScale * (IsElite ? 1.15f : 1f));
        }

        public void Stun(float duration)
        {
            if (_isDead || duration <= 0f) return;
            // A stun dispels the current ground effect as well as interrupting a new cast.
            _hazardTimer = 0f;
            if (IsWindingUp)
            {
                _windupTimer = 0f;
                _heavyAttackCooldown = HeavyAttackRecovery;
                InterruptCount++;
                if (Application.isPlaying) AudioManager.Play(AudioCue.Interrupt);
                if (Application.isPlaying) CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Interrupt, Position + Vector2.up * 0.8f);
                Expose(0.35f, 3f);
                _animator.Play("Walk", true);
            }
            _stunTimer = Mathf.Max(_stunTimer, duration * (IsBoss ? 0.35f : 1f));
        }

        public void Expose(float bonus, float duration)
        {
            if (_isDead || bonus <= 0f || duration <= 0f) return;
            // A weaker finisher cannot extend the stronger interrupt debuff indefinitely.
            if (_vulnerabilityTimer > 0f && bonus < _vulnerabilityBonus) return;
            _vulnerabilityBonus = Mathf.Clamp(bonus, 0f, 1f);
            _vulnerabilityTimer = Mathf.Max(_vulnerabilityTimer, duration);
        }

        public void SetEliteAffix(EliteAffix affix)
        {
            EnsureInitialized();
            _eliteAffix = !IsBoss && affix >= EliteAffix.None && affix <= EliteAffix.Regenerating ? affix : EliteAffix.None;
            transform.localScale = Vector3.one * (IsBoss ? _bossVisualScale : _visualScale * (IsElite ? 1.15f : 1f));
            _spriteRenderer.color = HasRegionalVariant ? _regionalVariant.Tint : _spawnColor;
            if (IsElite) EnsureIntentView();
        }

        public void SetRegionalVariant(RegionalEnemyVariant variant)
        {
            EnsureInitialized();
            _regionalVariant = !IsBoss && variant.IsValid ? variant : default;
            _spriteRenderer.color = HasRegionalVariant ? _regionalVariant.Tint : _spawnColor;
            transform.localScale = Vector3.one * (IsBoss ? _bossVisualScale : _visualScale * (IsElite ? 1.15f : 1f));
            if (HasRegionalVariant) EnsureIntentView();
            else if (_intentView != null) _intentView.Hide();
        }

        private void ClearRegionalVariant()
        {
            _regionalVariant = default;
            if (_spriteRenderer != null) _spriteRenderer.color = _spawnColor;
            if (_intentView != null) _intentView.Hide();
        }

        public void ConfigureBossAbility(int stage)
        {
            EnsureInitialized();
            _bossAbilityEnabled = IsBoss && stage >= 2;
            _regionalBoss = IsBoss ? RegionalBosses.AtStage(stage) : default;
            _hazardTimer = 0f;
            if (IsBoss)
            {
                transform.localScale = Vector3.one * _bossVisualScale * _regionalBoss.Scale;
                _spriteRenderer.color = IsEnraged ? Color.Lerp(_regionalBoss.Color, new Color(1f, 0.3f, 0.2f), 0.5f) : _regionalBoss.Color;
            }
            Trait = IsBoss ? BossTraits.AtStage(stage) : BossTrait.None;
            _heavyAttackCooldown = 4f * (Trait == BossTrait.Ravager ? BossTraits.RavagerRecoveryMultiplier : 1f);
            _attackCooldown = Mathf.Min(_attackCooldown, AttackRecovery);
            _windupTimer = 0f;
            _slamHealTimer = 0f;
            SlamHeals = 0;
            _heavyAttackCenter = transform.position;
            InterruptCount = HeavyAttacksExecuted = 0;
            LastHeavyAttackHitHero = false;
            if (_bossAbilityEnabled) EnsureIntentView();
        }

        private float HeavyAttackRecovery => (IsEnraged ? 5.5f : 7f)
            * (Trait == BossTrait.Ravager ? BossTraits.RavagerRecoveryMultiplier : 1f);

        private float AttackRecovery => _attackInterval / ((IsEnraged ? 1.5f : 1f)
            * (Trait == BossTrait.Ravager ? BossTraits.RavagerAttackSpeed : 1f)
            * (IsElite && _eliteAffix == EliteAffix.Frenzied ? 1.35f : 1f)
            * (HasRegionalVariant ? Mathf.Max(0.1f, _regionalVariant.AttackSpeedMultiplier) : 1f));

        private void EnsureIntentView()
        {
            if (Application.isPlaying && _intentView == null)
                _intentView = GetComponent<EnemyIntentView>() ?? gameObject.AddComponent<EnemyIntentView>();
        }

        public bool IsDead => _isDead;
        public BigDouble CurrentHp => _currentHp;
        public BigDouble MaxHp => _maxHp;
        public BigDouble Atk => _atk;
        public Vector2 Position => transform.position;

        public event Action<EnemyController, BigDouble, bool> OnDamaged; // enemy, damage, isCrit
        public event Action<EnemyController> OnDeath;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_animator == null) _animator = GetComponent<SimpleSpriteAnimator>();
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            if (_spawnScale == Vector3.zero)
            {
                _spawnScale = Vector3.one * _visualScale;
                transform.localScale = _spawnScale;
                _spawnColor = _spriteRenderer != null ? _spriteRenderer.color : Color.white;
            }
        }

        public void InitializeStats(BigDouble hp, BigDouble atk, float speed = 1.2f)
        {
            _maxHp = hp;
            _currentHp = hp;
            _atk = atk;
            _moveSpeed = speed;
            _isDead = false;
            IsEnraged = false;
            _slamHealTimer = 0f;
            SlamHeals = 0;
            _stunTimer = _vulnerabilityTimer = _vulnerabilityBonus = 0f;
            _attackCooldown = AttackRecovery;
        }

        /// <summary>
        /// Centralized update called once per frame from EnemyManager.
        /// </summary>
        public void CentralizedUpdate(float deltaTime, Vector2 heroPos)
        {
            deltaTime = Mathf.Max(0f, deltaTime);
            TickGroundHazard(deltaTime);
            if (!gameObject.activeInHierarchy) return;
            _slamHealTimer = Mathf.Max(0f, _slamHealTimer - deltaTime);
            if (!_isDead) transform.position = BattleLane.Position(transform.position.x, transform.position.z);
            _vulnerabilityTimer = Mathf.Max(0f, _vulnerabilityTimer - deltaTime);
            if (_intentView != null) _intentView.Refresh(this, heroPos);
            // Flash timer update
            if (_flashTimer > 0f)
            {
                _flashTimer -= deltaTime;
                if (_flashTimer <= 0f)
                {
                    SetFlash(0f);
                }
            }

            // Death animation handling
            if (_isDead)
            {
                _animator.ManualUpdate(deltaTime);
                if (_deathVelocity.sqrMagnitude > 0.01f)
                {
                    transform.position += _deathVelocity * deltaTime;
                    _deathVelocity = Vector3.MoveTowards(_deathVelocity, Vector3.zero, deltaTime * 5f);
                }

                _deathTimer += deltaTime;
                if (_deathTimer >= 0.7f) // Allow death animation/knockback to finish
                {
                    PoolManager.Instance.Despawn(gameObject);
                }
                return;
            }

            // Alive: tick animation
            _animator.ManualUpdate(deltaTime);
            if (_stunTimer > 0f)
            {
                _stunTimer -= deltaTime;
                return;
            }
            var hero = EnemyManager.Instance.Hero;
            if (hero == null || hero.IsDead) return;
            if (IsElite && _eliteAffix == EliteAffix.Regenerating && _vulnerabilityTimer <= 0f)
                _currentHp = BigDouble.Min(_maxHp, _currentHp + _maxHp * (0.04f * deltaTime));
            if (TickHeavyAttack(deltaTime, hero)) return;

            Vector2 myPos = transform.position;
            Vector2 toHero = new Vector2(heroPos.x - myPos.x, 0f);
            float distToHero = toHero.magnitude;
            float attackRange = Mathf.Max(BattleLane.MeleeDistance, _attackRange);

            // Flip sprite to face Hero
            if (toHero.x != 0)
            {
                _spriteRenderer.flipX = toHero.x < 0;
            }

            // Movement & Combat
            if (distToHero > attackRange)
            {
                // Move towards Hero
                Vector2 dir = toHero.normalized;
                float speed = _moveSpeed * (IsEnraged ? 1.25f : 1f) * (IsElite && _eliteAffix == EliteAffix.Frenzied ? 1.3f : 1f);
                transform.position = BattleLane.Position(myPos.x + dir.x * Mathf.Min(distToHero - attackRange, speed * deltaTime));
                if (!_animator.IsPlaying || _animator.CurrentClipName != "Walk")
                {
                    _animator.Play("Walk");
                }
            }
            else
            {
                // In range: attack
                _attackCooldown -= deltaTime;
                if (_attackCooldown <= 0f)
                {
                    _attackCooldown = AttackRecovery;
                    _animator.Play("Attack", true);
                    hero.TakeDamage(_atk);
                }
            }
        }

        private bool TickHeavyAttack(float dt, HeroController hero)
        {
            if (!BossAbilityEnabled) return false;
            if (_windupTimer > 0f)
            {
                _windupTimer = Mathf.Max(0f, _windupTimer - dt);
                if (_windupTimer == 0f)
                {
                    HeavyAttacksExecuted++;
                    LastHeavyAttackHitHero = false;
                    _heavyAttackCooldown = HeavyAttackRecovery;
                    _attackCooldown = AttackRecovery;
                    _animator.Play("Attack", true);
                    if (Application.isPlaying) AudioManager.Play(AudioCue.BossImpact);
                    PlayHeavyAttackImpact();
                    if (_regionalBoss.HazardDuration > 0f)
                    {
                        _hazardCenter = _heavyAttackCenter;
                        _hazardTimer = _regionalBoss.HazardDuration;
                    }
                    if (((Vector2)hero.transform.position - _heavyAttackCenter).sqrMagnitude <= HeavyAttackRadius * HeavyAttackRadius)
                    {
                        LastHeavyAttackHitHero = true;
                        BigDouble beforeHit = hero.CurrentHp;
                        uint version = SpawnVersion;
                        hero.TakeDamage(_atk * HeavyAttackDamageMultiplier);
                        // Death callbacks may despawn or reuse this boss before TakeDamage returns.
                        if (Trait == BossTrait.Blooddrinker && !_isDead && !hero.IsDead
                            && gameObject.activeInHierarchy && SpawnVersion == version && hero.CurrentHp < beforeHit)
                        {
                            BigDouble restored = BigDouble.Min(_maxHp, _currentHp + _maxHp * BossTraits.SlamHealFraction);
                            if (restored > _currentHp)
                            {
                                _currentHp = restored;
                                _slamHealTimer = 1.5f;
                                SlamHeals++;
                            }
                        }
                    }
                }
                return true;
            }
            _heavyAttackCooldown = Mathf.Max(0f, _heavyAttackCooldown - dt);
            if (_heavyAttackCooldown > 0f || (hero.transform.position - transform.position).sqrMagnitude > HeavyAttackRadius * HeavyAttackRadius)
                return false;
            // Lock the player's position when the warning appears so a quick dodge is possible.
            _heavyAttackCenter = hero.transform.position;
            _activeWindupDuration = WindupDuration;
            _windupTimer = _activeWindupDuration;
            if (Application.isPlaying) AudioManager.Play(AudioCue.BossWarning);
            // The baked Idle strip has transparent frames. Hold a visible attack pose instead.
            _animator.Play("Attack", true);
            _animator.ManualUpdate(0.4f);
            _animator.Pause();
            return true;
        }

        private void PlayHeavyAttackImpact()
        {
            var skills = BerserkIdle.Skills.SkillManager.Instance;
            var visuals = skills != null ? skills.GetComponent<BerserkIdle.Skills.SkillVisuals>() : null;
            if (visuals != null) visuals.PlayBossImpact(_heavyAttackCenter, HeavyAttackRadius);

            var cameraShake = CameraShake.Instance;
            if (cameraShake != null) cameraShake.Shake(0.16f, 0.09f);
        }

        private void TickGroundHazard(float dt)
        {
            if (!HasGroundHazard) return;
            float elapsed = Mathf.Min(dt, _hazardTimer);
            var hero = EnemyManager.Instance.Hero;
            bool hit = hero != null && !hero.IsDead && IsInsideGroundHazard(hero.transform.position);
            _hazardTimer = Mathf.Max(0f, _hazardTimer - dt);
            if (hit && elapsed > 0f && _regionalBoss.DamagePerSecond > 0f)
                hero.TakeDamage(_atk * (_regionalBoss.DamagePerSecond * elapsed));
        }

        /// <summary>
        /// Applies damage, triggers flash white, knockback, and handles death.
        /// </summary>
        public void TakeDamage(BigDouble damage, bool isCrit, Vector2 hitDirection)
        {
            EnsureInitialized();
            if (_isDead || damage <= 0) return;

            damage *= DamageTakenMultiplier;
            if (Application.isPlaying) AudioManager.Play(isCrit ? AudioCue.Skill : AudioCue.Hit);
            if (Application.isPlaying) CombatEffects.Emit(isCrit ? BerserkIdle.UI.CombatEffect.Critical : BerserkIdle.UI.CombatEffect.Hit, Position + Vector2.up * 0.75f);
            _currentHp -= damage;
            if (IsBoss && !IsEnraged && _currentHp > 0 && _currentHp <= _maxHp * 0.35)
            {
                IsEnraged = true;
                _attackCooldown = Mathf.Min(_attackCooldown, AttackRecovery);
                _spriteRenderer.color = Color.Lerp(IsBoss && _regionalBoss.Name != null ? _regionalBoss.Color : _spawnColor,
                    new Color(1f, 0.3f, 0.2f), 0.5f);
            }
            TriggerFlash();
            OnDamaged?.Invoke(this, damage, isCrit);

            if (_currentHp <= BigDouble.Zero)
            {
                Die(hitDirection);
            }
            else
            {
                // Knockback slightly on hit
                if (!IsWindingUp)
                    transform.position = BattleLane.Position(transform.position.x + Mathf.Sign(hitDirection.x)
                        * (Mathf.Abs(hitDirection.x) > 0.001f ? 1f : 0f) * (isCrit ? 0.25f : 0.12f) * (IsBoss ? 0.2f : 1f));
            }
        }

        private void TriggerFlash()
        {
            _flashTimer = FlashDuration;
            SetFlash(1f);
        }

        private void SetFlash(float amount)
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(FlashAmountProp, amount);
                _spriteRenderer.SetPropertyBlock(_propBlock);
            }
        }

        private void Die(Vector2 hitDirection)
        {
            _isDead = true;
            _windupTimer = 0f;
            _hazardTimer = 0f;
            _slamHealTimer = 0f;
            if (_intentView != null) _intentView.Hide();
            _currentHp = BigDouble.Zero;
            _deathTimer = 0f;

            if (_collider != null) _collider.enabled = false;

            // Fling upwards & in hit direction
            Vector2 flingDir = (hitDirection.normalized + Vector2.up * 1.5f).normalized;
            _deathVelocity = (Vector3)(flingDir * 2.5f);

            _animator.Play("Dead1", true);
            if (!IsBoss && Application.isPlaying) AudioManager.Play(AudioCue.EnemyDefeat);
            OnDeath?.Invoke(this);
        }

        #region IPoolable

        public void OnSpawn()
        {
            SpawnVersion++;
            EnsureInitialized();
            IsBoss = false;
            IsEnraged = false;
            Trait = BossTrait.None;
            _regionalBoss = default;
            _hazardTimer = 0f;
            _regionalVariant = default;
            _slamHealTimer = 0f;
            SlamHeals = 0;
            _eliteAffix = EliteAffix.None;
            _bossAbilityEnabled = false;
            _windupTimer = _heavyAttackCooldown = _vulnerabilityTimer = _vulnerabilityBonus = 0f;
            _heavyAttackCenter = transform.position;
            InterruptCount = HeavyAttacksExecuted = 0;
            LastHeavyAttackHitHero = false;
            if (_intentView != null) _intentView.Hide();
            _stunTimer = 0f;
            _attackCooldown = _attackInterval;
            transform.localScale = Vector3.one * (IsBoss ? _bossVisualScale : _visualScale);
            _spriteRenderer.color = _spawnColor;
            _isDead = false;
            _currentHp = _maxHp;
            _flashTimer = 0f;
            _deathTimer = 0f;
            _deathVelocity = Vector3.zero;
            SetFlash(0f);
            if (_collider != null) _collider.enabled = true;
            if (_animator != null)
            {
                _animator.Play("Walk", true);
            }
        }

        public void OnDespawn()
        {
            _isDead = true;
            Trait = BossTrait.None;
            _regionalBoss = default;
            _hazardTimer = 0f;
            _regionalVariant = default;
            _slamHealTimer = 0f;
            SlamHeals = 0;
            _windupTimer = _vulnerabilityTimer = 0f;
            if (_intentView != null) _intentView.Hide();
            SetFlash(0f);
        }

        private void OnDisable()
        {
            _hazardTimer = 0f;
            if (_intentView != null) _intentView.Hide();
        }

        #endregion
    }
}
