using TaskReccoGame.Objectives;

namespace TaskReccoGame.Recommendations
{
    public sealed class RecommendationCandidateDiagnostic
    {
        public string InstanceId { get; }
        public RecommendationCandidateReason Reason { get; }
        public ObjectiveEligibilityEvaluator.Result Eligibility { get; }

        internal RecommendationCandidateDiagnostic(string instanceId, RecommendationCandidateReason reason,
            ObjectiveEligibilityEvaluator.Result eligibility)
        {
            InstanceId = instanceId;
            Reason = reason;
            Eligibility = eligibility;
        }
    }
}
