using System;
using System.Collections.Generic;
using TaskReccoGame.Player;
using TaskReccoGame.Combat;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Objectives
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class WorldObjective : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private string _instanceId;
        [SerializeField] private ObjectiveDefinition _definition;
        [SerializeField] private string _displayNameOverride;
        [SerializeField] private SpriteRenderer _marker;
        [SerializeField] private Color _completedColor = Color.gray;

        [SerializeField] private DeliveryEndpoint _pickup;
        [SerializeField] private DeliveryEndpoint _dropOff;

        private ObjectiveInstance _instance;
        private readonly HashSet<string> _defeatedEnemyIds = new(StringComparer.Ordinal);

        // Gameplay discovery only. Each player builds their own view of this active set.
        private static readonly List<WorldObjective> _activeObjectives = new();
        internal static IReadOnlyList<WorldObjective> ActiveObjectives { get; } = _activeObjectives.AsReadOnly();

        // Resolve only a requested identity in its scene. Ambiguous active identities fail closed.
        internal static WorldObjective ResolveActiveById(UnityEngine.SceneManagement.Scene scene, string instanceId)
        {
            WorldObjective match = null;
            foreach (var objective in _activeObjectives)
            {
                if (objective == null || !objective.isActiveAndEnabled ||
                    objective.gameObject.scene != scene || objective.InstanceId != instanceId)
                    continue;
                if (match != null) return null;
                match = objective;
            }
            return match;
        }

        public string InstanceId => _instanceId;
        public ObjectiveDefinition Definition => _definition;
        public string DisplayName => string.IsNullOrWhiteSpace(_displayNameOverride) ? _definition.DisplayName : _displayNameOverride;
        public Vector2 WorldPosition => transform.position;
        public DeliveryStage DeliveryStage => _instance?.DeliveryStage ?? DeliveryStage.AwaitingPickup;
        public DeliveryEndpoint Pickup => _pickup;
        public DeliveryEndpoint DropOff => _dropOff;
        private DeliveryEndpoint CurrentEndpoint => DeliveryStage == DeliveryStage.AwaitingPickup ? _pickup : _dropOff;
        public Vector2 TrackingDestination => CurrentEndpoint != null ? CurrentEndpoint.WorldPosition : WorldPosition;
        public string TrackingInstruction => CurrentEndpoint != null ? CurrentEndpoint.Instruction : _definition.CompletionInstruction;
        public int TrackingProgress => _definition.Type switch
        {
            ObjectiveType.Delivery => (int)DeliveryStage,
            ObjectiveType.Combat => DefeatProgress,
            _ => CollectionProgress
        };
        public int DefeatProgress => _instance?.DefeatProgress ?? 0;
        public string InspectionInstruction => _definition.Type == ObjectiveType.Delivery
            ? $"{_pickup.Instruction}\n{_dropOff.Instruction}" : _definition.CompletionInstruction;
        public ObjectiveState State => _instance?.State ?? ObjectiveState.Available;
        public bool IsAvailable => isActiveAndEnabled && _instance?.State == ObjectiveState.Available;
        public int CollectionProgress => _instance?.CollectionProgress ?? 0;
        public int RequiredQuantity => _definition != null ? _definition.RequiredQuantity : 0;

        string IInteractionTarget.InteractionId => InstanceId;
        WorldObjective IInteractionTarget.Objective => this;
        bool IInteractionTarget.CanInteract => IsAvailable;

        public event Action<WorldObjective> Completed;
        internal static event Action<UnityEngine.SceneManagement.Scene, string> InstanceCompleted;
        internal event Action<WorldObjective> Unavailable;

        private void Awake()
        {
            if (_definition == null || string.IsNullOrWhiteSpace(_definition.Id) ||
                string.IsNullOrWhiteSpace(_instanceId) ||
                (_definition.Type != ObjectiveType.Interaction && _definition.Type != ObjectiveType.Collection && _definition.Type != ObjectiveType.Delivery && _definition.Type != ObjectiveType.Combat) ||
                ((_definition.Type == ObjectiveType.Collection || _definition.Type == ObjectiveType.Combat) && _definition.RequiredQuantity <= 0) ||
                _definition.CoinReward < 0 || _definition.ScoreReward < 0)
            {
                Debug.LogError("WorldObjective requires a valid supported definition and instance ID.", this);
                enabled = false;
                return;
            }

            if (_definition.Type == ObjectiveType.Delivery &&
                (_pickup == null || _dropOff == null || _pickup.Objective != this || _dropOff.Objective != this ||
                 !_pickup.IsPickup || _dropOff.IsPickup))
            {
                Debug.LogError("Delivery requires assigned pickup and drop-off endpoints.", this);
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
            Unavailable?.Invoke(this);
        }

        internal void SetMarkerVisible(bool visible)
        {
            if (_marker != null && _marker.enabled != visible)
            {
                _marker.enabled = visible;
            }
        }

        public void Interact(PlayerProgression player) => TryInteract(player);

        bool IInteractionTarget.TryInteract(PlayerProgression player) => TryInteract(player);

        private bool TryInteract(PlayerProgression player) =>
            IsAvailable && _definition.Type == ObjectiveType.Interaction && IsAcceptedBy(player) && TryComplete(player);

        internal bool TryRecordCollection(PlayerProgression player, CollectibleResource resource)
        {
            if (!IsAvailable || !IsAcceptedBy(player) || resource.Objective != this || resource.IsCollected ||
                !_instance.TryAddCollection())
            {
                return false;
            }

            // Update the resource before notifying any completion listeners.
            resource.MarkCollected();
            Debug.Log($"{DisplayName}: {CollectionProgress}/{RequiredQuantity}", this);
            TryComplete(player);
            return true;
        }

        internal bool IsEligibleEndpoint(DeliveryEndpoint endpoint) =>
            IsAvailable && _definition.Type == ObjectiveType.Delivery && CurrentEndpoint == endpoint;

        internal bool TryDeliveryInteraction(PlayerProgression player, DeliveryEndpoint endpoint)
        {
            if (!IsEligibleEndpoint(endpoint) || !IsAcceptedBy(player))
            {
                return false;
            }

            return endpoint.IsPickup ? _instance.TryPickup() : TryComplete(player);
        }

        internal bool CanDamageEnemy(PlayerProgression player) =>
            IsAvailable && _definition.Type == ObjectiveType.Combat && IsAcceptedBy(player);

        internal bool TryRecordDefeat(PlayerProgression player, EnemyHealth enemy)
        {
            if (!CanDamageEnemy(player) || enemy.Objective != this || !enemy.IsDefeated ||
                !_defeatedEnemyIds.Add(enemy.InstanceId) || !_instance.TryAddDefeat())
                return false;

            TryComplete(player);
            return true;
        }

        private bool TryComplete(PlayerProgression player)
        {
            if (!_instance.TryComplete())
            {
                return false;
            }

            player.AddCoins(_definition.CoinReward);
            player.AddScore(_definition.ScoreReward);

            if (_marker != null)
            {
                _marker.color = _completedColor;
            }

            Debug.Log($"Objective completed: {DisplayName} ({_instanceId}). " +
                      $"Coins +{_definition.CoinReward} (total {player.Coins}), " +
                      $"Score +{_definition.ScoreReward} (total {player.Score}).", this);
            InstanceCompleted?.Invoke(gameObject.scene, InstanceId);
            Completed?.Invoke(this);
            return true;
        }

        private bool IsAcceptedBy(PlayerProgression player) =>
            player != null && player.TryGetComponent<PlayerActiveObjectives>(out var active) &&
            active.IsAccepted(InstanceId);
    }
}
