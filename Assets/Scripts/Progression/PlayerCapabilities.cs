using System;
using TaskReccoGame.Objectives;
using UnityEngine;

namespace TaskReccoGame.Progression
{
    [DisallowMultipleComponent]
    public sealed class PlayerCapabilities : MonoBehaviour
    {
        [SerializeField] private UpgradeDefinition[] _definitions;
        private readonly int[] _levels = { 1, 1, 1, 1 };
        public event Action Changed;

        public int GetLevel(CapabilityType type)
        {
            if (!Enum.IsDefined(typeof(CapabilityType), type))
                throw new ArgumentOutOfRangeException(nameof(type));
            return _levels[(int)type];
        }

        public bool MeetsRequirement(CapabilityType type, int requiredLevel) =>
            requiredLevel >= 0 && GetLevel(type) >= requiredLevel;

        public bool MeetsRequirements(ObjectiveCapabilityRequirements requirements) =>
            MeetsRequirement(CapabilityType.Movement, requirements.MovementLevel) &&
            MeetsRequirement(CapabilityType.Combat, requirements.CombatLevel) &&
            MeetsRequirement(CapabilityType.Gathering, requirements.GatheringLevel);

        public UpgradeDefinition GetDefinition(CapabilityType type)
        {
            if (_definitions == null) return null;
            UpgradeDefinition match = null;
            foreach (var definition in _definitions)
            {
                if (definition == null || !definition.IsValid) return null;
                if (definition.Type != type) continue;
                if (match != null) return null;
                match = definition;
            }
            if (match != null)
                foreach (var definition in _definitions)
                    if (definition != match && definition.Id == match.Id) return null;
            return match;
        }

        public float GetEffectiveValue(CapabilityType type, float fallback)
        {
            var definition = GetDefinition(type);
            return definition != null ? definition.Value(GetLevel(type)) : fallback;
        }

        internal void Advance(CapabilityType type) => _levels[(int)type]++;
        internal void NotifyChanged() => Changed?.Invoke();
    }
}

