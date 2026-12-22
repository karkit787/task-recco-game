using System;
using TaskReccoGame.Objectives;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D), typeof(SpriteRenderer))]
    public sealed class EnemyHealth : MonoBehaviour
    {
        [SerializeField] private string _instanceId;
        [SerializeField] private string _enemyType;
        [SerializeField, Min(1)] private int _maxHealth = 3;
        [SerializeField] private WorldObjective _objective;

        public string InstanceId => _instanceId;
        public string EnemyType => _enemyType;
        public int MaxHealth => _maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDefeated => CurrentHealth <= 0;
        public WorldObjective Objective => _objective;
        public Vector2 LastHitDirection { get; private set; }

        public event Action Hurt;
        public event Action<int> HitConfirmed;
        public event Action Defeated;

        private void Awake()
        {
            CurrentHealth = _maxHealth;
            if (string.IsNullOrWhiteSpace(_instanceId) || _objective == null ||
                _objective.Definition.Type != ObjectiveType.Combat || _maxHealth <= 0)
            {
                Debug.LogError("EnemyHealth requires an ID, combat objective and positive health.", this);
                enabled = false;
            }
        }

        public bool TryDamage(PlayerProgression player, int damage) =>
            TryDamageFrom(player, damage, player != null ? ((Vector2)transform.position - (Vector2)player.transform.position).normalized : Vector2.zero);

        internal bool TryDamageFrom(PlayerProgression player, int damage, Vector2 direction)
        {
            if (!isActiveAndEnabled || IsDefeated || damage <= 0 || !_objective.CanDamageEnemy(player))
                return false;

            LastHitDirection = direction.normalized;
            int applied = Mathf.Min(CurrentHealth, damage);
            CurrentHealth -= applied;
            HitConfirmed?.Invoke(applied);
            if (IsDefeated)
            {
                foreach (var collider in GetComponentsInChildren<Collider2D>(true))
                    collider.enabled = false;
                _objective.TryRecordDefeat(player, this);
                Defeated?.Invoke();
            }
            else
            {
                Hurt?.Invoke();
            }
            return true;
        }
    }
}
