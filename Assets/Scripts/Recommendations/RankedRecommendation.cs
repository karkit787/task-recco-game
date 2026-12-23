namespace TaskReccoGame.Recommendations
{
    public sealed class RankedRecommendation
    {
        public ObjectiveKnowledgeRecord Objective { get; }
        public string InstanceId => Objective.InstanceId;
        public string DisplayName => Objective.DisplayName;
        public RecommendationScoreBreakdown Breakdown { get; }

        internal RankedRecommendation(ObjectiveKnowledgeRecord objective, RecommendationScoreBreakdown breakdown)
        {
            Objective = objective;
            Breakdown = breakdown;
        }
    }
}
