using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TaskReccoGame.Recommendations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Editor
{
    public static class RecommendationRankingSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ConfigPath = "Assets/ScriptableObjects/BalancedRecommendationUtilityConfig.asset";

        [MenuItem("Tools/Recommendations/Set Up SampleScene Ranking")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure ranking in Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RecommendationCandidateSetup.Configure();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || scene.isDirty)
                throw new InvalidOperationException("Load and save SampleScene first.");
            var candidates = All<RecommendationCandidateService>(scene).Single();
            var service = All<RecommendationRankingService>(scene).SingleOrDefault();
            var serialized = service == null ? null : new SerializedObject(service);
            if (service != null && (service.gameObject != candidates.gameObject || !service.isActiveAndEnabled ||
                serialized.FindProperty("_candidates").objectReferenceValue != candidates))
                throw new InvalidOperationException("Existing ranking service configuration conflicts.");

            var config = serialized?.FindProperty("_config").objectReferenceValue as RecommendationUtilityConfig;
            if (service != null && config == null)
                throw new InvalidOperationException("Assign a valid configuration to the existing ranking service.");
            if (config == null)
            {
                config = AssetDatabase.LoadAssetAtPath<RecommendationUtilityConfig>(ConfigPath);
                if (config == null)
                {
                    if (AssetDatabase.LoadMainAssetAtPath(ConfigPath) != null)
                        throw new InvalidOperationException("Balanced configuration asset path is occupied.");
                    config = ScriptableObject.CreateInstance<RecommendationUtilityConfig>();
                    config.Validate();
                    AssetDatabase.CreateAsset(config, ConfigPath);
                }
            }
            config.Validate();
            if (service != null) return;

            service = Undo.AddComponent<RecommendationRankingService>(candidates.gameObject);
            serialized = new SerializedObject(service);
            serialized.FindProperty("_candidates").objectReferenceValue = candidates;
            serialized.FindProperty("_config").objectReferenceValue = config;
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save ranking configuration.");
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        public static void VerifySetup()
        {
            Configure();
            var hashes = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToDictionary(path => path, Hash);
            Configure();
            RecommendationCandidateSetup.VerifySetup();
            Configure();
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != hashes.Count ||
                hashes.Any(pair => Hash(pair.Key) != pair.Value))
                throw new InvalidOperationException("Ranking setup changed asset hashes.");
            Debug.Log($"Ranking setup preserved {hashes.Count} asset hashes.");
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
