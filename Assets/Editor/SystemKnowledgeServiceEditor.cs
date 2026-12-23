using System.Linq;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.Recommendations;
using UnityEditor;
using UnityEngine;

namespace TaskReccoGame.Editor
{
    [CustomEditor(typeof(SystemKnowledgeService))]
    public sealed class SystemKnowledgeServiceEditor : UnityEditor.Editor
    {
        private Vector2 _developmentPosition;
        private RecommendationRankingResult _ranking;
        private string _rankingError;
        private string _rankingSource;

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                DrawDefaultInspector();
            if (!Application.isPlaying) return;

            var service = (SystemKnowledgeService)target;
            Draw("Current", service.CurrentQueue.Select(r => $"{r.InstanceId} | {r.SourceId} #{r.Sequence}").ToArray());
            Draw("Sacrificed", service.SacrificedQueue.Select(r => $"{r.InstanceId} | {r.SourceId} #{r.Sequence}").ToArray());
            Draw("Utilised", service.UtilisedQueue.ToArray());
            Draw("System", service.SystemQueue.Select(r => $"{r.InstanceId} | {r.SourceId} #{r.Sequence}").ToArray());
            EditorGUILayout.LabelField($"Contribution history ({service.ContributionHistory.Count})", EditorStyles.boldLabel);
            foreach (var contribution in service.ContributionHistory)
            {
                EditorGUILayout.LabelField($"{contribution.SourceId} #{contribution.Sequence} at {contribution.PlayerLocation}");
                foreach (var record in contribution.Records)
                    EditorGUILayout.LabelField(record.InstanceId);
            }

            EditorGUILayout.Space();
            DrawCandidates(service);
            DrawRanking(service);
            EditorGUILayout.LabelField("Development-only test actions", EditorStyles.boldLabel);
            var sources = serializedObject.FindProperty("_authorizedSources");
            for (int i = 0; i < sources.arraySize; i++)
            {
                var source = sources.GetArrayElementAtIndex(i).objectReferenceValue as PlayerPerception;
                if (source != null && GUILayout.Button($"Development share current perception: {source.KnowledgeSourceId}"))
                    service.TryContribute(source);
            }
            if (GUILayout.Button("Retain contributions for next cycle"))
                service.RetainContributions();
        }

        private void DrawRanking(SystemKnowledgeService knowledge)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Recommendation ranking diagnostics", EditorStyles.boldLabel);
            var service = knowledge.GetComponent<RecommendationRankingService>();
            if (service == null)
            {
                EditorGUILayout.HelpBox("Run ranking setup in Edit Mode.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Configuration", service.Configuration != null ? service.Configuration.name : "(missing)");
            _developmentPosition = EditorGUILayout.Vector2Field("Development fixture position", _developmentPosition);
            var sources = serializedObject.FindProperty("_authorizedSources");
            for (int i = 0; i < sources.arraySize; i++)
            {
                var source = sources.GetArrayElementAtIndex(i).objectReferenceValue as PlayerPerception;
                if (source == null || !source.TryGetComponent<PlayerActiveObjectives>(out var active)) continue;
                if (!GUILayout.Button($"Rank using development fixture: {source.KnowledgeSourceId}")) continue;
                _ranking = null;
                _rankingError = null;
                _rankingSource = source.KnowledgeSourceId;
                try
                {
                    _ranking = service.Rank(active, RecommendationRankingContext.FromDevelopmentFixture(_developmentPosition));
                }
                catch (System.Exception exception)
                {
                    _rankingError = exception.Message;
                }
            }
            if (_rankingError != null) EditorGUILayout.HelpBox(_rankingError, MessageType.Error);
            if (_ranking == null) return;
            EditorGUILayout.LabelField($"Last request: {_rankingSource} | {_ranking.ConfigurationName}");
            EditorGUILayout.LabelField($"Candidates: {_ranking.CandidateCount} | {_ranking.Context.Source}");
            EditorGUILayout.LabelField("Position used", _ranking.Context.PlayerPosition.ToString());
            EditorGUILayout.LabelField("Tie-break: exact utility, then ordinal instance ID");
            for (int i = 0; i < _ranking.Ranked.Count; i++)
            {
                var item = _ranking.Ranked[i];
                var score = item.Breakdown;
                EditorGUILayout.LabelField($"{i + 1}. {item.DisplayName} | {item.InstanceId}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"Observed position: {item.Objective.Location} | Distance: {score.Distance:F4}");
                EditorGUILayout.LabelField("Distance", $"{score.DistanceScore:F6} × weight = {score.DistanceWeightedContribution:F6}");
                EditorGUILayout.LabelField("Coins", $"{score.CoinScore:F6} × weight = {score.CoinWeightedContribution:F6}");
                EditorGUILayout.LabelField("Score", $"{score.ScoreRewardScore:F6} × weight = {score.ScoreWeightedContribution:F6}");
                EditorGUILayout.LabelField("Suitability", $"{score.SuitabilityScore:F6} × weight = {score.SuitabilityWeightedContribution:F6}");
                EditorGUILayout.LabelField("Total utility", score.TotalUtility.ToString("G17"));
            }
        }

        private void DrawCandidates(SystemKnowledgeService knowledge)
        {
            EditorGUILayout.LabelField("Recommendation candidate diagnostics", EditorStyles.boldLabel);
            var service = knowledge.GetComponent<RecommendationCandidateService>();
            if (service == null)
            {
                EditorGUILayout.HelpBox("Run candidate filtering setup in Edit Mode.", MessageType.Info);
                return;
            }

            var sources = serializedObject.FindProperty("_authorizedSources");
            for (int i = 0; i < sources.arraySize; i++)
            {
                var source = sources.GetArrayElementAtIndex(i).objectReferenceValue as PlayerPerception;
                if (source == null || !source.TryGetComponent<PlayerActiveObjectives>(out var active) ||
                    !source.TryGetComponent<PlayerCapabilities>(out var capabilities) ||
                    !active.isActiveAndEnabled || !capabilities.isActiveAndEnabled || !knowledge.isActiveAndEnabled)
                    continue;

                EditorGUILayout.LabelField(source.KnowledgeSourceId, EditorStyles.boldLabel);
                foreach (CapabilityType type in System.Enum.GetValues(typeof(CapabilityType)))
                    EditorGUILayout.LabelField(type.ToString(), capabilities.GetLevel(type).ToString());

                var report = service.GetCandidates(active);
                EditorGUILayout.LabelField($"System Queue: {report.SystemQueueCount} | Candidates: {report.Candidates.Count} | Excluded: {report.ExcludedCount}");
                foreach (var candidate in report.Candidates)
                    EditorGUILayout.LabelField(candidate.InstanceId, candidate.DisplayName);
                foreach (var diagnostic in report.Diagnostics)
                {
                    EditorGUILayout.LabelField(diagnostic.InstanceId ?? "(invalid ID)", diagnostic.Reason.ToString());
                    if (diagnostic.Eligibility == null) continue;
                    foreach (var requirement in diagnostic.Eligibility.Requirements)
                        EditorGUILayout.LabelField($"  {requirement.Type}", $"{requirement.CurrentLevel} / {requirement.RequiredLevel}");
                    if (diagnostic.Eligibility.Requirements.Count == 0 && !diagnostic.Eligibility.HasUnsupportedEquipment)
                        EditorGUILayout.LabelField("  No requirements");
                    if (diagnostic.Eligibility.HasUnsupportedEquipment)
                        EditorGUILayout.LabelField("  Unsupported equipment requirement");
                }
            }
        }

        private static void Draw(string title, string[] entries)
        {
            EditorGUILayout.LabelField($"{title} Queue ({entries.Length})", EditorStyles.boldLabel);
            foreach (string entry in entries)
                EditorGUILayout.LabelField(entry);
        }
    }
}
