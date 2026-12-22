using System.Collections.Generic;
using UnityEngine;

namespace TaskReccoGame.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(Rigidbody2D), typeof(Animator))]
    public sealed class EnemyBehaviour : MonoBehaviour
    {
        [SerializeField] private PlayerHealth _target;
        [SerializeField] private int _randomSeed = 37;
        [SerializeField, Min(0f)] private float _wanderDistance = 0.65f;
        [SerializeField, Min(0f)] private float _speed = 0.65f;
        [SerializeField, Min(0f)] private float _pause = 0.8f;
        [SerializeField, Min(0f)] private float _detectionRadius = 4f;
        [SerializeField, Min(0f)] private float _disengagementRadius = 6f;
        [SerializeField, Min(0.1f)] private float _leashRadius = 4.5f;
        [SerializeField, Min(0f)] private float _chaseSpeed = 1.9f;
        [SerializeField, Min(0.1f)] private float _attackRange = 1.1f;
        [SerializeField, Min(1)] private int _attackDamage = 1;
        [SerializeField, Min(0.05f)] private float _windup = 0.55f;
        [SerializeField, Min(0.05f)] private float _activeDuration = 0.22f;
        [SerializeField, Min(0.05f)] private float _recovery = 0.65f;
        [SerializeField, Min(0.05f)] private float _attackCooldown = 1.65f;
        [SerializeField, Min(0f)] private float _lungeDistance = 0.22f;
        [SerializeField, Min(0.05f)] private float _hurtDuration = 0.2f;
        [SerializeField, Min(0f)] private float _knockbackDistance = 0.35f;
        [SerializeField, Min(0.05f)] private float _knockbackDuration = 0.14f;
        [SerializeField, Min(0.05f)] private float _deathDuration = 0.5f;
        [SerializeField] private LayerMask _blockingLayers;
        [SerializeField] private SpriteRenderer _warning;

        private EnemyHealth _health;
        private Rigidbody2D _body;
        private Animator _animator;
        private SpriteRenderer _renderer;
        private Color _normalColor;
        private Vector2 _home;
        private Vector2 _destination;
        private Vector2 _attackDirection;
        private Vector2 _lungeTarget;
        private bool _engaged;
        private bool _attackApplied;
        private float _stateUntil;
        private float _stateStarted;
        private float _nextAttack;
        private float _knockbackRemaining;
        private System.Random _random;
        private string _animationState;
        private readonly List<RaycastHit2D> _casts = new();

        public EnemyState State { get; private set; }
        public string AnimationState => _animationState;
        public Vector2 SpawnPosition => _home;
        public Vector2 AttackDirection => _attackDirection;
        public int AttackCount { get; private set; }
        public int HitCount { get; private set; }

        private void Awake()
        {
            _health = GetComponent<EnemyHealth>();
            _body = GetComponent<Rigidbody2D>();
            _animator = GetComponent<Animator>();
            _renderer = GetComponent<SpriteRenderer>();
            _normalColor = _renderer.color;
            _home = _body.position;
            int seed = _randomSeed;
            foreach (char letter in _health.InstanceId)
                seed = unchecked(seed * 31 + letter);
            _random = new System.Random(seed);
        }

        private void OnEnable()
        {
            _health.Hurt += OnHurt;
            _health.Defeated += OnDefeated;
            Enter(EnemyState.Idle, _pause);
        }

        private void OnDisable()
        {
            _health.Hurt -= OnHurt;
            _health.Defeated -= OnDefeated;
            _renderer.color = _normalColor;
            if (_warning != null)
                _warning.enabled = false;
        }

        private void FixedUpdate()
        {
            if (_health.IsDefeated)
            {
                if (Time.time >= _stateUntil)
                    _renderer.enabled = false;
                return;
            }

            if (State == EnemyState.Hurt)
            {
                float distance = Mathf.Min(_knockbackRemaining, _knockbackDistance * Time.fixedDeltaTime / _knockbackDuration);
                _knockbackRemaining -= distance;
                MoveTowards(_body.position + _health.LastHitDirection * distance, float.PositiveInfinity);
                if (Time.time >= _stateUntil)
                    Enter(EnemyState.Idle, _pause * 0.25f);
                return;
            }

            if (State == EnemyState.TelegraphingAttack)
            {
                if (Time.time >= _stateUntil)
                {
                    _lungeTarget = _body.position + _attackDirection * _lungeDistance;
                    _attackApplied = false;
                    Enter(EnemyState.Attacking, _activeDuration);
                }
                return;
            }

            if (State == EnemyState.Attacking)
            {
                MoveTowards(_lungeTarget, _lungeDistance / _activeDuration);
                if (!_attackApplied && Time.time >= _stateStarted + _activeDuration * 0.5f)
                {
                    _attackApplied = true;
                    ApplyAttack();
                }
                if (Time.time >= _stateUntil)
                    Enter(EnemyState.Recovering, _recovery);
                return;
            }

            if (State == EnemyState.Recovering && Time.time < _stateUntil)
                return;

            bool targetAlive = _target != null && !_target.IsDefeated;
            Vector2 targetPosition = targetAlive ? _target.HurtboxPosition : _home;
            float distanceToTarget = Vector2.Distance(_body.position, targetPosition);
            float distanceFromHome = Vector2.Distance(_body.position, _home);
            if (_engaged && (!targetAlive || distanceToTarget > _disengagementRadius ||
                Vector2.Distance(targetPosition, _home) > _leashRadius + _attackRange))
            {
                _engaged = false;
                Enter(EnemyState.ReturningToSpawn);
            }

            if (State == EnemyState.ReturningToSpawn)
            {
                if (distanceFromHome <= 0.08f)
                    Enter(EnemyState.Idle, _pause);
                else
                    PlayAnimation(MoveTowards(_home, _chaseSpeed) ? "Move" : "Idle");
                return;
            }

            if (!_engaged && targetAlive && _detectionRadius > 0f && distanceToTarget <= _detectionRadius &&
                Vector2.Distance(targetPosition, _home) <= _leashRadius && ClearLine(targetPosition))
                _engaged = true;

            if (_engaged)
            {
                if (distanceToTarget <= _attackRange && ClearLine(targetPosition))
                {
                    if (Time.time >= _nextAttack)
                    {
                        _attackDirection = (targetPosition - _body.position).normalized;
                        if (_attackDirection == Vector2.zero)
                            _attackDirection = Vector2.down;
                        if (Mathf.Abs(_attackDirection.x) > 0.05f)
                            _renderer.flipX = _attackDirection.x < 0f;
                        _nextAttack = Time.time + _attackCooldown;
                        AttackCount++;
                        Enter(EnemyState.TelegraphingAttack, _windup);
                    }
                    else
                        Enter(EnemyState.Recovering);
                }
                else
                {
                    Enter(EnemyState.Chasing);
                    Vector2 offset = targetPosition - _body.position;
                    Vector2 goal = targetPosition - offset.normalized * (_attackRange * 0.9f);
                    PlayAnimation(MoveTowards(goal, _chaseSpeed) ? "Move" : "Idle");
                }
                return;
            }

            if (State == EnemyState.Idle && Time.time < _stateUntil)
                return;
            if (State != EnemyState.Wandering)
            {
                float angle = (float)_random.NextDouble() * Mathf.PI * 2f;
                float radius = _wanderDistance * (0.55f + (float)_random.NextDouble() * 0.45f);
                _destination = _home + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Enter(EnemyState.Wandering);
            }
            if (Vector2.Distance(_body.position, _destination) <= 0.05f || !MoveTowards(_destination, _speed))
                Enter(EnemyState.Idle, _pause * (0.8f + (float)_random.NextDouble() * 0.7f));
        }

        private bool MoveTowards(Vector2 target, float speed)
        {
            target = _home + Vector2.ClampMagnitude(target - _home, _leashRadius);
            Vector2 step = Vector2.MoveTowards(_body.position, target, speed * Time.fixedDeltaTime) - _body.position;
            if (step.sqrMagnitude < 0.000001f)
                return false;

            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(_blockingLayers.value | (1 << gameObject.layer));
            float distance = step.magnitude;
            Vector2 direction = step / distance;
            Physics2D.CircleCast(_body.position, 0.33f, direction, filter, _casts, distance + 0.02f);
            foreach (var hit in _casts)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) ||
                    (hit.collider.isTrigger && hit.collider.gameObject.layer != gameObject.layer))
                    continue;
                if (hit.distance <= 0.001f && Vector2.Dot(direction,
                    (Vector2)hit.collider.bounds.center - _body.position) < 0f)
                    continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.02f));
            }

            if (distance <= 0.001f)
                return false;
            _body.MovePosition(_body.position + direction * distance);
            _renderer.flipX = direction.x < -0.05f ? true : direction.x > 0.05f ? false : _renderer.flipX;
            return true;
        }

        private bool ClearLine(Vector2 point)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_blockingLayers);
            Physics2D.Linecast(_body.position, point, filter, _casts);
            foreach (var hit in _casts)
                if (hit.collider != null && (_target == null || !hit.collider.transform.IsChildOf(_target.transform)))
                    return false;
            return true;
        }

        private void ApplyAttack()
        {
            if (_target == null || _target.IsDefeated)
                return;
            Vector2 point = _target.Hurtbox.ClosestPoint(_body.position);
            Vector2 offset = _target.HurtboxPosition - _body.position;
            if (Vector2.Distance(_body.position, point) <= _attackRange &&
                Vector2.Dot(offset.normalized, _attackDirection) >= 0.5f && ClearLine(point) &&
                _target.TryDamage(_attackDamage, _body.position))
                HitCount++;
        }

        private void OnHurt()
        {
            _knockbackRemaining = _knockbackDistance;
            Enter(EnemyState.Hurt, _hurtDuration, true);
        }

        private void OnDefeated()
        {
            _knockbackRemaining = 0f;
            Enter(EnemyState.Dead, _deathDuration);
        }

        private void Enter(EnemyState state, float duration = 0f, bool restart = false)
        {
            if (State == state && _animationState != null && !restart)
                return;
            State = state;
            _stateStarted = Time.time;
            _stateUntil = Time.time + duration;
            _renderer.color = state == EnemyState.Hurt ? new Color(1f, 0.7f, 0.5f, 1f) : _normalColor;
            if (_warning != null)
                _warning.enabled = state == EnemyState.TelegraphingAttack;
            string animation = state switch
            {
                EnemyState.Wandering or EnemyState.Chasing or EnemyState.ReturningToSpawn => "Move",
                EnemyState.TelegraphingAttack => "Telegraph",
                EnemyState.Attacking => "Attack",
                EnemyState.Hurt => "Hurt",
                EnemyState.Dead => "Death",
                _ => "Idle"
            };
            PlayAnimation(animation, restart);
        }

        private void PlayAnimation(string animation, bool restart = false)
        {
            if (_animationState != animation || restart)
            {
                _animationState = animation;
                _animator.Play(animation, 0, 0f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _detectionRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _attackRange);
        }
    }
}
