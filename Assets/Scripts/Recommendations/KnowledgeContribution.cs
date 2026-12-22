using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    public sealed class KnowledgeContribution
    {
        public string SourceId { get; }
        public Vector2 PlayerLocation { get; }
        public long Sequence { get; }
        public IReadOnlyList<ObjectiveKnowledgeRecord> Records { get; }

        internal KnowledgeContribution(string sourceId, Vector2 playerLocation, long sequence,
            List<ObjectiveKnowledgeRecord> records)
        {
            SourceId = sourceId;
            PlayerLocation = playerLocation;
            Sequence = sequence;
            Records = Array.AsReadOnly(records.ToArray());
        }
    }
}
