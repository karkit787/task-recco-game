using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    public static class DeliveryObjectiveSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string Id = "sample-scene-deliver-merchant-parcel";
        private const string DefinitionPath = "Assets/ScriptableObjects/DeliverMerchantParcel.asset";
        private const string MarkerPath = "Assets/Prefabs/DeliveryObjective.prefab";
        private const string PickupPath = "Assets/Prefabs/DeliveryPickup.prefab";
        private const string DropOffPath = "Assets/Prefabs/DeliveryDropOff.prefab";
        private static readonly Vector3 PickupPosition = new(2.5f, -4.5f);

        [MenuItem("Tools/Objectives/Set Up SampleScene Delivery Objective")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty)
                throw new InvalidOperationException("Save SampleScene before configuring delivery.");

            var roots = scene.GetRootGameObjects();
            var parent = roots.Single(root => root.name == "Objectives").transform;
            var training = parent.Find("TrainingMarker").GetComponent<SpriteRenderer>();
            var player = roots.Single(root => root.GetComponent<PlayerInteraction>() != null);
            int layer = LayerMask.NameToLayer("Objective");
            if (layer < 0 || player.GetComponent<PlayerActiveObjectives>() == null ||
                player.GetComponent<PlayerPerception>() == null ||
                !new SerializedObject(player.GetComponent<PlayerPerception>()).FindProperty("_driveMarkerVisibility").boolValue ||
                (new SerializedObject(player.GetComponent<PlayerInteraction>()).FindProperty("_interactableLayers").intValue & (1 << layer)) == 0)
                throw new InvalidOperationException("Run the existing perception and HUD setups first.");

            var objectives = roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true)).ToArray();
            var objective = objectives.SingleOrDefault(item => item.InstanceId == Id);
            var endpoints = roots.SelectMany(root => root.GetComponentsInChildren<DeliveryEndpoint>(true))
                .ToDictionary(item => item.EndpointId, StringComparer.Ordinal);
            endpoints.TryGetValue(Id + "-pickup", out var pickup);
            endpoints.TryGetValue(Id + "-dropoff", out var dropOff);
            if ((pickup != null && (objective == null || pickup.Objective != objective || !pickup.IsPickup)) ||
                (dropOff != null && (objective == null || dropOff.Objective != objective || dropOff.IsPickup)) ||
                (objective == null && parent.Find("DeliverMerchantParcel") != null) ||
                (objective != null && ((objective.Pickup != null && objective.Pickup != pickup) ||
                                       (objective.DropOff != null && objective.DropOff != dropOff))))
                throw new InvalidOperationException("Delivery IDs or scene names conflict with existing objects.");

            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(DefinitionPath);
            if (definition == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(DefinitionPath) != null)
                    throw new InvalidOperationException($"Conflicting asset at {DefinitionPath}.");
                definition = ScriptableObject.CreateInstance<ObjectiveDefinition>();
                var config = new SerializedObject(definition);
                config.FindProperty("_id").stringValue = "deliver-merchant-parcel";
                config.FindProperty("_displayName").stringValue = "Deliver Merchant Parcel";
                config.FindProperty("_type").intValue = (int)ObjectiveType.Delivery;
                config.FindProperty("_coinReward").intValue = 20;
                config.FindProperty("_scoreReward").intValue = 35;
                config.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            if (definition.Type != ObjectiveType.Delivery || (objective != null && objective.Definition != definition))
                throw new InvalidOperationException("Conflicting delivery definition.");

            var markerPrefab = GetPrefab<WorldObjective>(MarkerPath, training.sprite, training, layer, false, component =>
            {
                var config = new SerializedObject(component);
                config.FindProperty("_definition").objectReferenceValue = definition;
                config.FindProperty("_marker").objectReferenceValue = component.GetComponent<SpriteRenderer>();
                config.ApplyModifiedPropertiesWithoutUndo();
            });
            var pickupPrefab = GetPrefab<DeliveryEndpoint>(PickupPath, GetSprite("delivery_parcel", false), training, layer, true);
            var arrow = GetSprite("delivery_destination_arrow", true);
            var dropOffPrefab = GetPrefab<DeliveryEndpoint>(DropOffPath, arrow, training, layer, false);
            ConfigureRequestVisual(markerPrefab);
            markerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPath);
            ConfigureDestinationVisual(dropOffPrefab, arrow);
            dropOffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DropOffPath);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Delivery Objective");
            PlayerParcelCarrySetup.Configure(player);

            if (objective == null)
            {
                objective = Place<WorldObjective>(markerPrefab, parent, "DeliverMerchantParcel", PickupPosition);
                var config = new SerializedObject(objective);
                config.FindProperty("_instanceId").stringValue = Id;
                config.ApplyModifiedProperties();
            }
            if (pickup == null)
                pickup = CreateEndpoint(pickupPrefab, objective, true, "Town Square", PickupPosition);
            if (dropOff == null)
                dropOff = CreateEndpoint(dropOffPrefab, objective, false, "West Lane", new Vector3(-11.5f, -4.5f));

            // Align the request interaction and physical parcel, retaining both endpoint world positions.
            if (objective.transform.position != pickup.transform.position)
            {
                Vector3 pickupPosition = pickup.transform.position;
                Vector3 dropOffPosition = dropOff.transform.position;
                SetPosition(objective.transform, pickupPosition);
                SetPosition(pickup.transform, pickupPosition);
                SetPosition(dropOff.transform, dropOffPosition);
            }

            var objectiveConfig = new SerializedObject(objective);
            objectiveConfig.FindProperty("_pickup").objectReferenceValue = pickup;
            objectiveConfig.FindProperty("_dropOff").objectReferenceValue = dropOff;
            objectiveConfig.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            // The old placeholder is superseded by the stage-controlled arrow.
            if (AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/delivery_box.png") != null)
                AssetDatabase.DeleteAsset("Assets/Art/Sprites/delivery_box.png");
            AssetDatabase.SaveAssets();
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save SampleScene.");
        }

        // Batch entry point for the repeated setup and earlier-phase compatibility checks.
        public static void VerifySetup()
        {
            Configure();
            var tracked = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories);
            var baseline = tracked.ToDictionary(path => path, HashFile);
            Configure();
            VerifyHashes(baseline, "Repeated delivery setup");
            TrainingMarkerSetup.Configure();
            LocalPerceptionSetup.Configure();
            CollectionObjectiveSetup.Configure();
            GameplayHudSetup.Configure();
            VerifyHashes(baseline, "Earlier phase setups");
        }

        private static string HashFile(string path)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        private static void VerifyHashes(System.Collections.Generic.Dictionary<string, string> baseline, string operation)
        {
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length != baseline.Count)
                throw new InvalidOperationException($"{operation} changed the asset count.");
            foreach (var entry in baseline)
            {
                if (HashFile(entry.Key) != entry.Value)
                    throw new InvalidOperationException($"{operation} changed {entry.Key}.");
            }
            Debug.Log($"{operation}: all {baseline.Count} SHA-256 hashes unchanged.");
        }

        private static void SetPosition(Transform target, Vector3 position)
        {
            Undo.RecordObject(target, "Align Delivery Request");
            target.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static void ConfigureRequestVisual(GameObject prefab)
        {
            if (prefab.transform.Find("Request Marker") != null)
                return;

            var root = PrefabUtility.LoadPrefabContents(MarkerPath);
            try
            {
                var previous = root.GetComponent<SpriteRenderer>();
                var marker = new GameObject("Request Marker") { layer = root.layer };
                marker.transform.SetParent(root.transform, false);
                marker.transform.localPosition = new Vector3(0f, 0.65f);
                var renderer = marker.AddComponent<SpriteRenderer>();
                renderer.sprite = previous.sprite;
                renderer.sharedMaterial = previous.sharedMaterial;
                renderer.sortingLayerID = previous.sortingLayerID;
                renderer.sortingOrder = previous.sortingOrder + 2;
                renderer.enabled = false;

                var config = new SerializedObject(root.GetComponent<WorldObjective>());
                config.FindProperty("_marker").objectReferenceValue = renderer;
                config.ApplyModifiedPropertiesWithoutUndo();
                Object.DestroyImmediate(previous);
                PrefabUtility.SaveAsPrefabAsset(root, MarkerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureDestinationVisual(GameObject prefab, Sprite arrow)
        {
            var renderer = prefab.GetComponent<SpriteRenderer>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            if (material == null)
                throw new InvalidOperationException("The URP sprite unlit material is missing.");
            if (renderer.sprite == arrow && renderer.sharedMaterial == material && !renderer.enabled)
                return;

            var root = PrefabUtility.LoadPrefabContents(DropOffPath);
            try
            {
                renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = arrow;
                renderer.sharedMaterial = material;
                renderer.sortingOrder = 12;
                renderer.color = Color.white;
                renderer.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, DropOffPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static DeliveryEndpoint CreateEndpoint(GameObject prefab, WorldObjective objective, bool pickup,
            string location, Vector3 position)
        {
            var endpoint = Place<DeliveryEndpoint>(prefab, objective.transform, pickup ? "Pickup" : "DropOff", position);
            var config = new SerializedObject(endpoint);
            config.FindProperty("_endpointId").stringValue = Id + (pickup ? "-pickup" : "-dropoff");
            config.FindProperty("_objective").objectReferenceValue = objective;
            config.FindProperty("_isPickup").boolValue = pickup;
            config.FindProperty("_locationName").stringValue = location;
            config.ApplyModifiedProperties();
            return endpoint;
        }

        private static T Place<T>(GameObject prefab, Transform parent, string name, Vector3 position) where T : Component
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            Undo.RegisterCreatedObjectUndo(instance, $"Create {name}");
            return instance.GetComponent<T>();
        }

        private static GameObject GetPrefab<T>(string path, Sprite sprite, SpriteRenderer training, int layer,
            bool visible, Action<T> configure = null) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                if (prefab.GetComponent<T>() == null)
                    throw new InvalidOperationException($"Conflicting prefab at {path}.");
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
                renderer.enabled = visible;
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

        private static void DrawArrow(Texture2D texture)
        {
            // The solid tip meets the world-space drop-off position at the bottom center.
            var outline = new Color32(45, 39, 29, 255);
            var fill = new Color32(255, 224, 92, 255);
            for (int y = 0; y < 15; y++)
            {
                int halfWidth = y < 7 ? y : 2;
                for (int x = 7 - halfWidth; x <= 8 + halfWidth; x++)
                {
                    bool border = x == 7 - halfWidth || x == 8 + halfWidth || y == 14 || y == 6;
                    texture.SetPixel(x, y, border ? outline : fill);
                }
            }
        }
        private static Sprite GetSprite(string name, bool arrow)
        {
            string path = $"Assets/Art/Sprites/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                return sprite;

            if (!File.Exists(path))
            {
                // Original 16-pixel placeholder artwork, transparent outside the container.
                var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                try
                {
                    texture.SetPixels(new Color[256]);
                    if (arrow)
                    {
                        DrawArrow(texture);
                    }
                    else
                    {
                        for (int y = 3; y <= 12; y++)
                    {
                        for (int x = 2; x <= 13; x++)
                        {
                            bool border = x == 2 || x == 13 || y == 3 || y == 12;
                            bool band = x == 7 || x == 8 || y == 9;
                            texture.SetPixel(x, y, border ? new Color32(80, 48, 34, 255) :
                                band ? new Color32(232, 193, 110, 255) :
                                new Color32(174, 112, 58, 255));
                        }
                    }
                    }
                    texture.Apply();
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            if (arrow)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(0.5f, 0f);
                importer.SetTextureSettings(settings);
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
