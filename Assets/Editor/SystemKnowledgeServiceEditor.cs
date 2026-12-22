using System.Linq;
using TaskReccoGame.Player;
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
            EditorGUILayout.LabelField("Development test actions", EditorStyles.boldLabel);
            var sources = serializedObject.FindProperty("_authorizedSources");
            for (int i = 0; i < sources.arraySize; i++)
            {
                var source = sources.GetArrayElementAtIndex(i).objectReferenceValue as PlayerPerception;
                if (source != null && GUILayout.Button($"Authorize sharing: {source.KnowledgeSourceId}"))
                    service.TryContribute(source);
            }
            if (GUILayout.Button("Retain contributions for next cycle"))
                service.RetainContributions();
        }

        private static void Draw(string title, string[] entries)
        {
            EditorGUILayout.LabelField($"{title} Queue ({entries.Length})", EditorStyles.boldLabel);
            foreach (string entry in entries)
                EditorGUILayout.LabelField(entry);
        }
    }
}
