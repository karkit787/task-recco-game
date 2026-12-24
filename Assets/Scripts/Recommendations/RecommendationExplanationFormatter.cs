namespace TaskReccoGame.Recommendations
{
    public static class RecommendationExplanationFormatter
    {
        public static string Format(RecommendationScoreBreakdown score)
        {
            double max = System.Math.Max(System.Math.Max(score.DistanceWeightedContribution, score.CoinWeightedContribution),
                System.Math.Max(score.ScoreWeightedContribution, score.SuitabilityWeightedContribution));
            if (max <= 0) return "This objective meets your current capability requirements.";
            if (max == score.DistanceWeightedContribution)
                return "Proximity to your shared location contributes most to this recommendation.";
            if (max == score.CoinWeightedContribution)
                return "The Coin reward contributes most to this recommendation.";
            if (max == score.ScoreWeightedContribution)
                return "The Score reward contributes most to this recommendation.";
            return "Suitability for your current capabilities contributes most to this recommendation.";
        }
    }
}
