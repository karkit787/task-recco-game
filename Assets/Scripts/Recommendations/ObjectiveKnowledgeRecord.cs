using TaskReccoGame.Objectives;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    public sealed class ObjectiveKnowledgeRecord
    {
        public string InstanceId { get; }
        public string DefinitionId { get; }
        public string DisplayName { get; }
        public ObjectiveType Type { get; }
        public ObjectiveDifficulty Difficulty { get; }
        public int CoinReward { get; }
        public int ScoreReward { get; }
        public ObjectiveCapabilityRequirements CapabilityRequirements { get; }
        public Vector2 Location { get; }
        public ObjectiveState ObservedState { get; }
        public string SourceId { get; }
        public long Sequence { get; }

        internal ObjectiveKnowledgeRecord(WorldObjective objective, string sourceId, long sequence)
        {
            InstanceId = objective.InstanceId;
            DefinitionId = objective.Definition.Id;
            DisplayName = objective.DisplayName;
            Type = objective.Definition.Type;
            Difficulty = objective.Definition.Difficulty;
            CoinReward = objective.Definition.CoinReward;
            ScoreReward = objective.Definition.ScoreReward;
            CapabilityRequirements = objective.Definition.CapabilityRequirements;
            Location = objective.WorldPosition;
            ObservedState = objective.State;
            SourceId = sourceId;
            Sequence = sequence;
        }
    }
}
