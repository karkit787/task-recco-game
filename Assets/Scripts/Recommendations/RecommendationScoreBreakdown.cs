using System;

namespace TaskReccoGame.Recommendations
{
    public sealed class RecommendationScoreBreakdown
    {
        public double Distance { get; }
        public double DistanceScore { get; }
        public double CoinScore { get; }
        public double ScoreRewardScore { get; }
        public double SuitabilityScore { get; }
        public double DistanceWeightedContribution { get; }
        public double CoinWeightedContribution { get; }
        public double ScoreWeightedContribution { get; }
        public double SuitabilityWeightedContribution { get; }
        public double TotalUtility { get; }

        internal RecommendationScoreBreakdown(double distance, double distanceScore, double coinScore,
            double scoreRewardScore, double suitabilityScore, RecommendationUtilityConfig config)
        {
            Distance = distance;
            DistanceScore = distanceScore;
            CoinScore = coinScore;
            ScoreRewardScore = scoreRewardScore;
            SuitabilityScore = suitabilityScore;
            double total = config.WeightTotal;
            DistanceWeightedContribution = distanceScore * (config.DistanceWeight / total);
            CoinWeightedContribution = coinScore * (config.CoinWeight / total);
            ScoreWeightedContribution = scoreRewardScore * (config.ScoreWeight / total);
            SuitabilityWeightedContribution = suitabilityScore * (config.SuitabilityWeight / total);
            TotalUtility = DistanceWeightedContribution + CoinWeightedContribution +
                ScoreWeightedContribution + SuitabilityWeightedContribution;
        }
    }
}
