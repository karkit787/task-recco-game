using System;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.Recommendations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Editor
{
    public static class SystemKnowledgeSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Tools/Recommendations/Set Up SampleScene System Knowledge")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure knowledge in Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty) throw new InvalidOperationException("Save SampleScene first.");

            var roots = scene.GetRootGameObjects();
            var player = roots.SelectMany(root => root.GetComponentsInChildren<PlayerPerception>(true)).Single();
            var objectives = roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true)).ToArray();
            if (player.GetComponent<PlayerProgression>() == null || player.GetComponent<PlayerActiveObjectives>() == null ||
                player.GetComponent<PlayerCapabilities>() == null || objectives.Length == 0 ||
                objectives.Any(o => o.Definition == null || string.IsNullOrWhiteSpace(o.InstanceId) || o.InstanceId != o.InstanceId.Trim()) ||
                objectives.Select(o => o.InstanceId).Distinct(StringComparer.Ordinal).Count() != objectives.Length)
                throw new InvalidOperationException("SampleScene requires progression, active objectives and unique valid objective IDs.");

            var services = roots.SelectMany(root => root.GetComponentsInChildren<SystemKnowledgeService>(true)).ToArray();
            if (services.Length > 1 || (services.Length == 0 && roots.Any(root => root.name == "System Knowledge")))
                throw new InvalidOperationException("Conflicting System Knowledge configuration.");
            var service = services.SingleOrDefault();
            if (service != null)
            {
                var sources = new SerializedObject(service).FindProperty("_authorizedSources");
                if (!service.isActiveAndEnabled || sources.arraySize != 1 ||
                    sources.GetArrayElementAtIndex(0).objectReferenceValue != player ||
                    string.IsNullOrWhiteSpace(player.KnowledgeSourceId))
                    throw new InvalidOperationException("Existing System Knowledge source configuration conflicts.");
                return;
            }

            if (string.IsNullOrWhiteSpace(player.KnowledgeSourceId))
            {
                var serializedPlayer = new SerializedObject(player);
                serializedPlayer.FindProperty("_knowledgeSourceId").stringValue = "sample-player";
                serializedPlayer.ApplyModifiedProperties();
            }
            var host = new GameObject("System Knowledge");
            Undo.RegisterCreatedObjectUndo(host, "Create System Knowledge");
            SceneManager.MoveGameObjectToScene(host, scene);
            service = Undo.AddComponent<SystemKnowledgeService>(host);
            var serializedService = new SerializedObject(service);
            var authorizedSources = serializedService.FindProperty("_authorizedSources");
            authorizedSources.arraySize = 1;
            authorizedSources.GetArrayElementAtIndex(0).objectReferenceValue = player;
            serializedService.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save SampleScene.");
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        public static void VerifySetup()
        {
            Configure();
            var hashes = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" })
                .ToDictionary(path => path, path => Hash(path));
            Configure();
            AdvancedObjectivesSetup.VerifySetup();
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != hashes.Count ||
                hashes.Any(pair => Hash(pair.Key) != pair.Value))
                throw new InvalidOperationException("System Knowledge setup changed asset hashes.");
            Debug.Log($"System Knowledge setup preserved {hashes.Count} asset hashes.");
        }
    }
}
