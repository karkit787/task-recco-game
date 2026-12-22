using System;
using System.Collections.Generic;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TaskReccoGame.Combat
{
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerAnimation), typeof(PlayerInteraction), typeof(PlayerProgression))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField, Min(0.1f)] private float _range = 1.5f;
        [SerializeField, Min(0.1f)] private float _width = 1.1f;
        [SerializeField, Min(0f)] private float _hitPause = 0.06f;
        [SerializeField] private bool _showGizmos = true;
        [SerializeField, Min(1)] private int _damage = 1;
        [SerializeField, Min(0.05f)] private float _duration = 0.4f;
        [SerializeField, Min(0f)] private float _hitTime = 0.18f;
        [SerializeField, Min(0.05f)] private float _cooldown = 0.55f;
        [SerializeField] private LayerMask _enemyLayers;
        [SerializeField] private LayerMask _blockingLayers;

        private PlayerCapabilities _capabilities;
        public int EffectiveDamage => _capabilities != null ?
            (int)_capabilities.GetEffectiveValue(CapabilityType.Combat, _damage) : _damage;

        private PlayerAnimation _animation;
        private PlayerMovement _movement;
        private PlayerInteraction _interaction;
        private PlayerProgression _progression;
        private PlayerActiveObjectives _active;
        private Animator _animator;
        private PlayerHealth _health;
        private float _pauseUntil;
        private bool _paused;
        private InputAction _attack;
        private float _attackStarted;
        private float _nextAttack;
        private bool _hitApplied;
        private readonly List<Collider2D> _hits = new();
        private readonly List<RaycastHit2D> _obstacles = new();
        private readonly HashSet<EnemyHealth> _visited = new();

        public bool IsAttacking { get; private set; }
        public Vector2 AttackDirection { get; private set; }
        public int AttackCount { get; private set; }
        public int ConfirmedHitCount { get; private set; }
        public event Action AttackStarted;
        public event Action<EnemyHealth> HitConfirmed;
        public event Action<string> Feedback;

        private void Awake()
        {
            _animation = GetComponent<PlayerAnimation>();
            _capabilities = GetComponent<PlayerCapabilities>();
            _movement = GetComponent<PlayerMovement>();
            _interaction = GetComponent<PlayerInteraction>();
            _progression = GetComponent<PlayerProgression>();
            _active = GetComponent<PlayerActiveObjectives>();
            _animator = GetComponent<Animator>();
            _health = GetComponent<PlayerHealth>();
            _attack = _inputActions != null ? _inputActions.FindAction("Player/Attack") : null;
            if (_attack == null || _enemyLayers.value == 0 || _hitTime >= _duration)
            {
                Debug.LogError("PlayerCombat requires a valid Attack action, enemy layer and hit time.", this);
                enabled = false;
            }
        }

        private void OnEnable() => _attack?.Enable();

        private void OnDisable()
        {
            _attack?.Disable();
            RestoreAnimationSpeed();
            if (IsAttacking)
                EndAttack();
        }

        private bool IsCarrying()
        {
            foreach (var objective in _active.Objectives)
                if (objective.Definition.Type == ObjectiveType.Delivery && objective.DeliveryStage == DeliveryStage.CarryingParcel)
                    return true;
            return false;
        }

        private void Update()
        {
            if (IsAttacking)
            {
                if (_interaction.IsModalOpen || IsCarrying() || (_health != null && (_health.IsHurt || _health.IsDefeated)))
                {
                    EndAttack();
                    return;
                }

                if (_paused)
                {
                    if (Time.unscaledTime < _pauseUntil)
                        return;
                    RestoreAnimationSpeed();
                }

                float elapsed = Time.time - _attackStarted;
                if (!_hitApplied && elapsed >= _hitTime)
                {
                    _hitApplied = true;
                    ApplyHit();
                }
                if (elapsed >= _duration)
                    EndAttack();
                return;
            }

            if (!_attack.WasPressedThisFrame() || Time.time < _nextAttack || _interaction.IsModalOpen ||
                (_health != null && (_health.IsHurt || _health.IsDefeated)))
                return;
            if (IsCarrying())
            {
                Feedback?.Invoke("Deliver the parcel before attacking.");
                return;
            }

            AttackDirection = _animation.FacingDirection;
            string state = AttackDirection.x > 0 ? "AttackRight" : AttackDirection.x < 0 ? "AttackLeft" :
                AttackDirection.y > 0 ? "AttackUp" : "AttackDown";
            _animator.Play(state, 0, 0f);
            IsAttacking = true;
            AttackCount++;
            _hitApplied = false;
            _attackStarted = Time.time;
            _nextAttack = Time.time + Mathf.Max(_cooldown, _duration + _hitPause);
            AttackStarted?.Invoke();
        }

        private void EndAttack()
        {
            IsAttacking = false;
            RestoreAnimationSpeed();
            _animator.Play(_movement.MovementInput.sqrMagnitude > 0.001f ? "Walk" : "Idle", 0, 0f);
        }

        private void ApplyHit()
        {
            Vector2 origin = transform.position;
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(_enemyLayers);
            Vector2 attackCenter = origin + AttackDirection * (_range * 0.5f);
            float angle = Mathf.Atan2(AttackDirection.y, AttackDirection.x) * Mathf.Rad2Deg;
            Physics2D.OverlapBox(attackCenter, new Vector2(_range, _width), angle, filter, _hits);
            _visited.Clear();
            string message = null;
            bool completed = false;
            bool hitConfirmed = false;
            foreach (var hit in _hits)
            {
                var enemy = hit.GetComponentInParent<EnemyHealth>();
                if (enemy == null || enemy.IsDefeated || !_visited.Add(enemy))
                    continue;

                Vector2 direction = (Vector2)enemy.transform.position - origin;
                Vector2 side = new(-AttackDirection.y, AttackDirection.x);
                float forward = Vector2.Dot(direction, AttackDirection);
                if (forward <= 0f || forward > _range || Mathf.Abs(Vector2.Dot(direction, side)) > _width * 0.5f ||
                    IsBlocked(origin, enemy.transform.position))
                    continue;

                if (!enemy.TryDamageFrom(_progression, EffectiveDamage, AttackDirection))
                {
                    message ??= "Accept the combat objective before attacking its enemies.";
                    continue;
                }

                hitConfirmed = true;
                ConfirmedHitCount++;
                HitConfirmed?.Invoke(enemy);
                if (enemy.Objective != null && !enemy.Objective.IsAvailable)
                    completed = true;
                message = enemy.IsDefeated
                    ? $"{enemy.EnemyType} defeated ({enemy.Objective.DefeatProgress}/{enemy.Objective.RequiredQuantity})"
                    : $"{enemy.EnemyType}: {enemy.CurrentHealth}/{enemy.MaxHealth} HP";
            }

            if (hitConfirmed && _hitPause > 0f)
            {
                _paused = true;
                _pauseUntil = Time.unscaledTime + _hitPause;
                _attackStarted += _hitPause;
                _animator.speed = 0f;
            }
            if (!completed && message != null)
                Feedback?.Invoke(message);
        }

        private void RestoreAnimationSpeed()
        {
            if (!_paused)
                return;
            _paused = false;
            if (_animator != null)
                _animator.speed = 1f;
        }

        private void OnDrawGizmosSelected()
        {
            if (!_showGizmos)
                return;
            Vector2 direction = Application.isPlaying && _animation != null ? _animation.FacingDirection : Vector2.down;
            Vector3 origin = transform.position;
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            Gizmos.DrawLine(origin, origin + (Vector3)direction * _range);
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(origin + (Vector3)direction * (_range * 0.5f),
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(_range, _width, 0.05f));
            Gizmos.matrix = previous;
        }

        private bool IsBlocked(Vector2 origin, Vector2 target)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_blockingLayers);
            Physics2D.Linecast(origin, target, filter, _obstacles);
            foreach (var hit in _obstacles)
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                    return true;
            return false;
        }
    }
}
