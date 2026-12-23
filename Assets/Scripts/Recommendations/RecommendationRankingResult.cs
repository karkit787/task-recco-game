using System;
using System.Collections.Generic;

namespace TaskReccoGame.Recommendations
{
    public sealed class RecommendationRankingResult
    {
        public RecommendationRankingContext Context { get; }
        public string ConfigurationName { get; }
        public int CandidateCount => Ranked.Count;
        public IReadOnlyList<RankedRecommendation> Ranked { get; }

        internal RecommendationRankingResult(RecommendationRankingContext context, string configurationName,
            List<RankedRecommendation> ranked)
        {
            Context = context;
            ConfigurationName = configurationName;
            Ranked = Array.AsReadOnly(ranked.ToArray());
        }
    }
}
