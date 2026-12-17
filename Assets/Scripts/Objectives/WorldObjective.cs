using System;
using System.Collections.Generic;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Objectives
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class WorldObjective : MonoBehaviour
    {
        [SerializeField] private string _instanceId;
        [SerializeField] private ObjectiveDefinition _definition;
        [SerializeField] private SpriteRenderer _marker;
        [SerializeField] private Color _completedColor = Color.gray;

        private ObjectiveInstance _instance;

        // Gameplay discovery only. Each player builds their own view of this active set.
        private static readonly List<WorldObjective> _activeObjectives = new();
        internal static IReadOnlyList<WorldObjective> ActiveObjectives { get; } = _activeObjectives.AsReadOnly();

        public string InstanceId => _instanceId;
        public ObjectiveDefinition Definition => _definition;
        public Vector2 WorldPosition => transform.position;
        public ObjectiveState State => _instance?.State ?? ObjectiveState.Available;
        public bool IsAvailable => isActiveAndEnabled && _instance?.State == ObjectiveState.Available;

        public event Action<WorldObjective> Completed;

        private void Awake()
        {
            if (_definition == null || string.IsNullOrWhiteSpace(_definition.Id) ||
                string.IsNullOrWhiteSpace(_instanceId) || _definition.Type != ObjectiveType.Interaction ||
                _definition.CoinReward < 0 || _definition.ScoreReward < 0)
            {
                Debug.LogError("WorldObjective requires a valid Interaction definition, rewards, and instance ID.", this);
                enabled = false;
                return;
            }

            _instance = new ObjectiveInstance(_definition);
        }

        private void OnEnable()
        {
            if (_instance != null)
            {
                _activeObjectives.Add(this);
            }
        }

        private void OnDisable()
        {
            _activeObjectives.Remove(this);
        }

        internal void SetMarkerVisible(bool visible)
        {
            if (_marker != null && _marker.enabled != visible)
            {
                _marker.enabled = visible;
            }
        }

        public void Interact(PlayerProgression player)
        {
            if (!IsAvailable || player == null || !_instance.TryComplete())
            {
                return;
            }

            player.AddCoins(_definition.CoinReward);
            player.AddScore(_definition.ScoreReward);

            if (_marker != null)
            {
                _marker.color = _completedColor;
            }

            Debug.Log($"Objective completed: {_definition.DisplayName} ({_instanceId}). " +
                      $"Coins +{_definition.CoinReward} (total {player.Coins}), " +
                      $"Score +{_definition.ScoreReward} (total {player.Score}).", this);
            Completed?.Invoke(this);
        }
    }
}
