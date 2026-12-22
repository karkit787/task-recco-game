using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Objectives
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
    public sealed class CollectibleResource : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private string _resourceId;
        [SerializeField] private WorldObjective _objective;

        [SerializeField] private string _resourceName = "herb";
        public string ResourceName => _resourceName;

        private SpriteRenderer _renderer;
        private Collider2D _trigger;

        public string ResourceId => _resourceId;
        public WorldObjective Objective => _objective;
        public Vector2 WorldPosition => transform.position;
        public bool IsCollected { get; private set; }

        string IInteractionTarget.InteractionId => ResourceId;
        bool IInteractionTarget.CanInteract => CanInteract;

        private bool CanInteract => isActiveAndEnabled && !IsCollected && _objective != null && _objective.IsAvailable;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _trigger = GetComponent<Collider2D>();
            if (string.IsNullOrWhiteSpace(_resourceId) || _objective == null ||
                _objective.Definition == null || _objective.Definition.Type != ObjectiveType.Collection ||
                !_trigger.isTrigger || _renderer.sprite == null)
            {
                Debug.LogError("CollectibleResource requires a resource ID, collection objective, sprite, and trigger.", this);
                enabled = false;
                return;
            }

            // Support existing placed resources whose renderers initially serialized as disabled.
            _renderer.enabled = true;
        }

        bool IInteractionTarget.TryInteract(PlayerProgression player) =>
            CanInteract && player != null && player.TryGetComponent<PlayerPerception>(out var perception) &&
            perception.CanPerceivePosition(WorldPosition) && _objective.TryRecordCollection(player, this);

        internal void MarkCollected()
        {
            IsCollected = true;
            _trigger.enabled = false;
            _renderer.enabled = false;
        }
    }
}
