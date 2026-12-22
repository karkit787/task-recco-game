using System.Collections.Generic;
using TaskReccoGame.Progression;

namespace TaskReccoGame.Objectives
{
    public static class ObjectiveEligibilityEvaluator
    {
        public readonly struct Requirement
        {
            public CapabilityType Type { get; }
            public int RequiredLevel { get; }
            public int CurrentLevel { get; }
            public bool IsSatisfied => RequiredLevel > 0 && CurrentLevel >= RequiredLevel;

            public Requirement(CapabilityType type, int required, int current)
            {
                Type = type;
                RequiredLevel = required;
                CurrentLevel = current;
            }
        }

        public sealed class Result
        {
            public IReadOnlyList<Requirement> Requirements { get; }
            public bool IsEligible { get; }
            public bool HasUnsupportedEquipment { get; }

            internal Result(List<Requirement> requirements, bool unsupportedEquipment)
            {
                Requirements = requirements.AsReadOnly();
                HasUnsupportedEquipment = unsupportedEquipment;
                IsEligible = !unsupportedEquipment && requirements.TrueForAll(item => item.IsSatisfied);
            }
        }

        public static Result Evaluate(PlayerCapabilities player, ObjectiveDefinition objective) =>
            Evaluate(player, objective.CapabilityRequirements);

        public static Result Evaluate(PlayerCapabilities player, ObjectiveCapabilityRequirements requirements)
        {
            var results = new List<Requirement>();
            Add(CapabilityType.Movement, requirements.MovementLevel);
            Add(CapabilityType.Combat, requirements.CombatLevel);
            Add(CapabilityType.Gathering, requirements.GatheringLevel);
            Add(CapabilityType.Armour, requirements.ArmourLevel);
            return new Result(results, !string.IsNullOrWhiteSpace(requirements.EquipmentId));

            void Add(CapabilityType type, int level)
            {
                if (level != 0)
                    results.Add(new Requirement(type, level, player != null ? player.GetLevel(type) : 0));
            }
        }
    }
}
