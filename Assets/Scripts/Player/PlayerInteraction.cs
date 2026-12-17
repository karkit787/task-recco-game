using System.Collections.Generic;
using TaskReccoGame.Objectives;
using TaskReccoGame.Progression;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TaskReccoGame.Player
{
    [RequireComponent(typeof(PlayerProgression))]
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField, Min(0f)] private float _interactionRadius = 0.8f;
        [SerializeField] private LayerMask _interactableLayers;

        private PlayerProgression _progression;
        private PlayerPerception _perception;
        private InputAction _interactAction;
        private readonly List<Collider2D> _hits = new();

        private void Awake()
        {
            _progression = GetComponent<PlayerProgression>();
            _perception = GetComponent<PlayerPerception>();
            if (_inputActions != null)
            {
                _interactAction = _inputActions.FindAction("Player/Interact");
            }
        }

        private void OnEnable()
        {
            if (_interactAction == null || _interactableLayers.value == 0 || _interactionRadius <= 0f)
            {
                Debug.LogError("PlayerInteraction requires Player/Interact, a positive radius, and interactable layers.", this);
                enabled = false;
                return;
            }

            _interactAction.Enable();
        }

        private void OnDisable()
        {
            if (_interactAction != null)
            {
                _interactAction.Disable();
            }
        }

        private void Update()
        {
            if (!_interactAction.WasPressedThisFrame())
            {
                return;
            }

            Vector2 position = transform.position;
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(_interactableLayers);
            Physics2D.OverlapCircle(position, _interactionRadius, filter, _hits);

            WorldObjective nearest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var hit in _hits)
            {
                var objective = hit.GetComponentInParent<WorldObjective>();
                if (objective == null || objective == nearest || !objective.IsAvailable ||
                    (_perception != null && _perception.isActiveAndEnabled && !_perception.CanPerceive(objective)))
                {
                    continue;
                }

                float distance = (objective.WorldPosition - position).sqrMagnitude;
                if (distance > _interactionRadius * _interactionRadius)
                {
                    continue;
                }

                if (distance < bestDistance ||
                    (distance == bestDistance && string.CompareOrdinal(objective.InstanceId, nearest.InstanceId) < 0))
                {
                    nearest = objective;
                    bestDistance = distance;
                }
            }

            if (nearest != null)
            {
                nearest.Interact(_progression);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _interactionRadius);
        }
    }
}
