using System;
using System.IO;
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
    public static class CollectionObjectiveSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string DefinitionPath = "Assets/ScriptableObjects/GatherMedicinalHerbs.asset";
        private const string MarkerPrefabPath = "Assets/Prefabs/CollectionObjective.prefab";
        private const string ResourcePrefabPath = "Assets/Prefabs/CollectibleHerb.prefab";
        private const string HerbSpritePath = "Assets/Art/Sprites/medicinal_herb.png";
        private const string ObjectiveId = "sample-scene-gather-medicinal-herbs";
        private const int TileSize = 16;

        private static readonly (string Name, string Id, Vector3 Position)[] _herbs =
        {
            ("Herb01", "sample-scene-medicinal-herb-01", new Vector3(16.5f, -4.5f)),
            ("Herb02", "sample-scene-medicinal-herb-02", new Vector3(17.5f, -4.5f)),
            ("Herb03", "sample-scene-medicinal-herb-03", new Vector3(18.5f, -5.5f))
        };

        [MenuItem("Tools/Objectives/Set Up SampleScene Collection Objective")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded && scene.isDirty)
            {
                Debug.LogWarning("Save SampleScene before configuring the collection objective.");
                return;
            }

            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var roots = scene.GetRootGameObjects();
            var parent = roots.Single(root => root.name == "Objectives").transform;
            var training = parent.Find("TrainingMarker").GetComponent<SpriteRenderer>();
            var perception = roots.Select(root => root.GetComponent<PlayerPerception>()).Single(item => item != null);
            var interaction = new SerializedObject(perception.GetComponent<PlayerInteraction>());
            int layer = LayerMask.NameToLayer("Objective");
            if (layer < 0 || (interaction.FindProperty("_interactableLayers").intValue & (1 << layer)) == 0 ||
                !new SerializedObject(perception).FindProperty("_driveMarkerVisibility").boolValue)
            {
                throw new InvalidOperationException("Run the Training Marker and Local Perception setups first.");
            }

            var definition = GetOrCreateDefinition();
            var markerPrefab = GetOrCreatePrefab<WorldObjective>(
                MarkerPrefabPath, training.sprite, training, layer, initiallyVisible: false, configure: marker =>
                {
                    var config = new SerializedObject(marker);
                    config.FindProperty("_definition").objectReferenceValue = definition;
                    config.FindProperty("_marker").objectReferenceValue = marker.GetComponent<SpriteRenderer>();
                    config.ApplyModifiedPropertiesWithoutUndo();
                });
            var resourcePrefab = GetOrCreatePrefab<CollectibleResource>(
                ResourcePrefabPath, GetOrCreateHerbSprite(), training, layer, initiallyVisible: true);

            var objective = roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true))
                .SingleOrDefault(item => item.InstanceId == ObjectiveId);
            var resources = roots.SelectMany(root => root.GetComponentsInChildren<CollectibleResource>(true))
                .ToDictionary(item => item.ResourceId, StringComparer.Ordinal);
            foreach (var herb in _herbs)
            {
                if (resources.TryGetValue(herb.Id, out var resource) &&
                    (objective == null || resource.Objective != objective))
                {
                    throw new InvalidOperationException($"Resource ID '{herb.Id}' is already assigned elsewhere.");
                }
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Collection Objective");
            if (objective == null)
            {
                objective = Place<WorldObjective>(markerPrefab, parent, "GatherMedicinalHerbs", new Vector3(17.5f, -5.5f));
                var config = new SerializedObject(objective);
                config.FindProperty("_instanceId").stringValue = ObjectiveId;
                config.ApplyModifiedProperties();
            }

            foreach (var herb in _herbs)
            {
                if (resources.ContainsKey(herb.Id))
                {
                    continue;
                }

                var resource = Place<CollectibleResource>(resourcePrefab, objective.transform, herb.Name, herb.Position);
                var config = new SerializedObject(resource);
                config.FindProperty("_resourceId").stringValue = herb.Id;
                config.FindProperty("_objective").objectReferenceValue = objective;
                config.ApplyModifiedProperties();
            }

            Undo.CollapseUndoOperations(undoGroup);
            AssetDatabase.SaveAssets();
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            }
        }

        private static ObjectiveDefinition GetOrCreateDefinition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(DefinitionPath);
            if (definition != null)
            {
                return definition;
            }

            definition = ScriptableObject.CreateInstance<ObjectiveDefinition>();
            var config = new SerializedObject(definition);
            config.FindProperty("_id").stringValue = "gather-medicinal-herbs";
            config.FindProperty("_displayName").stringValue = "Gather Medicinal Herbs";
            config.FindProperty("_instruction").stringValue = "Collect medicinal herbs";
            config.FindProperty("_type").intValue = (int)ObjectiveType.Collection;
            config.FindProperty("_requiredQuantity").intValue = 3;
            config.FindProperty("_coinReward").intValue = 15;
            config.FindProperty("_scoreReward").intValue = 30;
            config.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            return definition;
        }

        private static Sprite GetOrCreateHerbSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(HerbSpritePath);
            if (sprite != null)
            {
                return sprite;
            }

            if (!File.Exists(HerbSpritePath))
            {
                var sheet = new Texture2D(2, 2);
                var tile = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, false);
                try
                {
                    // Kenney Tiny Farm (CC0), zero-based column 5 and row 5 from the top.
                    if (!sheet.LoadImage(File.ReadAllBytes("Assets/Art/Background/tiny_farm/tilemap_packed.png")))
                    {
                        throw new InvalidOperationException("Could not read the Tiny Farm spritesheet.");
                    }

                    tile.SetPixels(sheet.GetPixels(5 * TileSize, sheet.height - 6 * TileSize, TileSize, TileSize));
                    tile.Apply();
                    File.WriteAllBytes(HerbSpritePath, tile.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(tile);
                    Object.DestroyImmediate(sheet);
                }
            }

            AssetDatabase.ImportAsset(HerbSpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HerbSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = TileSize;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(HerbSpritePath);
        }

        private static GameObject GetOrCreatePrefab<T>(
            string path, Sprite sprite, SpriteRenderer training, int layer, bool initiallyVisible, Action<T> configure = null)
            where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                return prefab;
            }

            var root = new GameObject(Path.GetFileNameWithoutExtension(path)) { layer = layer };
            try
            {
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = training.sharedMaterial;
                renderer.sortingLayerID = training.sortingLayerID;
                renderer.sortingOrder = training.sortingOrder;
                renderer.enabled = initiallyVisible;
                var trigger = root.AddComponent<CircleCollider2D>();
                trigger.isTrigger = true;
                trigger.radius = 0.35f;
                var component = root.AddComponent<T>();
                configure?.Invoke(component);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static T Place<T>(GameObject prefab, Transform parent, string name, Vector3 position)
            where T : Component
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            Undo.RegisterCreatedObjectUndo(instance, $"Create {name}");
            return instance.GetComponent<T>();
        }
    }
}
