using UnityEngine;

namespace TaskReccoGame.Player
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(PlayerMovement))]
    public sealed class PlayerAnimation : MonoBehaviour
    {
        private static readonly int MoveXHash =
            Animator.StringToHash("MoveX");

        private static readonly int MoveYHash =
            Animator.StringToHash("MoveY");

        private static readonly int SpeedHash =
            Animator.StringToHash("Speed");

        private Animator _animator;
        private PlayerMovement _playerMovement;
        private TaskReccoGame.Combat.PlayerCombat _combat;
        private TaskReccoGame.Combat.PlayerHealth _health;
        public Vector2 FacingDirection { get; private set; } = Vector2.down;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _combat = GetComponent<TaskReccoGame.Combat.PlayerCombat>();
            _health = GetComponent<TaskReccoGame.Combat.PlayerHealth>();
            _playerMovement = GetComponent<PlayerMovement>();
            
            // Default facing direction: down
            _animator.SetFloat(MoveXHash, 0f);
            _animator.SetFloat(MoveYHash, -1f);
            _animator.SetFloat(SpeedHash, 0f);
        }

        private void Update()
        {
            if (_health != null && (_health.IsDefeated || _health.IsHurt))
            {
                _animator.SetFloat(SpeedHash, 0f);
                return;
            }
            if (_combat != null && _combat.IsAttacking)
                return;

            Vector2 movement = _playerMovement.MovementInput;

            if (movement.sqrMagnitude > 0.001f)
            {
                FacingDirection = Mathf.Abs(movement.x) > Mathf.Abs(movement.y)
                    ? new Vector2(Mathf.Sign(movement.x), 0f)
                    : new Vector2(0f, Mathf.Sign(movement.y));
                _animator.SetFloat(MoveXHash, movement.x);
                _animator.SetFloat(MoveYHash, movement.y);
            }

            _animator.SetFloat(SpeedHash, movement.sqrMagnitude);
        }
    }
}