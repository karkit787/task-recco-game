using System;
using TaskReccoGame.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maxHealth = 5;
        [SerializeField, Min(0f)] private float _invulnerability = 0.8f;
        [SerializeField, Min(0f)] private float _hurtDuration = 0.14f;
        [SerializeField, Min(0f)] private float _knockbackDistance = 0.28f;
        [SerializeField] private Collider2D _hurtbox;

        private SpriteRenderer _renderer;
        private PlayerInteraction _interaction;
        private Color _normalColor;
        private float _immuneUntil;
        private float _hurtUntil;
        private Vector2 _knockbackDirection;
        private float _knockbackRemaining;
        private bool _restarting;

        private TaskReccoGame.Progression.PlayerCapabilities _capabilities;
        private int _effectiveMaxHealth;
        public int MaxHealth => _effectiveMaxHealth > 0 ? _effectiveMaxHealth : _maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDefeated => CurrentHealth <= 0;
        public bool IsInvulnerable => Time.time < _immuneUntil;
        public bool IsHurt => Time.time < _hurtUntil;
        public Vector2 HurtboxPosition => _hurtbox.bounds.center;
        public Collider2D Hurtbox => _hurtbox;

        public event Action Changed;
        public event Action<int, Vector2> Damaged;
        public event Action Defeated;

        private void Awake()
        {
            _capabilities = GetComponent<TaskReccoGame.Progression.PlayerCapabilities>();
            _effectiveMaxHealth = ConfiguredMaxHealth();
            CurrentHealth = MaxHealth;
            _renderer = GetComponent<SpriteRenderer>();
            _interaction = GetComponent<PlayerInteraction>();
            _normalColor = _renderer.color;
            if (_hurtbox == null || !_hurtbox.isTrigger)
            {
                Debug.LogError("PlayerHealth requires a body hurtbox trigger.", this);
                enabled = false;
            }
        }

        private int ConfiguredMaxHealth() => _capabilities == null ? _maxHealth :
            (int)_capabilities.GetEffectiveValue(TaskReccoGame.Progression.CapabilityType.Armour, _maxHealth);

        private void OnEnable()
        {
            if (_capabilities != null) _capabilities.Changed += RefreshMaxHealth;
            RefreshMaxHealth();
        }

        private void RefreshMaxHealth()
        {
            int maximum = ConfiguredMaxHealth();
            if (maximum == _effectiveMaxHealth) return;
            if (!IsDefeated)
                CurrentHealth = Mathf.Clamp(CurrentHealth + maximum - _effectiveMaxHealth, 1, maximum);
            _effectiveMaxHealth = maximum;
            Changed?.Invoke();
        }

        public bool TryDamage(int damage, Vector2 source)
        {
            if (!isActiveAndEnabled || IsDefeated || IsInvulnerable || damage <= 0 ||
                (_interaction != null && _interaction.InspectedObjective != null))
                return false;

            int applied = Mathf.Min(CurrentHealth, damage);
            CurrentHealth -= applied;
            _immuneUntil = Time.time + _invulnerability;
            _hurtUntil = Time.time + _hurtDuration;
            _knockbackDirection = (HurtboxPosition - source).normalized;
            _knockbackRemaining = _knockbackDistance;
            Changed?.Invoke();
            Damaged?.Invoke(applied, source);
            if (IsDefeated)
            {
                _hurtbox.enabled = false;
                Defeated?.Invoke();
            }
            return true;
        }

        // PlayerMovement owns Rigidbody2D motion, including the finite hurt displacement.
        internal Vector2 ConsumeKnockback(float deltaTime)
        {
            float distance = Mathf.Min(_knockbackRemaining,
                _knockbackDistance * deltaTime / Mathf.Max(_hurtDuration, 0.01f));
            _knockbackRemaining -= distance;
            return _knockbackDirection * distance;
        }

        private void Update()
        {
            if (IsDefeated && !_restarting && Keyboard.current?.rKey.wasPressedThisFrame == true)
            {
                _restarting = true;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void LateUpdate()
        {
            _renderer.color = IsDefeated ? new Color(0.55f, 0.4f, 0.4f, 1f) :
                IsHurt || (IsInvulnerable && Mathf.FloorToInt(Time.time * 12f) % 2 == 0)
                    ? new Color(1f, 0.48f, 0.48f, 1f) : _normalColor;
        }

        private void OnDisable()
        {
            if (_capabilities != null) _capabilities.Changed -= RefreshMaxHealth;
            if (_renderer != null)
                _renderer.color = _normalColor;
        }
    }
}


