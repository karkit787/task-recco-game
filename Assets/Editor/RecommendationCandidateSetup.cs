using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.Recommendations;
using TaskReccoGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Editor
{
    public static class RecommendationCandidateSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Tools/Recommendations/Set Up SampleScene Candidate Filtering")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure candidate filtering in Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty) throw new InvalidOperationException("Save SampleScene first.");

            var knowledge = All<SystemKnowledgeService>(scene).Single();
            var guild = All<GuildRepresentative>(scene).Single();
            var view = All<GuildSharingView>(scene).Single();
            var player = All<PlayerPerception>(scene).Single();
            var capabilities = player.GetComponent<PlayerCapabilities>();
            var active = player.GetComponent<PlayerActiveObjectives>();
            var sources = new SerializedObject(knowledge).FindProperty("_authorizedSources");
            var objectives = All<WorldObjective>(scene);
            if (!knowledge.isActiveAndEnabled || !guild.isActiveAndEnabled || !player.isActiveAndEnabled ||
                new SerializedObject(guild).FindProperty("_knowledge").objectReferenceValue != knowledge ||
                new SerializedObject(view).FindProperty("_interaction").objectReferenceValue != player.GetComponent<PlayerInteraction>() ||
                sources.arraySize != 1 || sources.GetArrayElementAtIndex(0).objectReferenceValue != player ||
                capabilities == null || !capabilities.isActiveAndEnabled || active == null || !active.isActiveAndEnabled ||
                player.GetComponent<PlayerProgression>() == null ||
                objectives.Length == 0 || objectives.Any(o => o.Definition == null ||
                    string.IsNullOrWhiteSpace(o.InstanceId) || o.InstanceId != o.InstanceId.Trim()) ||
                objectives.Select(o => o.InstanceId).Distinct(StringComparer.Ordinal).Count() != objectives.Length)
                throw new InvalidOperationException("Candidate filtering requires valid knowledge, Guild, player and unique objective IDs.");

            var existing = All<RecommendationCandidateService>(scene).SingleOrDefault();
            if (existing != null)
            {
                if (existing.gameObject != knowledge.gameObject || !existing.isActiveAndEnabled ||
                    new SerializedObject(existing).FindProperty("_knowledge").objectReferenceValue != knowledge)
                    throw new InvalidOperationException("Existing candidate service configuration conflicts.");
                return;
            }

            var service = Undo.AddComponent<RecommendationCandidateService>(knowledge.gameObject);
            var serialized = new SerializedObject(service);
            serialized.FindProperty("_knowledge").objectReferenceValue = knowledge;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save candidate filtering configuration.");
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        public static void VerifySetup()
        {
            Configure();
            var hashes = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToDictionary(path => path, Hash);
            Configure();
            GuildSharingSetup.VerifySetup();
            Configure();
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != hashes.Count ||
                hashes.Any(pair => Hash(pair.Key) != pair.Value))
                throw new InvalidOperationException("Candidate setup changed asset hashes.");
            Debug.Log($"Candidate setup preserved {hashes.Count} asset hashes.");
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
