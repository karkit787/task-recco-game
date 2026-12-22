using UnityEngine;
using UnityEngine.InputSystem;

namespace TaskReccoGame.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        [SerializeField] private InputActionReference _moveAction;
        [SerializeField, Min(0f)] private float _movementSpeed = 5f;

        private Progression.PlayerCapabilities _capabilities;
        private PlayerInteraction _interaction;
        public float EffectiveSpeed => _movementSpeed * (_capabilities != null ?
            _capabilities.GetEffectiveValue(Progression.CapabilityType.Movement, 1f) : 1f);

        private Rigidbody2D _rigidbody;
        private TaskReccoGame.Combat.PlayerCombat _combat;
        private TaskReccoGame.Combat.PlayerHealth _health;
        private Vector2 _movementInput;

        public Vector2 MovementInput => _movementInput;
        
        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _capabilities = GetComponent<Progression.PlayerCapabilities>();
            _interaction = GetComponent<PlayerInteraction>();
            _combat = GetComponent<TaskReccoGame.Combat.PlayerCombat>();
            _health = GetComponent<TaskReccoGame.Combat.PlayerHealth>();
        }

        private void OnEnable()
        {
            if (_moveAction == null)
            {
                Debug.LogError("PlayerMovement requires a Move input action reference.", this);
                enabled = false;
                return;
            }

            _moveAction.action.Enable();
        }

        private void OnDisable()
        {
            _movementInput = Vector2.zero;

            if (_moveAction != null)
            {
                _moveAction.action.Disable();
            }
        }

        private void Update()
        {
            if ((_interaction != null && (_interaction.UpgradesOpen || _interaction.GuildOpen)) || (_health != null && _health.IsDefeated))
            {
                _movementInput = Vector2.zero;
                return;
            }
            _movementInput = Vector2.ClampMagnitude(_moveAction.action.ReadValue<Vector2>(), 1f);
        }

        private void FixedUpdate()
        {
            if (_health != null)
            {
                if (_health.IsDefeated)
                    return;
                if (_health.IsHurt)
                {
                    _rigidbody.MovePosition(_rigidbody.position + _health.ConsumeKnockback(Time.fixedDeltaTime));
                    return;
                }
            }

            if (_combat != null && _combat.IsAttacking)
                return;

            Vector2 displacement = _movementInput * (EffectiveSpeed * Time.fixedDeltaTime);
            _rigidbody.MovePosition(_rigidbody.position + displacement);
        }
    }
}
