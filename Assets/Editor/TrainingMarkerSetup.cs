using System;
using System.Linq;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Editor
{
    public static class TrainingMarkerSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ParentName = "Objectives";
        private const string MarkerName = "TrainingMarker";
        private const string InstanceId = "sample-scene-training-marker";

        [MenuItem("Tools/Objectives/Set Up SampleScene Training Marker")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded && scene.isDirty)
            {
                Debug.LogWarning("Save SampleScene before configuring the training marker.");
                return;
            }

            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(
                "Assets/ScriptableObjects/InspectTrainingMarker.asset");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Markers/training_marker.png");
            int objectiveLayer = LayerMask.NameToLayer("Objective");
            if (definition == null || sprite == null || objectiveLayer < 0)
            {
                throw new InvalidOperationException("SampleScene requires the training marker definition, sprite, and Objective layer.");
            }

            var roots = scene.GetRootGameObjects();
            var player = roots.Select(root => root.GetComponent<PlayerInteraction>()).Single(component => component != null);
            var playerRenderer = player.GetComponent<SpriteRenderer>();
            var parent = roots.SingleOrDefault(root => root.name == ParentName);
            var marker = parent != null ? parent.transform.Find(MarkerName) : null;
            if (roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true))
                .Any(objective => objective.InstanceId == InstanceId && objective.transform != marker))
            {
                throw new InvalidOperationException($"Objective instance ID '{InstanceId}' is already in use in SampleScene.");
            }

            if (parent == null)
            {
                parent = new GameObject(ParentName);
                SceneManager.MoveGameObjectToScene(parent, scene);
                Undo.RegisterCreatedObjectUndo(parent, "Create Objectives");
            }

            if (marker == null)
            {
                var markerObject = new GameObject(MarkerName);
                SceneManager.MoveGameObjectToScene(markerObject, scene);
                marker = markerObject.transform;
                marker.SetParent(parent.transform, false);
                marker.position = player.transform.position + Vector3.right * 2f;
                marker.localScale = new Vector3(0.5f, 0.5f, 1f);
                Undo.RegisterCreatedObjectUndo(markerObject, "Create Training Marker");
            }

            Undo.RecordObject(marker.gameObject, "Set Training Marker Layer");
            marker.gameObject.layer = objectiveLayer;
            var renderer = GetOrAdd<SpriteRenderer>(marker.gameObject);
            Undo.RecordObject(renderer, "Configure Training Marker Sprite");
            renderer.sprite = sprite;
            renderer.sharedMaterial = playerRenderer.sharedMaterial;
            renderer.sortingLayerID = playerRenderer.sortingLayerID;
            renderer.sortingOrder = playerRenderer.sortingOrder - 1;

            var collider = marker.GetComponent<Collider2D>();
            if (collider == null)
            {
                var circle = Undo.AddComponent<CircleCollider2D>(marker.gameObject);
                circle.radius = 0.5f;
                collider = circle;
            }
            Undo.RecordObject(collider, "Configure Training Marker Collider");
            collider.isTrigger = true;

            var objective = GetOrAdd<WorldObjective>(marker.gameObject);
            var config = new SerializedObject(objective);
            config.FindProperty("_instanceId").stringValue = InstanceId;
            config.FindProperty("_definition").objectReferenceValue = definition;
            config.FindProperty("_marker").objectReferenceValue = renderer;
            config.ApplyModifiedProperties();
            if (objective.Definition != definition)
            {
                throw new InvalidOperationException("Could not assign the training marker definition.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            }
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            return target.TryGetComponent<T>(out var component) ? component : Undo.AddComponent<T>(target);
        }
    }
}
