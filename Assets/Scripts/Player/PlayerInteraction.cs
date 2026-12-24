using System;
using System.Collections.Generic;
using TaskReccoGame.Objectives;
using TaskReccoGame.Progression;
using TaskReccoGame.Recommendations;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TaskReccoGame.Player
{
    [RequireComponent(typeof(PlayerProgression), typeof(PlayerActiveObjectives))]
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField, Min(0f)] private float _interactionRadius = 0.8f;
        [SerializeField] private LayerMask _interactableLayers;

        private PlayerProgression _progression;
        private TaskReccoGame.Combat.PlayerHealth _health;
        private PlayerPerception _perception;
        private PlayerActiveObjectives _activeObjectives;
        private InputAction _interactAction;
        private readonly List<Collider2D> _hits = new();
        private readonly HashSet<IInteractionTarget> _visited = new();
        private int _inspectionClosedFrame = -1;

        internal event Action<WorldObjective> InteractionSucceeded;
        internal event Action InspectionChanged;
        public WorldObjective InspectedObjective { get; private set; }

        public UpgradeMerchant ActiveMerchant { get; private set; }
        public bool UpgradesOpen => ActiveMerchant != null;
        public bool IsModalOpen => GuildOpen || UpgradesOpen || InspectedObjective != null || _inspectionClosedFrame == Time.frameCount;
        public event Action UpgradesChanged;

        public GuildRepresentative ActiveGuild { get; private set; }
        public bool GuildOpen => ActiveGuild != null;
        public enum GuildPage { Menu, Sharing, Recommendation }
        public GuildPage CurrentGuildPage { get; private set; }
        internal void ShowGuildPage(GuildPage page)
        {
            if (!GuildInteractionValid()) { CloseGuild(); return; }
            CurrentGuildPage = page;
            GuildChanged?.Invoke();
        }
        internal void NotifyGuild(string message) => GuildFeedback?.Invoke(message);
        public event Action GuildChanged;
        internal event Action<string> GuildFeedback;

        internal bool OpenGuild(GuildRepresentative guild)
        {
            if (guild == null || IsModalOpen || !guild.CanShare(_perception) ||
                !ReferenceEquals(FindEligibleTarget(), guild)) return false;
            ActiveGuild = guild;
            CurrentGuildPage = GuildPage.Menu;
            GuildChanged?.Invoke();
            return true;
        }

        internal bool GuildInteractionValid() =>
            GuildOpen && isActiveAndEnabled && (_health == null || !_health.IsDefeated) &&
            ActiveGuild.CanShare(_perception) &&
            _perception.CanPerceivePosition(ActiveGuild.WorldPosition) &&
            (ActiveGuild.WorldPosition - (Vector2)transform.position).sqrMagnitude <= _interactionRadius * _interactionRadius;

        internal void ShareWithGuild()
        {
            if (!GuildOpen || CurrentGuildPage != GuildPage.Sharing) return;
            if (!GuildInteractionValid())
            {
                CloseGuild();
                GuildFeedback?.Invoke("Information could not be shared. Please try again.");
                return;
            }

            var guild = ActiveGuild;
            // Consume the interaction before invoking the trusted contribution API.
            CloseGuild();
            guild.TryShare(_perception, out string message);
            GuildFeedback?.Invoke(message);
        }

        internal void DeclineGuild()
        {
            if (!GuildOpen || CurrentGuildPage != GuildPage.Sharing) return;
            CloseGuild();
            GuildFeedback?.Invoke("No information shared. You can continue exploring normally.");
        }

        public void CloseGuild()
        {
            if (ReferenceEquals(ActiveGuild, null)) return;
            ActiveGuild = null;
            CurrentGuildPage = GuildPage.Menu;
            _inspectionClosedFrame = Time.frameCount;
            GuildChanged?.Invoke();
        }

        internal bool OpenUpgrades(UpgradeMerchant merchant)
        {
            if (IsModalOpen || !TryGetComponent<PlayerUpgradeService>(out _) ||
                !ReferenceEquals(FindEligibleTarget(), merchant)) return false;
            ActiveMerchant = merchant;
            UpgradesChanged?.Invoke();
            return true;
        }

        public void CloseUpgrades()
        {
            if (!UpgradesOpen) return;
            ActiveMerchant = null;
            _inspectionClosedFrame = Time.frameCount;
            UpgradesChanged?.Invoke();
        }

        private void Awake()
        {
            _progression = GetComponent<PlayerProgression>();
            _health = GetComponent<TaskReccoGame.Combat.PlayerHealth>();
            _perception = GetComponent<PlayerPerception>();
            _activeObjectives = GetComponent<PlayerActiveObjectives>();
            if (_inputActions != null)
            {
                _interactAction = _inputActions.FindAction("Player/Interact");
            }
        }

        private void OnEnable()
        {
            if (_interactAction == null || _perception == null || _activeObjectives == null ||
                _interactableLayers.value == 0 || _interactionRadius <= 0f)
            {
                Debug.LogError("PlayerInteraction requires perception, active objectives, and a configured Interact action.", this);
                enabled = false;
                return;
            }

            _interactAction.Enable();
            if (_health != null) _health.Defeated += CloseGuild;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Defeated -= CloseGuild;
            CloseGuild();
            CloseUpgrades();
            CloseInspection();
            if (_interactAction != null)
            {
                _interactAction.Disable();
            }
        }

        private void Update()
        {
            if (_health != null && _health.IsDefeated)
            {
                CloseGuild();
                CloseUpgrades();
                CloseInspection();
                return;
            }
            if (!ReferenceEquals(ActiveGuild, null))
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || !GuildInteractionValid())
                    CloseGuild();
                return;
            }
            if (UpgradesOpen)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    CloseUpgrades();
                return;
            }
            if (!ReferenceEquals(InspectedObjective, null))
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                    !_perception.CanPerceive(InspectedObjective) || !InspectedObjective.IsAvailable ||
                    (InspectedObjective.WorldPosition - (Vector2)transform.position).sqrMagnitude > _interactionRadius * _interactionRadius)
                {
                    CloseInspection();
                }
                return;
            }

            if (_inspectionClosedFrame == Time.frameCount || !_interactAction.WasPressedThisFrame())
            {
                return;
            }

            var target = FindEligibleTarget();
            if (target is WorldObjective marker && !IsAccepted(marker))
            {
                InspectedObjective = marker;
                InspectionChanged?.Invoke();
            }
            else if (target != null && target.TryInteract(_progression))
            {
                if (target.Objective != null) InteractionSucceeded?.Invoke(target.Objective);
            }
        }

        internal bool IsAccepted(WorldObjective objective) => _activeObjectives.IsAccepted(objective.InstanceId);

        internal void AcceptInspected()
        {
            var objective = InspectedObjective;
            if (objective != null && !IsAccepted(objective) && FindTarget(objective) != null)
            {
                if (!_activeObjectives.TryAccept(objective)) return;
            }
            CloseInspection();
        }

        internal void CloseInspection()
        {
            if (ReferenceEquals(InspectedObjective, null))
            {
                return;
            }

            InspectedObjective = null;
            _inspectionClosedFrame = Time.frameCount;
            InspectionChanged?.Invoke();
        }

        internal IInteractionTarget FindEligibleTarget() =>
            !IsModalOpen ? FindTarget() : null;

        private IInteractionTarget FindTarget(WorldObjective onlyMarker = null)
        {
            if (!isActiveAndEnabled || !_perception.isActiveAndEnabled || (_health != null && _health.IsDefeated))
            {
                return null;
            }

            Vector2 position = transform.position;
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(_interactableLayers);
            Physics2D.OverlapCircle(position, _interactionRadius, filter, _hits);

            IInteractionTarget nearest = null;
            float bestDistance = float.PositiveInfinity;
            _visited.Clear();
            foreach (var hit in _hits)
            {
                var target = hit.GetComponentInParent<IInteractionTarget>();
                if (target == null || !_visited.Add(target) || !target.CanInteract ||
                    (onlyMarker != null && !ReferenceEquals(target, onlyMarker)) ||
                    !_perception.CanPerceivePosition(target.WorldPosition))
                {
                    continue;
                }

                bool accepted = target.Objective != null && IsAccepted(target.Objective);
                if (target.Objective != null && (target is WorldObjective ?
                    accepted && target.Objective.Definition.Type != ObjectiveType.Interaction : !accepted))
                {
                    continue;
                }

                float distance = (target.WorldPosition - position).sqrMagnitude;
                if (distance > _interactionRadius * _interactionRadius)
                {
                    continue;
                }

                if (distance < bestDistance ||
                    (distance == bestDistance && string.CompareOrdinal(target.InteractionId, nearest.InteractionId) < 0))
                {
                    nearest = target;
                    bestDistance = distance;
                }
            }

            return nearest;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _interactionRadius);
        }
    }
}



