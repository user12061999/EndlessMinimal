using System;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    public enum HeroState
    {
        Idle,
        Seek,
        Dash,
        CleaveAttack,
        Dead,
        Dodge
    }

    /// <summary>
    /// Core hero controller driving automatic combat with an optional manual boss dodge:
    /// Scan & Seek -> Auto-Dash (Afterimage) -> Cleave AoE -> Berserk Mode (1.3x scale, 2x AtkSpd).
    /// </summary>
    [RequireComponent(typeof(HeroCombat))]
    public class HeroController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 3.2f;
        [SerializeField] private float _dashSpeedMultiplier = 2.8f;
        [SerializeField] private float _dashThresholdDistance = 2.2f;
        [SerializeField] private float _seekRadius = 20f;

        [Header("Berserk Mode")]
        [SerializeField] private float _maxRage = 100f;
        [SerializeField] private float _currentRage = 0f;
        [SerializeField] private float _berserkDuration = 8f;
        [SerializeField] private float _ragePerHit = 3f;
        [SerializeField] private float _ragePerKill = 10f;
        [SerializeField] private float _berserkScaleMultiplier = 1.3f;

        [Header("References")]
        [SerializeField] private HeroCombat _combat;
        [SerializeField] private GhostTrail _ghostTrail;
        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _visualRoot;
        [SerializeField, Min(0.1f)] private float _visualScale = 0.6f;

        private HeroState _currentState = HeroState.Idle;
        private EnemyController _targetEnemy;
        private Vector2 _facingDirection = Vector2.right;
        private Vector3 _initialScale;
        private bool _isBerserk = false;
        private float _berserkTimer = 0f;
        private string _currentPlayingAnim = "";
        [Header("Survival")]
        [SerializeField] private float _respawnDelay = 3f;
        [SerializeField] private float _respawnProtection = 2f;
        [SerializeField] private float _regenerationPerSecond = 0.01f;
        private BigDouble _maxHp = 200;
        private BigDouble _currentHp = 200;
        private float _damageReduction;
        private float _rageMultiplier = 1f;
        private float _respawnTimer;
        private float _protectionTimer;
        private float _rushTimer;
        private float _rushSpeed = 1f;
        private bool _vitalsInitialized;
        private EnemyManager _subscribedEnemies;
        public const float DodgeCooldown = 6f;
        public const float DodgeDuration = 0.18f;
        public const float PerfectDodgeWindow = 0.5f;
        private float _dodgeCooldown;
        private float _dodgeMoveTimer;
        private float _dodgeTargetX;
        private EnemyController _dodgedBoss;
        private uint _dodgedBossVersion;
        private int _dodgeStartingImpacts;
        private bool _perfectDodge;
        public event Action OnDodgeCounterattackReady;
        public float DodgeRemaining => Mathf.Max(0f, _dodgeCooldown);
        public bool IsDodging => _dodgeMoveTimer > 0f || (_dodgedBoss != null && _dodgedBoss.SpawnVersion == _dodgedBossVersion
            && !_dodgedBoss.IsDead && _dodgedBoss.gameObject.activeInHierarchy && _dodgedBoss.IsWindingUp);
        public bool CanDodge
        {
            get
            {
                var stage = StageManager.Instance;
                var boss = stage != null ? stage.CurrentBoss : null;
                return !IsDead && !IsDodging && _dodgeCooldown <= 0f && boss != null && boss.IsWindingUp
                    && Mathf.Abs(transform.position.x - boss.HeavyAttackCenter.x) <= EnemyController.HeavyAttackRadius;
            }
        }

        public bool TryDodge()
        {
            if (!CanDodge) return false;
            EnsureInitialized();
            _dodgedBoss = StageManager.Instance.CurrentBoss;
            _dodgedBossVersion = _dodgedBoss.SpawnVersion;
            _dodgeStartingImpacts = _dodgedBoss.HeavyAttacksExecuted;
            _perfectDodge = _dodgedBoss.IsPerfectDodgeWindow;
            _dodgeTargetX = Mathf.Min(transform.position.x - 3.4f,
                _dodgedBoss.HeavyAttackCenter.x - EnemyController.HeavyAttackRadius - 0.55f);
            _dodgeCooldown = DodgeCooldown;
            _dodgeMoveTimer = DodgeDuration;
            _attackTimer = 0f;
            _hasDealtDamageThisAttack = true;
            _targetEnemy = null;
            _combat.ResetCombo();
            _currentState = HeroState.Dodge;
            if (_ghostTrail != null) _ghostTrail.IsEmitting = true;
            if (Application.isPlaying) AudioManager.Play(AudioCue.Dodge);
            if (Application.isPlaying) CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Dodge, (Vector2)transform.position + Vector2.up * 0.45f);
            return true;
        }

        private void CancelDodge()
        {
            _dodgeMoveTimer = 0f;
            _dodgedBoss = null;
            _perfectDodge = false;
            if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
        }

        public bool IsDead => _currentState == HeroState.Dead;
        public BigDouble CurrentHp => _currentHp;
        public BigDouble MaxHp => _maxHp;
        public float RespawnRemaining => Mathf.Max(0f, _respawnTimer);
        public float GroundMovementMultiplier => StageManager.Instance != null && StageManager.Instance.CurrentBoss != null
            ? StageManager.Instance.CurrentBoss.GroundMovementMultiplier(transform.position) : 1f;
        public float AttackSpeedMultiplier => (_isBerserk ? 2f : 1f) * (_rushTimer > 0f ? _rushSpeed : 1f)
            * (StageManager.Instance != null && StageManager.Instance.CurrentBoss != null
                ? StageManager.Instance.CurrentBoss.GroundAttackSpeedMultiplier(transform.position) : 1f);
        public event Action OnDied;
        public event Action OnRespawned;
        public event Action OnHealthChanged;

        public void ConfigureVitals(BigDouble maxHp, float reduction, float rageMultiplier)
        {
            BigDouble ratio = _vitalsInitialized && _maxHp > 0 ? _currentHp / _maxHp : BigDouble.One;
            _maxHp = BigDouble.Max(1, maxHp);
            _currentHp = _maxHp * ratio;
            _damageReduction = Mathf.Clamp((float)Math.Round(reduction, 4), 0f, 0.75f);
            _rageMultiplier = Mathf.Max(0f, rageMultiplier);
            _vitalsInitialized = true;
            OnHealthChanged?.Invoke();
        }

        public void Heal(BigDouble amount)
        {
            if (IsDead || amount <= 0) return;
            _currentHp = BigDouble.Min(_maxHp, _currentHp + amount);
            OnHealthChanged?.Invoke();
        }

        public void GrantBloodRush(float duration, float speedMultiplier)
        {
            if (IsDead) return;
            _rushTimer = Mathf.Max(_rushTimer, duration);
            _rushSpeed = Mathf.Max(1f, speedMultiplier);
        }

        public void TakeDamage(BigDouble damage)
        {
            if (IsDead || _protectionTimer > 0f || damage <= 0) return;
            _currentHp = BigDouble.Max(0, _currentHp - damage * (1.0 - (double)_damageReduction));
            OnHealthChanged?.Invoke();
            if (_currentHp > 0) return;
            _currentState = HeroState.Dead;
            CancelDodge();
            _respawnTimer = _respawnDelay;
            _attackTimer = 0f;
            _targetEnemy = null;
            _rushTimer = 0f;
            _combat.ResetCombo();
            ExitBerserk();
            if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
            if (_animator != null) _animator.speed = 1f;
            PlayHeroAnim("Idle", true);
            OnDied?.Invoke();
            StageManager.Instance?.HandleHeroDeath();
        }

        private void Respawn()
        {
            _currentHp = _maxHp;
            _currentState = HeroState.Idle;
            _protectionTimer = _respawnProtection;
            _combat.ResetCooldown();
            OnHealthChanged?.Invoke();
            OnRespawned?.Invoke();
        }

        // Attack timing & commitment
        private float _attackDuration = 0.35f;
        private float _attackTimer = 0f;
        private bool _hasDealtDamageThisAttack = false;

        public HeroState CurrentState => _currentState;
        public bool IsBerserk => _isBerserk;
        public float RagePercent => Mathf.Clamp01(_currentRage / _maxRage);
        public Vector2 FacingDirection => _facingDirection;

        public event Action<bool> OnBerserkStateChanged;
        public event Action<float> OnRageChanged;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_combat == null) _combat = GetComponent<HeroCombat>();
            if (_ghostTrail == null) _ghostTrail = GetComponent<GhostTrail>();
            if (_visualRoot == null) _visualRoot = transform.Find("VisualRoot") ?? transform;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();

            if (_initialScale == Vector3.zero && _visualRoot != null)
            {
                _initialScale = Vector3.one * _visualScale;
                _visualRoot.localScale = _initialScale;
            }
        }

        private void Start()
        {
            if (GetComponent<PartyManager>() == null) gameObject.AddComponent<PartyManager>();
            if (GetComponent<BerserkIdle.UI.HeroHealthBarUI>() == null)
                gameObject.AddComponent<BerserkIdle.UI.HeroHealthBarUI>();
            _subscribedEnemies = EnemyManager.Instance;
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.SetHeroTransform(this.transform);
                _subscribedEnemies.OnEnemyKilled += HandleEnemyKilled;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedEnemies != null)
            {
                _subscribedEnemies.OnEnemyKilled -= HandleEnemyKilled;
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            dt = Mathf.Max(0f, dt);
            _dodgeCooldown = Mathf.Max(0f, _dodgeCooldown - dt);
            transform.position = BattleLane.Position(transform.position.x, transform.position.z);
            if (IsDead)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f) Respawn();
                return;
            }
            _protectionTimer = Mathf.Max(0f, _protectionTimer - dt);
            _rushTimer = Mathf.Max(0f, _rushTimer - dt);
            if (_currentHp < _maxHp) Heal(_maxHp * (_regenerationPerSecond * dt));
            _combat.TickCooldown(dt);

            UpdateBerserk(dt);
            if (_dodgedBoss != null)
            {
                if (_dodgedBoss.IsDead || !_dodgedBoss.gameObject.activeInHierarchy || _dodgedBoss.SpawnVersion != _dodgedBossVersion)
                    CancelDodge();
                else if (_dodgeMoveTimer > 0f)
                {
                    float step = Mathf.Min(dt, _dodgeMoveTimer);
                    transform.position = BattleLane.Position(Mathf.Lerp(transform.position.x, _dodgeTargetX, step / _dodgeMoveTimer), transform.position.z);
                    _dodgeMoveTimer = Mathf.Max(0f, _dodgeMoveTimer - step);
                    _currentState = HeroState.Dodge;
                    UpdateAnimator();
                    return;
                }
                else if (_dodgedBoss.IsWindingUp)
                {
                    _currentState = HeroState.Idle;
                    if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
                    UpdateAnimator();
                    return;
                }
                else
                {
                    if (_dodgedBoss.HeavyAttacksExecuted > _dodgeStartingImpacts && !_dodgedBoss.LastHeavyAttackHitHero)
                    {
                        _combat.GrantDodgeCounterattack(_perfectDodge);
                        OnDodgeCounterattackReady?.Invoke();
                    }
                    CancelDodge();
                }
            }
            var boss = StageManager.Instance != null ? StageManager.Instance.CurrentBoss : null;
            if (boss != null && boss.HasGroundHazard && !boss.IsInsideGroundHazard(transform.position)
                && transform.position.x < boss.HazardCenter.x && boss.Position.x > transform.position.x + _combat.AttackRange)
            {
                // Keep a successful dodge safe while the lingering ground effect resolves.
                _currentState = HeroState.Idle;
                if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
                UpdateAnimator();
                return;
            }
            UpdateCombatLoop(dt);
            UpdateAnimator();
        }

        private void UpdateCombatLoop(float dt)
        {
            // Lock and play through attack swing commitment
            if (_attackTimer > 0f)
            {
                _attackTimer -= dt;
                _currentState = HeroState.CleaveAttack;
                if (_ghostTrail != null) _ghostTrail.IsEmitting = false;

                // Deliver damage at blade apex (~40% through swing)
                if (!_hasDealtDamageThisAttack && _attackTimer <= _attackDuration * 0.6f)
                {
                    _hasDealtDamageThisAttack = true;
                    int hitCount = _combat.ExecuteCleave(_facingDirection, _isBerserk, 0f, out bool triggeredCrit);
                    if (hitCount > 0)
                    {
                        AddRage(_ragePerHit * hitCount);
                    }
                }
                return;
            }

            Vector2 myPos = transform.position;

            // 1. Scan & Seek target
            if (_targetEnemy == null || _targetEnemy.IsDead || !_targetEnemy.gameObject.activeInHierarchy)
            {
                _targetEnemy = EnemyManager.Instance.GetNearestEnemy(myPos, _seekRadius);
            }

            if (_targetEnemy == null)
            {
                // Keep marching between encounters, so the battlefield scrolls continuously.
                _currentState = HeroState.Seek;
                _facingDirection = Vector2.right;
                UpdateFacingVisual();
                if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
                transform.position = BattleLane.Position(myPos.x + _moveSpeed * 0.4f * dt);
                return;
            }

            float toTarget = _targetEnemy.Position.x - myPos.x;
            float dist = Mathf.Abs(toTarget);

            // Update Facing Direction
            if (Mathf.Abs(toTarget) > 0.05f)
            {
                _facingDirection = BattleLane.Direction(toTarget);
                UpdateFacingVisual();
            }

            // 2. Dash vs Seek vs Cleave Attack
            if (dist > _combat.AttackRange)
            {
                if (dist > _dashThresholdDistance)
                {
                    // Auto-Dash (3x speed + Afterimage)
                    _currentState = HeroState.Dash;
                    if (_ghostTrail != null) _ghostTrail.IsEmitting = true;
                    float speed = _moveSpeed * _dashSpeedMultiplier * (_isBerserk ? 1.25f : 1.0f) * (_rushTimer > 0f ? _rushSpeed : 1f) * GroundMovementMultiplier;
                    transform.position = BattleLane.Position(myPos.x + Mathf.Sign(toTarget) * Mathf.Min(dist - _combat.AttackRange, speed * dt));
                }
                else
                {
                    // Normal approach
                    _currentState = HeroState.Seek;
                    if (_ghostTrail != null) _ghostTrail.IsEmitting = false;
                    float speed = _moveSpeed * (_isBerserk ? 1.25f : 1.0f) * (_rushTimer > 0f ? _rushSpeed : 1f) * GroundMovementMultiplier;
                    transform.position = BattleLane.Position(myPos.x + Mathf.Sign(toTarget) * Mathf.Min(dist - _combat.AttackRange, speed * dt));
                }
            }
            else
            {
                // 3. Cleave Attack
                _currentState = HeroState.CleaveAttack;
                if (_ghostTrail != null) _ghostTrail.IsEmitting = false;

                if (_combat.CanAttack())
                {
                    ExecuteAttack();
                }
            }
        }

        private void ExecuteAttack()
        {
            float atkSpeedMult = AttackSpeedMultiplier;
            float groundSpeed = StageManager.Instance != null && StageManager.Instance.CurrentBoss != null
                ? StageManager.Instance.CurrentBoss.GroundAttackSpeedMultiplier(transform.position) : 1f;
            _combat.ResetCooldown(atkSpeedMult / groundSpeed);

            _attackDuration = 0.35f / atkSpeedMult;
            _attackTimer = _attackDuration;
            _hasDealtDamageThisAttack = false;

            PlayHeroAnim("Attack", true);
            if (_animator != null)
            {
                _animator.speed = atkSpeedMult;
            }
        }

        private void UpdateFacingVisual()
        {
            EnsureInitialized();
            if (_visualRoot != null)
            {
                Vector3 s = _visualRoot.localScale;
                float absX = Mathf.Abs(_initialScale.x) * (_isBerserk ? _berserkScaleMultiplier : 1f);
                s.x = _facingDirection.x < 0 ? -absX : absX;
                _visualRoot.localScale = s;
            }
        }

        #region Berserk Mode Logic

        public void AddRage(float amount)
        {
            EnsureInitialized();
            if (_isBerserk || IsDead) return;

            _currentRage = Mathf.Min(_maxRage, _currentRage + amount * _rageMultiplier);
            OnRageChanged?.Invoke(RagePercent);

            if (_currentRage >= _maxRage)
            {
                EnterBerserk();
            }
        }

        private void EnterBerserk()
        {
            EnsureInitialized();
            _isBerserk = true;
            _berserkTimer = _berserkDuration;

            if (_ghostTrail != null)
            {
                _ghostTrail.IsBerserk = true;
            }

            // Scale up character (1.3x)
            if (_visualRoot != null)
            {
                _visualRoot.localScale = _initialScale * _berserkScaleMultiplier;
                UpdateFacingVisual();
            }

            OnBerserkStateChanged?.Invoke(true);
        }

        private void ExitBerserk()
        {
            _isBerserk = false;
            _currentRage = 0f;
            _berserkTimer = 0f;

            if (_ghostTrail != null)
            {
                _ghostTrail.IsBerserk = false;
            }

            // Scale back to normal
            if (_visualRoot != null)
            {
                _visualRoot.localScale = _initialScale;
                UpdateFacingVisual();
            }

            OnBerserkStateChanged?.Invoke(false);
            OnRageChanged?.Invoke(0f);
        }

        private void UpdateBerserk(float dt)
        {
            if (!_isBerserk) return;

            _berserkTimer -= dt;
            _currentRage = Mathf.Clamp01(_berserkTimer / _berserkDuration) * _maxRage;
            OnRageChanged?.Invoke(RagePercent);

            if (_berserkTimer <= 0f)
            {
                ExitBerserk();
            }
        }

        private void HandleEnemyKilled(EnemyController enemy)
        {
            AddRage(_ragePerKill);
        }

        #endregion

        private void PlayHeroAnim(string animName, bool forceRestart = false)
        {
            if (_animator == null) return;
            if (!forceRestart && _currentPlayingAnim == animName) return;

            _currentPlayingAnim = animName;
            _animator.Play(animName, 0, 0f);
        }

        private void UpdateAnimator()
        {
            if (_animator == null) return;

            if (_currentState == HeroState.CleaveAttack)
            {
                // Attack animation is triggered in ExecuteAttack()
                return;
            }

            if (_currentState == HeroState.Dash || _currentState == HeroState.Dodge)
            {
                _animator.speed = _isBerserk ? 1.5f : 1.25f;
                PlayHeroAnim("Run");
            }
            else if (_currentState == HeroState.Seek)
            {
                _animator.speed = _isBerserk ? 1.2f : 1.0f;
                PlayHeroAnim("Walk");
            }
            else
            {
                _animator.speed = 1.0f;
                PlayHeroAnim("Idle");
            }
        }
    }
}
