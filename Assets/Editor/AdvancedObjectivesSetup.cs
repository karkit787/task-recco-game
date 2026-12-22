using System;
using System.IO;
using System.Linq;
using TaskReccoGame.Combat;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    public static class AdvancedObjectivesSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string Prefix = "sample-scene-";
        private static Scene _scene;

        [MenuItem("Tools/Objectives/Set Up SampleScene Advanced Objectives")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            _scene = SceneManager.GetSceneByPath(ScenePath);
            if (!_scene.isLoaded) _scene = EditorSceneManager.OpenScene(ScenePath);
            if (_scene.isDirty) throw new InvalidOperationException("Save SampleScene first.");
            var player = All<PlayerCapabilities>().Single();
            if (player.GetComponent<PlayerActiveObjectives>() == null || player.GetComponent<PlayerPerception>() == null ||
                player.GetComponent<PlayerUpgradeService>() == null || All<ObjectiveInspectionView>().Length != 1)
                throw new InvalidOperationException("Run previous gameplay and upgrade setup first.");
            var parent = _scene.GetRootGameObjects().Single(root => root.name == "Objectives").transform;
            var collection = Marker(parent, "GatherCrystalShards", "gather-crystal-shards", "Gather Crystal Shards",
                "Collect four crystal shards", ObjectiveType.Collection, 4, 45, 70, "_gatheringLevel",
                "CollectionObjective", new Vector3(8.5f, -14.5f));
            var crystal = Variant<CollectibleResource>("CollectibleHerb", "CollectibleCrystal", resource =>
                {
                resource.GetComponent<SpriteRenderer>().sprite = CrystalSprite();
                var config = new SerializedObject(resource);
                config.FindProperty("_resourceName").stringValue = "crystal shard";
                config.ApplyModifiedPropertiesWithoutUndo();
            });
            Vector3[] crystals = { new(7.5f,-15.5f), new(9.5f,-15.5f), new(7.5f,-17.5f), new(9.5f,-17.5f) };
            for (int i = 0; i < crystals.Length; i++)
            {
                string id = collection.InstanceId + $"-crystal-{i+1:D2}";
                var resource = Child(crystal, collection, id, crystals[i], item => item.ResourceId);
                BindChild(resource, collection, "_resourceId", id);
            }

            var combat = Marker(parent, "ClearRedSlimes", "clear-red-slimes", "Clear Red Slimes",
                "Defeat three red slimes (Space to attack)", ObjectiveType.Combat, 3, 55, 90, "_combatLevel",
                "CombatObjective", new Vector3(18.5f,-15.5f));
            var slime = Variant<EnemyHealth>("ForestSlime", "RedSlime", enemy =>
            {
                enemy.GetComponent<SpriteRenderer>().color = new Color(1f, 0.25f, 0.22f);
                var config = new SerializedObject(enemy);
                config.FindProperty("_maxHealth").intValue = 5;
                config.FindProperty("_enemyType").stringValue = "Red Slime";
                config.ApplyModifiedPropertiesWithoutUndo();
            });
            Vector3[] slimes = { new(21.5f,-13.5f), new(23.5f,-16.5f), new(21.5f,-19.5f) };
            for (int i = 0; i < slimes.Length; i++)
            {
                string id = combat.InstanceId + $"-enemy-{i+1:D2}";
                var enemy = Child(slime, combat, id, slimes[i], item => item.InstanceId);
                BindChild(enemy, combat, "_instanceId", id);
                var config = new SerializedObject(enemy.GetComponent<EnemyBehaviour>());
                config.FindProperty("_target").objectReferenceValue = player.GetComponent<PlayerHealth>();
                config.ApplyModifiedProperties();
            }

            var delivery = Marker(parent, "UrgentTownDelivery", "urgent-town-delivery", "Urgent Town Delivery",
                "Carry the parcel across town", ObjectiveType.Delivery, 1, 40, 65, "_movementLevel",
                "DeliveryObjective", new Vector3(-7.5f,-7.5f));
            var pickup = Endpoint(delivery, true, "West Town", delivery.transform.position);
            var drop = Endpoint(delivery, false, "South Meadow", new Vector3(14.5f,-17.5f));
            var deliveryConfig = new SerializedObject(delivery);
            deliveryConfig.FindProperty("_pickup").objectReferenceValue = pickup;
            deliveryConfig.FindProperty("_dropOff").objectReferenceValue = drop;
            deliveryConfig.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            if (_scene.isDirty && !EditorSceneManager.SaveScene(_scene))
                throw new InvalidOperationException("Failed to save SampleScene.");
        }

        public static void VerifySetup()
        {
            Configure();
            var paths = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToArray();
            var hashes = paths.ToDictionary(path => path, Hash);
            Configure();
            CheckHashes();
            PlayerUpgradeSetup.VerifySetup();
            CheckHashes();
            var crystal = All<CollectibleResource>().Single(item => item.ResourceId == Prefix + "gather-crystal-shards-crystal-01");
            Vector3 original = crystal.transform.position;
            try
            {
                crystal.transform.position = original + Vector3.right * 0.2f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(crystal.transform);
                EditorSceneManager.MarkSceneDirty(_scene);
                EditorSceneManager.SaveScene(_scene);
                Configure();
                if (crystal.transform.position != original + Vector3.right * 0.2f)
                    throw new InvalidOperationException("Crystal position was reset.");
            }
            finally
            {
                crystal.transform.position = original;
                PrefabUtility.RecordPrefabInstancePropertyModifications(crystal.transform);
                EditorSceneManager.MarkSceneDirty(_scene);
                EditorSceneManager.SaveScene(_scene);
            }
            CheckHashes();

            void CheckHashes()
            {
                if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != hashes.Count ||
                    hashes.Any(pair => Hash(pair.Key) != pair.Value))
                    throw new InvalidOperationException("Setup changed asset hashes.");
                Debug.Log($"Advanced setup preserved all {hashes.Count} asset hashes.");
            }
        }

        private static string Hash(string path)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        private static T[] All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static GameObject Prefab(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab") ??
            throw new InvalidOperationException($"Missing prefab {name}.");

        private static WorldObjective Marker(Transform parent, string name, string id, string title, string instruction,
            ObjectiveType type, int quantity, int coins, int score, string requirement, string prefab, Vector3 position)
        {
            string path = $"Assets/ScriptableObjects/{name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ObjectiveDefinition>();
                var config = new SerializedObject(definition);
                config.FindProperty("_id").stringValue = id;
                config.FindProperty("_displayName").stringValue = title;
                config.FindProperty("_instruction").stringValue = instruction;
                config.FindProperty("_type").intValue = (int)type;
                config.FindProperty("_difficulty").intValue = (int)ObjectiveDifficulty.Medium;
                config.FindProperty("_requiredQuantity").intValue = quantity;
                config.FindProperty("_coinReward").intValue = coins;
                config.FindProperty("_scoreReward").intValue = score;
                config.FindProperty("_capabilityRequirements").FindPropertyRelative(requirement).intValue = 2;
                config.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, path);
            }
            var existing = All<WorldObjective>().SingleOrDefault(item => item.InstanceId == Prefix + id);
            if (existing != null)
            {
                if (existing.Definition != definition) throw new InvalidOperationException($"Conflicting objective {id}.");
                return existing;
            }
            if (parent.Find(name) != null) throw new InvalidOperationException($"Conflicting name {name}.");
            var marker = Place<WorldObjective>(Prefab(prefab), parent, name, position);
            var serialized = new SerializedObject(marker);
            serialized.FindProperty("_instanceId").stringValue = Prefix + id;
            serialized.FindProperty("_definition").objectReferenceValue = definition;
            serialized.ApplyModifiedProperties();
            return marker;
        }

        private static T Variant<T>(string source, string name, Action<T> configure) where T : Component
        {
            string path = $"Assets/Prefabs/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<T>();
            if (existing != null) return existing;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(source));
            try
            {
                configure(instance.GetComponent<T>());
                return PrefabUtility.SaveAsPrefabAsset(instance, path).GetComponent<T>();
            }
            finally { Object.DestroyImmediate(instance); }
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

        private static T Child<T>(T prefab, WorldObjective parent, string id, Vector3 position, Func<T,string> getId) where T : Component
        {
            var existing = All<T>().SingleOrDefault(item => getId(item) == id);
            return existing != null ? existing : Place<T>(prefab.gameObject, parent.transform, id, position);
        }

        private static void BindChild(Component child, WorldObjective parent, string field, string id)
        {
            var config = new SerializedObject(child);
            var association = config.FindProperty("_objective");
            if (association.objectReferenceValue != null && association.objectReferenceValue != parent)
                throw new InvalidOperationException($"Conflicting association for {id}.");
            association.objectReferenceValue = parent;
            config.FindProperty(field).stringValue = id;
            config.ApplyModifiedProperties();
        }

        private static DeliveryEndpoint Endpoint(WorldObjective objective, bool pickup, string location, Vector3 position)
        {
            string id = objective.InstanceId + (pickup ? "-pickup" : "-dropoff");
            var endpoint = Child(Prefab(pickup ? "DeliveryPickup" : "DeliveryDropOff").GetComponent<DeliveryEndpoint>(),
                objective, id, position, item => item.EndpointId);
            BindChild(endpoint, objective, "_endpointId", id);
            var config = new SerializedObject(endpoint);
            config.FindProperty("_isPickup").boolValue = pickup;
            if (string.IsNullOrEmpty(config.FindProperty("_locationName").stringValue))
                config.FindProperty("_locationName").stringValue = location;
            config.ApplyModifiedProperties();
            return endpoint;
        }

        private static Sprite CrystalSprite()
        {
            const string path = "Assets/Art/Sprites/crystal_shard.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            var texture = new Texture2D(16,16,TextureFormat.RGBA32,false);
            texture.SetPixels(new Color[256]);
            for (int y = 2; y <= 13; y++)
            {
                int half = Mathf.Min(3, Mathf.Min(y - 2, 13 - y));
                for (int x = 7-half; x <= 7+half; x++)
                    texture.SetPixel(x,y, x == 7-half || x == 7+half ? new Color32(38,63,108,255) :
                        x < 7 ? new Color32(177,246,255,255) : new Color32(75,152,224,255));
            }
            texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
