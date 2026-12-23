using System;
using System.Collections.Generic;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    [DisallowMultipleComponent]
    public sealed class RecommendationCandidateService : MonoBehaviour
    {
        [SerializeField] private SystemKnowledgeService _knowledge;

        public RecommendationCandidateResult GetCandidates(PlayerActiveObjectives player)
        {
            if (_knowledge == null || !_knowledge.isActiveAndEnabled ||
                player == null || !player.isActiveAndEnabled ||
                player.gameObject.scene != _knowledge.gameObject.scene ||
                !player.TryGetComponent<PlayerCapabilities>(out var capabilities) ||
                !capabilities.isActiveAndEnabled)
                throw new InvalidOperationException("Candidate filtering requires active knowledge and player capability/acceptance components in the same scene.");

            // SystemQueue already deduplicates, subtracts utilised IDs and orders by ordinal ID.
            var candidates = new List<ObjectiveKnowledgeRecord>();
            var diagnostics = new List<RecommendationCandidateDiagnostic>();
            foreach (var record in _knowledge.SystemQueue)
            {
                var reason = Evaluate(record, player, capabilities, out var eligibility);
                diagnostics.Add(new RecommendationCandidateDiagnostic(record?.InstanceId, reason, eligibility));
                if (reason == RecommendationCandidateReason.Included)
                    candidates.Add(record);
            }
            return new RecommendationCandidateResult(candidates, diagnostics);
        }

        private RecommendationCandidateReason Evaluate(ObjectiveKnowledgeRecord record, PlayerActiveObjectives player,
            PlayerCapabilities capabilities, out ObjectiveEligibilityEvaluator.Result eligibility)
        {
            eligibility = null;
            if (record == null || !ValidId(record.InstanceId) || !ValidId(record.DefinitionId) ||
                !ValidId(record.SourceId) || record.Sequence <= 0 || string.IsNullOrWhiteSpace(record.DisplayName) ||
                record.CoinReward < 0 || record.ScoreReward < 0 || !Enum.IsDefined(typeof(ObjectiveType), record.Type) ||
                !Enum.IsDefined(typeof(ObjectiveDifficulty), record.Difficulty) ||
                record.ObservedState != ObjectiveState.Available ||
                !float.IsFinite(record.Location.x) || !float.IsFinite(record.Location.y))
                return RecommendationCandidateReason.InvalidKnowledgeRecord;

            var objective = WorldObjective.ResolveActiveById(_knowledge.gameObject.scene, record.InstanceId);
            if (objective == null) return RecommendationCandidateReason.MissingObjective;
            if (!objective.IsAvailable) return RecommendationCandidateReason.Unavailable;

            // A changed identity or requirement snapshot needs a fresh authorized observation.
            if (objective.Definition == null || objective.Definition.Id != record.DefinitionId ||
                objective.Definition.Type != record.Type ||
                !objective.Definition.CapabilityRequirements.Equals(record.CapabilityRequirements))
                return RecommendationCandidateReason.InvalidKnowledgeRecord;

            eligibility = ObjectiveEligibilityEvaluator.Evaluate(capabilities, objective.Definition);
            if (!eligibility.IsEligible) return RecommendationCandidateReason.InsufficientCapability;
            return player.IsAccepted(record.InstanceId)
                ? RecommendationCandidateReason.AlreadyAccepted
                : RecommendationCandidateReason.Included;
        }

        private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id == id.Trim();
    }
}
