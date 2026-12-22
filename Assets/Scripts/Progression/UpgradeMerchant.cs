using System;
using System.Collections.Generic;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEngine;

namespace TaskReccoGame.Progression
{
    [DisallowMultipleComponent]
    public sealed class UpgradeMerchant : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private UpgradeDefinition[] _offerings = Array.Empty<UpgradeDefinition>();
        public string InteractionId => _id;
        public string DisplayName => _displayName;
        public string Prompt => $"E - Talk to {_displayName}";
        public IReadOnlyList<UpgradeDefinition> Offerings => Array.AsReadOnly(_offerings);
        public WorldObjective Objective => null;
        public Vector2 WorldPosition => transform.position;
        public bool CanInteract => isActiveAndEnabled && !string.IsNullOrWhiteSpace(_id) && _offerings.Length > 0;

        internal bool Offers(UpgradeDefinition definition) =>
            definition != null && Array.IndexOf(_offerings, definition) >= 0;

        public bool TryInteract(PlayerProgression player) =>
            player.TryGetComponent<PlayerInteraction>(out var interaction) && interaction.OpenUpgrades(this);
    }
}
