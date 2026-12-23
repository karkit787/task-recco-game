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
