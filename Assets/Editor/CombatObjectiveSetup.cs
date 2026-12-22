using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TaskReccoGame.Combat;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    public static class CombatObjectiveSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string DefinitionPath = "Assets/ScriptableObjects/ClearForestSlimes.asset";
        private const string MarkerPath = "Assets/Prefabs/CombatObjective.prefab";
        private const string EnemyPath = "Assets/Prefabs/ForestSlime.prefab";
        private const string InputPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string Id = "sample-scene-clear-forest-slimes";
        private static readonly Vector3 MarkerPosition = new(23.5f, -4.5f);
        private static readonly Vector3[] EnemyPositions =
        {
            new(25.5f, -3.5f), new(27.5f, -5.5f), new(25.5f, -7.5f)
        };

        [MenuItem("Tools/Objectives/Set Up SampleScene Combat Objective")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty)
                throw new InvalidOperationException("Save SampleScene before configuring combat.");

            var roots = scene.GetRootGameObjects();
            var player = roots.Single(root => root.GetComponent<PlayerInteraction>() != null);
            var parent = roots.Single(root => root.name == "Objectives").transform;
            var training = parent.Find("TrainingMarker").GetComponent<SpriteRenderer>();
            if (player.GetComponent<PlayerPerception>() == null || player.GetComponent<PlayerActiveObjectives>() == null ||
                player.GetComponent<PlayerParcelCarry>() == null || roots.All(root => root.GetComponent<GameplayHud>() == null))
                throw new InvalidOperationException("Run earlier player, HUD and delivery setups first.");

            int objectiveLayer = LayerMask.NameToLayer("Objective");
            if (objectiveLayer < 0)
                throw new InvalidOperationException("Missing Objective layer.");
            int enemyLayer = EnsureEnemyLayer();
            var actions = ConfigureAttackInput();
            var enemyController = CombatAnimationSetup.Configure(player.GetComponent<Animator>());
            var definition = GetDefinition();
            var objective = roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true))
                .SingleOrDefault(item => item.InstanceId == Id);
            if ((objective != null && objective.Definition != definition) ||
                (objective == null && parent.Find("ClearForestSlimes") != null))
                throw new InvalidOperationException("Conflicting combat objective instance.");

            var enemies = roots.SelectMany(root => root.GetComponentsInChildren<EnemyHealth>(true))
                .ToDictionary(item => item.InstanceId, StringComparer.Ordinal);
            for (int i = 0; i < EnemyPositions.Length; i++)
                if (enemies.TryGetValue(EnemyId(i), out var existing) && (objective == null || existing.Objective != objective))
                    throw new InvalidOperationException($"Conflicting enemy ID: {EnemyId(i)}.");

            var markerPrefab = GetMarkerPrefab(definition, training, objectiveLayer);
            GetEnemyPrefab(enemyController, training, enemyLayer);
            CombatRefinementSetup.ConfigureEnemyPrefab(EnemyPath);
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Combat Objective");

            if (objective == null)
            {
                objective = Place<WorldObjective>(markerPrefab, parent, "ClearForestSlimes", MarkerPosition);
                var config = new SerializedObject(objective);
                config.FindProperty("_instanceId").stringValue = Id;
                config.ApplyModifiedProperties();
            }
            for (int i = 0; i < EnemyPositions.Length; i++)
            {
                if (enemies.ContainsKey(EnemyId(i)))
                    continue;
                var enemy = Place<EnemyHealth>(enemyPrefab, objective.transform, $"Slime{i + 1:D2}", EnemyPositions[i]);
                var config = new SerializedObject(enemy);
                config.FindProperty("_instanceId").stringValue = EnemyId(i);
                config.FindProperty("_objective").objectReferenceValue = objective;
                config.ApplyModifiedProperties();
                enemies.Add(EnemyId(i), enemy);
            }

            if (!player.TryGetComponent<PlayerCombat>(out var combat))
            {
                combat = Undo.AddComponent<PlayerCombat>(player);
                var config = new SerializedObject(combat);
                config.FindProperty("_inputActions").objectReferenceValue = actions;
                config.FindProperty("_enemyLayers").intValue = 1 << enemyLayer;
                config.FindProperty("_blockingLayers").intValue = 1 << LayerMask.NameToLayer("Default");
                config.ApplyModifiedProperties();
            }
            var hud = roots.Select(root => root.GetComponent<GameplayHud>()).Single(item => item != null);
            var health = CombatRefinementSetup.ConfigurePlayer(player, hud, combat);
            for (int i = 0; i < EnemyPositions.Length; i++)
                CombatRefinementSetup.ConfigureEnemy(enemies[EnemyId(i)], health);
            Undo.CollapseUndoOperations(group);
            AssetDatabase.SaveAssets();
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save combat scene.");
        }

        public static void VerifySetup()
        {
            Configure();
            var paths = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToArray();
            var baseline = paths.ToDictionary(path => path, Hash);
            Configure();
            CheckHashes(baseline, "Repeated combat setup");
            TrainingMarkerSetup.Configure();
            LocalPerceptionSetup.Configure();
            CollectionObjectiveSetup.Configure();
            GameplayHudSetup.Configure();
            DeliveryObjectiveSetup.Configure();
            CheckHashes(baseline, "Earlier setup commands");
            VerifyAdjustedPosition();
            CheckHashes(baseline, "Restored positioning check");
        }

        private static void VerifyAdjustedPosition()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var enemy = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EnemyHealth>(true))
                .Single(item => item.InstanceId == EnemyId(0));
            Vector3 original = enemy.transform.position;
            Vector3 adjusted = original + Vector3.right * 0.2f;
            try
            {
                enemy.transform.position = adjusted;
                PrefabUtility.RecordPrefabInstancePropertyModifications(enemy.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save the positioning check.");
                Configure();
                if (enemy.transform.position != adjusted)
                    throw new InvalidOperationException("Combat setup changed the adjusted enemy position.");
                Debug.Log("Refined combat setup preserved the adjusted enemy position.");
            }
            finally
            {
                enemy.transform.position = original;
                PrefabUtility.RecordPrefabInstancePropertyModifications(enemy.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not restore the original enemy position.");
            }
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        private static void CheckHashes(System.Collections.Generic.Dictionary<string, string> baseline, string operation)
        {
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != baseline.Count)
                throw new InvalidOperationException($"{operation} changed the asset count.");
            foreach (var pair in baseline)
                if (Hash(pair.Key) != pair.Value)
                    throw new InvalidOperationException($"{operation} changed {pair.Key}.");
            Debug.Log($"{operation}: all {baseline.Count} SHA-256 hashes unchanged.");
        }

        private static int EnsureEnemyLayer()
        {
            int layer = LayerMask.NameToLayer("Enemy");
            if (layer >= 0)
                return layer;

            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = settings.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var element = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(element.stringValue))
                    continue;
                element.stringValue = "Enemy";
                settings.ApplyModifiedProperties();
                return i;
            }
            throw new InvalidOperationException("No free user layer for enemies.");
        }

        private static InputActionAsset ConfigureAttackInput()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            var map = asset.FindActionMap("Player", true);
            var attack = map.FindAction("Attack");
            bool changed = false;
            if (attack == null)
            {
                attack = map.AddAction("Attack", InputActionType.Button, expectedControlLayout: "Button");
                changed = true;
            }
            if (attack.bindings.Count != 1 || attack.bindings[0].path != "<Keyboard>/space")
            {
                // The starter attack bindings were unused; Space is the dedicated combat control.
                for (int i = attack.bindings.Count - 1; i >= 0; i--)
                    attack.ChangeBinding(i).Erase();
                attack.AddBinding("<Keyboard>/space");
                changed = true;
            }
            if (changed)
            {
                File.WriteAllText(InputPath, asset.ToJson());
                AssetDatabase.ImportAsset(InputPath, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
        }

        private static ObjectiveDefinition GetDefinition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ObjectiveDefinition>(DefinitionPath);
            if (definition != null)
            {
                if (definition.Type != ObjectiveType.Combat)
                    throw new InvalidOperationException("Conflicting combat definition.");
                return definition;
            }

            definition = ScriptableObject.CreateInstance<ObjectiveDefinition>();
            var config = new SerializedObject(definition);
            config.FindProperty("_id").stringValue = "clear-forest-slimes";
            config.FindProperty("_displayName").stringValue = "Clear Forest Slimes";
            config.FindProperty("_instruction").stringValue = "Defeat slimes (Space to attack)";
            config.FindProperty("_type").intValue = (int)ObjectiveType.Combat;
            config.FindProperty("_requiredQuantity").intValue = EnemyPositions.Length;
            config.FindProperty("_coinReward").intValue = 30;
            config.FindProperty("_scoreReward").intValue = 50;
            config.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            return definition;
        }

        private static GameObject GetMarkerPrefab(ObjectiveDefinition definition, SpriteRenderer training, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPath);
            if (prefab != null)
                return prefab;
            var root = new GameObject("CombatObjective") { layer = layer };
            try
            {
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = training.sprite;
                renderer.sharedMaterial = training.sharedMaterial;
                renderer.sortingLayerID = training.sortingLayerID;
                renderer.sortingOrder = training.sortingOrder;
                renderer.enabled = false;
                var trigger = root.AddComponent<CircleCollider2D>();
                trigger.isTrigger = true;
                trigger.radius = 0.35f;
                var objective = root.AddComponent<WorldObjective>();
                var config = new SerializedObject(objective);
                config.FindProperty("_definition").objectReferenceValue = definition;
                config.FindProperty("_marker").objectReferenceValue = renderer;
                config.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, MarkerPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject GetEnemyPrefab(RuntimeAnimatorController controller, SpriteRenderer training, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath);
            if (prefab != null)
                return prefab;
            var root = new GameObject("ForestSlime") { layer = layer };
            try
            {
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Sprites/slime_combat_spritesheet.png")
                    .OfType<Sprite>().Single(sprite => sprite.name.EndsWith("_0"));
                renderer.sharedMaterial = training.sharedMaterial;
                renderer.sortingLayerID = training.sortingLayerID;
                renderer.sortingOrder = training.sortingOrder;
                var trigger = root.AddComponent<CircleCollider2D>();
                trigger.isTrigger = true;
                trigger.radius = 0.42f;
                var body = root.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.gravityScale = 0f;
                root.AddComponent<Animator>().runtimeAnimatorController = controller;
                var health = root.AddComponent<EnemyHealth>();
                var config = new SerializedObject(health);
                config.FindProperty("_enemyType").stringValue = "Slime";
                config.FindProperty("_maxHealth").intValue = 3;
                config.ApplyModifiedPropertiesWithoutUndo();
                var behaviour = root.AddComponent<EnemyBehaviour>();
                config = new SerializedObject(behaviour);
                config.FindProperty("_blockingLayers").intValue = 1 << LayerMask.NameToLayer("Default");
                config.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, EnemyPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static string EnemyId(int index) => $"{Id}-enemy-{index + 1:D2}";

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
    }
}
