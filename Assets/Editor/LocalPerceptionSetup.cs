using System;
using System.Linq;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    public static class LocalPerceptionSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string TrainingId = "sample-scene-training-marker";

        private static readonly (string Name, string Id, Vector3 Position)[] _additionalMarkers =
        {
            ("SquareMarker", "sample-scene-square-marker", new Vector3(3.5f, -1.27f, 0f)),
            ("EastMeadowMarker", "sample-scene-east-meadow-marker", new Vector3(7f, -4f, 0f)),
            ("WestLaneMarker", "sample-scene-west-lane-marker", new Vector3(-12f, -6f, 0f)),
            ("SouthBridgeMarker", "sample-scene-south-bridge-marker", new Vector3(0f, -14f, 0f))
        };

        [MenuItem("Tools/Objectives/Set Up SampleScene Local Perception")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded && scene.isDirty)
            {
                Debug.LogWarning("Save SampleScene before configuring local perception.");
                return;
            }

            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var roots = scene.GetRootGameObjects();
            var player = roots.Select(root => root.GetComponent<PlayerInteraction>()).Single(component => component != null);
            var objectives = roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true))
                .ToDictionary(objective => objective.InstanceId, StringComparer.Ordinal);
            if (!objectives.TryGetValue(TrainingId, out var training))
            {
                throw new InvalidOperationException("Run Set Up SampleScene Training Marker before configuring local perception.");
            }

            int objectiveLayer = LayerMask.NameToLayer("Objective");
            var interactionConfig = new SerializedObject(player);
            if (objectiveLayer < 0 ||
                (interactionConfig.FindProperty("_interactableLayers").intValue & (1 << objectiveLayer)) == 0)
            {
                throw new InvalidOperationException("PlayerInteraction must include the Objective layer.");
            }

            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(
                "Assets/ScriptableObjects/InspectTrainingMarker.asset");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Markers/training_marker.png");
            var parent = training.transform.parent;
            if (definition == null || sprite == null || parent == null)
            {
                throw new InvalidOperationException("Local perception requires the original training marker, definition, and sprite.");
            }

            var trainingRenderer = ValidateMarker(training, definition, sprite, objectiveLayer);
            foreach (var marker in _additionalMarkers)
            {
                var namedObject = parent.Find(marker.Name);
                if (objectives.TryGetValue(marker.Id, out var existing))
                {
                    ValidateMarker(existing, definition, sprite, objectiveLayer);
                    if (namedObject != null && namedObject != existing.transform)
                    {
                        throw new InvalidOperationException($"Another object already uses the name {marker.Name}.");
                    }
                }
                else if (namedObject != null)
                {
                    throw new InvalidOperationException($"{marker.Name} already exists with a different instance ID.");
                }
            }

            Undo.SetCurrentGroupName("Set Up Local Perception");
            int undoGroup = Undo.GetCurrentGroup();
            if (!player.TryGetComponent<PlayerPerception>(out var perception))
            {
                perception = Undo.AddComponent<PlayerPerception>(player.gameObject);
            }

            var perceptionConfig = new SerializedObject(perception);
            perceptionConfig.FindProperty("_driveMarkerVisibility").boolValue = true;
            perceptionConfig.ApplyModifiedProperties();
            HideInitially(trainingRenderer);

            foreach (var marker in _additionalMarkers)
            {
                if (!objectives.TryGetValue(marker.Id, out var objective))
                {
                    // Copy the Phase 2 marker setup, including its material, collider, and sorting.
                    objective = Object.Instantiate(training, parent);
                    objective.name = marker.Name;
                    objective.transform.position = marker.Position;
                    Undo.RegisterCreatedObjectUndo(objective.gameObject, $"Create {marker.Name}");

                    var config = new SerializedObject(objective);
                    config.FindProperty("_instanceId").stringValue = marker.Id;
                    config.ApplyModifiedProperties();
                }

                HideInitially(ValidateMarker(objective, definition, sprite, objectiveLayer));
            }

            Undo.CollapseUndoOperations(undoGroup);
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            }
        }

        private static SpriteRenderer ValidateMarker(
            WorldObjective objective, ObjectiveDefinition definition, Sprite sprite, int layer)
        {
            var config = new SerializedObject(objective);
            var renderer = config.FindProperty("_marker").objectReferenceValue as SpriteRenderer;
            if (objective.Definition != definition || renderer == null || renderer.sprite != sprite ||
                objective.gameObject.layer != layer || !objective.TryGetComponent<Collider2D>(out var collider) ||
                !collider.enabled || !collider.isTrigger || !objective.enabled || !objective.gameObject.activeInHierarchy)
            {
                throw new InvalidOperationException($"{objective.name} requires the training definition, marker renderer, and an enabled Objective trigger.");
            }

            return renderer;
        }

        private static void HideInitially(SpriteRenderer renderer)
        {
            if (renderer.enabled)
            {
                Undo.RecordObject(renderer, "Hide Marker Before Play");
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }
    }
}
