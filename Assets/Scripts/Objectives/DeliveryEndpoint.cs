using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Objectives
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
    public sealed class DeliveryEndpoint : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private string _endpointId;
        [SerializeField] private WorldObjective _objective;
        [SerializeField] private bool _isPickup;
        [SerializeField] private string _locationName;

        private SpriteRenderer _renderer;

        public string EndpointId => _endpointId;
        public WorldObjective Objective => _objective;
        public bool IsPickup => _isPickup;
        public Sprite ParcelSprite => _renderer.sprite;
        public Vector2 WorldPosition => transform.position;
        public string Instruction => IsPickup ? $"Pick up parcel at {_locationName}" : $"Deliver parcel to {_locationName}";

        string IInteractionTarget.InteractionId => EndpointId;
        bool IInteractionTarget.CanInteract => isActiveAndEnabled && _objective != null && _objective.IsEligibleEndpoint(this);

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (string.IsNullOrWhiteSpace(_endpointId) || string.IsNullOrWhiteSpace(_locationName) ||
                _objective == null || !GetComponent<Collider2D>().isTrigger || _renderer.sprite == null)
            {
                Debug.LogError("DeliveryEndpoint requires an ID, location, objective, sprite and trigger.", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            _renderer.enabled = IsPickup
                ? _objective.DeliveryStage == DeliveryStage.AwaitingPickup
                : _objective.IsEligibleEndpoint(this);
        }

        bool IInteractionTarget.TryInteract(PlayerProgression player)
        {
            if (!((IInteractionTarget)this).CanInteract || player == null ||
                !player.TryGetComponent<PlayerPerception>(out var perception) || !perception.CanPerceivePosition(WorldPosition))
            {
                return false;
            }

            return _objective.TryDeliveryInteraction(player, this);
        }
    }
}
