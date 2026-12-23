using System;
using TaskReccoGame.Objectives;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    internal static class RecommendationUtility
    {
        internal static RecommendationScoreBreakdown Evaluate(ObjectiveKnowledgeRecord objective,
            Vector2 playerPosition, int movement, int combat, int gathering, int armour,
            RecommendationUtilityConfig config)
        {
            double x = (double)objective.Location.x - playerPosition.x;
            double y = (double)objective.Location.y - playerPosition.y;
            double distance = Math.Sqrt(x * x + y * y);
            if (!double.IsFinite(distance) || objective.CoinReward < 0 || objective.ScoreReward < 0)
                throw new InvalidOperationException($"Invalid scoring attributes for {objective.InstanceId}.");

            double tier = objective.Difficulty switch
            {
                ObjectiveDifficulty.Easy => 1,
                ObjectiveDifficulty.Medium => 2,
                ObjectiveDifficulty.Hard => 3,
                _ => throw new InvalidOperationException("Unsupported objective difficulty.")
            };
            var requirements = objective.CapabilityRequirements;
            bool useMovement = requirements.MovementLevel > 0 ||
                objective.Type == ObjectiveType.Delivery || objective.Type == ObjectiveType.Exploration;
            bool useCombat = requirements.CombatLevel > 0 || objective.Type == ObjectiveType.Combat || objective.Type == ObjectiveType.Boss;
            bool useGathering = requirements.GatheringLevel > 0 || objective.Type == ObjectiveType.Collection;
            bool useArmour = requirements.ArmourLevel > 0 || objective.Type == ObjectiveType.Combat || objective.Type == ObjectiveType.Boss;
            double sum = 0;
            int count = 0;
            Add(useMovement, movement);
            Add(useCombat, combat);
            Add(useGathering, gathering);
            Add(useArmour, armour);
            if (count == 0)
            {
                Add(true, movement);
                Add(true, combat);
                Add(true, gathering);
                Add(true, armour);
            }

            double suitability = 1 / (1 + config.SuitabilityGapPenalty * Math.Abs(tier - sum / count));
            return new RecommendationScoreBreakdown(distance,
                1 - Math.Clamp(distance / config.ReferenceDistance, 0, 1),
                Math.Clamp((double)objective.CoinReward / config.ReferenceCoins, 0, 1),
                Math.Clamp((double)objective.ScoreReward / config.ReferenceScore, 0, 1),
                suitability, config);

            void Add(bool relevant, int level)
            {
                if (!relevant) return;
                sum += Math.Clamp(level, 1, 3);
                count++;
            }
        }
    }
}
