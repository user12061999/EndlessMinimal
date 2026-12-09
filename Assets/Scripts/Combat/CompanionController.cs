using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;
using BerserkIdle.Equipment;
using BerserkIdle.Skills;

namespace BerserkIdle.Combat
{
    /// <summary>Support actor with one reusable projectile and a distinct combat role.</summary>
    public class CompanionController : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private EquipmentDataSO _weapon;
        [SerializeField] private EquipmentDataSO _headgear;
        [SerializeField] private EquipmentDataSO _outfit;
        private CompanionRole _role;
        private HeroController _hero;
        private StatManager _stats;
        private SkillVisuals _visuals;
        private int _slot;
        private float _cooldown;
        private float _poseTimer;
        private EnemyController _target;
        private uint _targetVersion;
        private float _flightRemaining;
        private BigDouble _pendingDamage;
        private LineRenderer _projectile;
        private Material _material;
        private string _animation;
        private bool _wasDeployed;
        public int ActionsExecuted { get; private set; }
        public CompanionRole Role => _role;
        public bool ProjectileInFlight => _flightRemaining > 0f;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_projectile != null) return;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            var view = GetComponent<HeroEquipmentView>();
            if (view != null)
            {
                if (_weapon != null) view.Equip(_weapon);
                if (_headgear != null) view.Equip(_headgear);
                if (_outfit != null) view.Equip(_outfit);
            }
            var shot = new GameObject("Companion Projectile");
            shot.transform.SetParent(transform, false);
            _projectile = shot.AddComponent<LineRenderer>();
            _material = new Material(Shader.Find("Sprites/Default"));
            _projectile.sharedMaterial = _material;
            _projectile.positionCount = 2;
            _projectile.startWidth = _projectile.endWidth = 0.055f;
            _projectile.sortingOrder = 150;
            _projectile.enabled = false;
        }

        public void Configure(CompanionRole role, int slot, HeroController hero, StatManager stats, SkillVisuals visuals)
        {
            EnsureInitialized();
            bool newlyDeployed = !_wasDeployed;
            _role = role;
            _slot = slot;
            _hero = hero;
            _stats = stats;
            _visuals = visuals;
            _wasDeployed = true;
            if (newlyDeployed) transform.position = BattleLane.Position(hero.transform.position.x - 1.15f - slot * 1.05f);
            _projectile.startColor = _projectile.endColor = Companions.Color(role);
        }

        public void Tick(float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);
            if (_hero == null || _stats == null || dt == 0f) return;
            if (_hero.IsDead)
            {
                CancelAction();
                Play("Idle");
                return;
            }
            _cooldown = Mathf.Max(0f, _cooldown - dt);
            _poseTimer = Mathf.Max(0f, _poseTimer - dt);
            float desiredX = _hero.transform.position.x - 1.15f - _slot * 1.05f;
            float previousX = transform.position.x;
            transform.position = BattleLane.Position(Mathf.MoveTowards(previousX, desiredX, 14f * dt));

            if (_flightRemaining > 0f)
            {
                if (!IsPendingTargetValid()) CancelAction();
                else
                {
                    _flightRemaining = Mathf.Max(0f, _flightRemaining - dt);
                    Vector3 end = (Vector3)_target.Position + Vector3.up * 0.6f;
                    Vector3 start = Vector3.Lerp(transform.position + Vector3.up * 0.65f, end, 1f - _flightRemaining / 0.25f);
                    _projectile.SetPosition(0, start);
                    _projectile.SetPosition(1, Vector3.MoveTowards(start, end, 0.35f));
                    if (_flightRemaining == 0f)
                    {
                        ResolveAttack();
                        _projectile.enabled = false;
                        _target = null;
                    }
                }
            }
            if (_cooldown <= 0f) TryAct();
            Play(_poseTimer > 0f ? "Attack" : Mathf.Abs(previousX - transform.position.x) > 0.001f ? "Walk" : "Idle");
        }

        private void TryAct()
        {
            int level = _stats.GetCompanionLevel(_role);
            if (level == 0) return;
            if (_role == CompanionRole.Priest)
            {
                if (_hero.CurrentHp >= _hero.MaxHp) return;
                _hero.Heal(_hero.MaxHp * Companions.HealingFraction(level));
                if (Application.isPlaying) CombatEffects.Emit(BerserkIdle.UI.CombatEffect.Heal, (Vector2)_hero.transform.position + Vector2.up * 0.5f);
                _visuals?.PlayBurst(_hero.transform.position, 1f, Companions.Color(_role));
            }
            else
            {
                var enemies = EnemyManager.Instance;
                _target = enemies.GetNearestEnemy(_hero.transform.position, 6f);
                if (_target == null || _target.Position.x < _hero.transform.position.x - 0.1f) return;
                _pendingDamage = _stats.TotalAtk * Companions.Power(_role, level);
                _targetVersion = _target.SpawnVersion;
                _flightRemaining = 0.25f;
                _projectile.SetPosition(0, transform.position + Vector3.up * 0.65f);
                _projectile.SetPosition(1, transform.position + Vector3.up * 0.65f + Vector3.right * 0.35f);
                _projectile.enabled = true;
            }
            ActionsExecuted++;
            _cooldown = Companions.Interval(_role);
            _poseTimer = 0.45f;
            Play("Attack", true);
        }

        private void ResolveAttack()
        {
            if (!IsPendingTargetValid()) return;
            Vector2 center = _target.Position;
            if (_role == CompanionRole.Mage)
            {
                var enemies = EnemyManager.Instance.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    if (i >= enemies.Count) continue;
                    var enemy = enemies[i];
                    if (IsValidTarget(enemy) && Mathf.Abs(enemy.Position.x - center.x) <= 1.5f) DealDamage(enemy);
                }
                _visuals?.PlayBurst(center, 1.5f, Companions.Color(_role));
            }
            else DealDamage(_target);
        }

        private void DealDamage(EnemyController enemy)
        {
            BigDouble damage = _pendingDamage * (enemy.IsBoss ? _stats.BossDamageMultiplier : 1f);
            enemy.TakeDamage(damage, false, Vector2.zero);
        }

        private static bool IsValidTarget(EnemyController enemy) => enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy;
        private bool IsPendingTargetValid() => IsValidTarget(_target) && _target.SpawnVersion == _targetVersion;

        public void CancelAction()
        {
            _flightRemaining = _poseTimer = 0f;
            _target = null;
            if (_projectile != null) _projectile.enabled = false;
        }

        private void Play(string animation, bool restart = false)
        {
            if (_animator == null || (!restart && _animation == animation)) return;
            _animation = animation;
            _animator.Play(animation, 0, 0f);
        }

        private void OnDisable()
        {
            _wasDeployed = false;
            CancelAction();
        }
        private void OnDestroy() { if (_material != null) Destroy(_material); }
    }
}
