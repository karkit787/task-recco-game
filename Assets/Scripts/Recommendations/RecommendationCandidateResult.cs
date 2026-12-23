using System;
using System.Collections.Generic;

namespace TaskReccoGame.Recommendations
{
    public sealed class RecommendationCandidateResult
    {
        public IReadOnlyList<ObjectiveKnowledgeRecord> Candidates { get; }
        public IReadOnlyList<RecommendationCandidateDiagnostic> Diagnostics { get; }
        public int SystemQueueCount => Diagnostics.Count;
        public int ExcludedCount => SystemQueueCount - Candidates.Count;

        internal RecommendationCandidateResult(List<ObjectiveKnowledgeRecord> candidates,
            List<RecommendationCandidateDiagnostic> diagnostics)
        {
            Candidates = Array.AsReadOnly(candidates.ToArray());
            Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
        }
    }
}
