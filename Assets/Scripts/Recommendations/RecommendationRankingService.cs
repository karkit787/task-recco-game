using System;
using System.Collections.Generic;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    [DisallowMultipleComponent]
    public sealed class RecommendationRankingService : MonoBehaviour
    {
        [SerializeField] private RecommendationCandidateService _candidates;
        [SerializeField] private RecommendationUtilityConfig _config;

        public RecommendationUtilityConfig Configuration => _config;

        public RecommendationRankingResult Rank(PlayerActiveObjectives player, RecommendationRankingContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context), "Ranking requires an explicitly authorized position.");
            if (!isActiveAndEnabled || _candidates == null || !_candidates.isActiveAndEnabled ||
                _candidates.gameObject.scene != gameObject.scene || _config == null)
                throw new InvalidOperationException("Configure active recommendation ranking, candidate service and utility config.");
            _config.Validate();
            var candidates = _candidates.GetCandidates(player);
            if (context.Source == RecommendationRankingContext.LocationSource.PreviouslyAuthorizedSnapshot &&
                (!player.TryGetComponent<PlayerPerception>(out var perception) ||
                 !StringComparer.Ordinal.Equals(perception.KnowledgeSourceId, context.SnapshotSourceId)))
                throw new InvalidOperationException("The authorized location snapshot must belong to the requesting player.");
            var capabilities = player.GetComponent<PlayerCapabilities>();
            int movement = capabilities.GetLevel(CapabilityType.Movement);
            int combat = capabilities.GetLevel(CapabilityType.Combat);
            int gathering = capabilities.GetLevel(CapabilityType.Gathering);
            int armour = capabilities.GetLevel(CapabilityType.Armour);
            var ranked = new List<RankedRecommendation>();
            foreach (var candidate in candidates.Candidates)
            {
                var breakdown = RecommendationUtility.Evaluate(candidate, context.PlayerPosition,
                    movement, combat, gathering, armour, _config);
                ranked.Add(new RankedRecommendation(candidate, breakdown));
            }

            // Exact finite double comparison gives a transitive order; equal utilities use ordinal IDs.
            ranked.Sort((left, right) =>
            {
                int utility = right.Breakdown.TotalUtility.CompareTo(left.Breakdown.TotalUtility);
                return utility != 0 ? utility : StringComparer.Ordinal.Compare(left.InstanceId, right.InstanceId);
            });
            return new RecommendationRankingResult(context, _config.name, ranked);
        }
    }
}
