using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaskReccoGame.Editor
{
    public static class PlayerUpgradeSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string MerchantPrefabPath = "Assets/Prefabs/UpgradeMerchant.prefab";

        [MenuItem("Tools/Progression/Set Up SampleScene Upgrades")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty) throw new InvalidOperationException("Save SampleScene first.");
            var roots = scene.GetRootGameObjects();
            var player = roots.Select(r => r.GetComponent<PlayerInteraction>()).Single(p => p != null);
            var hud = roots.Single(r => r.name == "Gameplay HUD");
            if (player.GetComponent<PlayerMovement>() == null || player.GetComponent<PlayerPerception>() == null ||
                player.GetComponent<TaskReccoGame.Combat.PlayerCombat>() == null ||
                player.GetComponent<PlayerProgression>() == null || hud.GetComponent<Canvas>() == null ||
                TMP_Settings.defaultFontAsset == null)
                throw new InvalidOperationException("SampleScene requires the existing player and gameplay HUD.");
            var definitions = new[]
            {
                Definition(CapabilityType.Movement, "Movement", "Better boots improve normal movement speed.", new[] {20, 40}, new[] {1f, 1.15f, 1.30f}),
                Definition(CapabilityType.Combat, "Combat", "Increase sword damage.", new[] {30, 60}, new[] {1f, 2f, 3f}),
                Definition(CapabilityType.Gathering, "Gathering", "Proficiency for higher-tier gathering objectives in Phase 5B.", new[] {20, 40}, new[] {1f, 2f, 3f}),
                Definition(CapabilityType.Armour, "Armour", "Increase maximum player HP.", new[] {30, 60}, new[] {5f, 6f, 7f})
            };
            if (definitions.Select(d => d.Id).Distinct().Count() != definitions.Length)
                throw new InvalidOperationException("Upgrade IDs must be unique.");
            var capabilities = player.GetComponent<PlayerCapabilities>() ?? Undo.AddComponent<PlayerCapabilities>(player.gameObject);
            var service = player.GetComponent<PlayerUpgradeService>() ?? Undo.AddComponent<PlayerUpgradeService>(player.gameObject);
            SetArray(new SerializedObject(capabilities), "_definitions", definitions);
            RenameDefault(definitions[0], "Movement", "Boots");
            if (definitions[0].Description == "Increase normal movement speed.")
            {
                var boots = new SerializedObject(definitions[0]);
                boots.FindProperty("_description").stringValue = "Better boots improve normal movement speed.";
                boots.ApplyModifiedProperties();
            }
            RenameDefault(definitions[1], "Combat", "Sword");
            RenameDefault(definitions[2], "Gathering", "Gathering Tools");
            if (definitions[2].Description == "Proficiency for future gathering objectives.")
            {
                var gathering = new SerializedObject(definitions[2]);
                gathering.FindProperty("_description").stringValue = "Proficiency for higher-tier gathering objectives in Phase 5B.";
                gathering.ApplyModifiedProperties();
            }
            var npcLayer = roots.SelectMany(r => r.GetComponentsInChildren<SpriteRenderer>(true))
                .Single(r => r.name == "npcs" && r.transform.parent.name == "BaseMap");
            bool retireDuplicateSprites = roots.SelectMany(r => r.GetComponentsInChildren<UpgradeMerchant>(true))
                .Any(m => PrefabUtility.GetPropertyModifications(m.gameObject)?.Any(modification =>
                    modification.propertyPath == "m_Sprite" || modification.propertyPath == "m_WasSpriteAssigned") == true);
            var prefab = MerchantPrefab();
            // Pixel centres of the two merchant NPCs painted into the NPC layer (top-left origin).
            PlaceMerchant(scene, prefab, npcLayer, "blacksmith", "Blacksmith", new Vector2(360, 472),
                new[] { definitions[1], definitions[3], definitions[0] });
            PlaceMerchant(scene, prefab, npcLayer, "herbalist", "Herbalist", new Vector2(408, 824),
                new[] { definitions[2] });
            // The painted gate knight remains part of the existing NPC layer.
            foreach (var merchant in roots.SelectMany(r => r.GetComponentsInChildren<UpgradeMerchant>(true))
                .Where(m => m.InteractionId == "travelling-merchant"))
                Undo.DestroyObjectImmediate(merchant.gameObject);

            foreach (var legacy in roots.Where(r => r.GetComponent<UpgradeStation>() != null))
            {
                Debug.Log($"Retiring legacy station {legacy.name} at {legacy.transform.position}, scale {legacy.transform.localScale}.");
                Undo.DestroyObjectImmediate(legacy);
            }
            if (!hud.TryGetComponent<UpgradeView>(out var view)) CreateView(hud, player, service);
            else
            {
                var title = hud.transform.Find("Upgrade Modal/Panel/Title").GetComponent<TMP_Text>();
                GameplayHudSetup.Bind(view, ("_title", title));
            }
            AssetDatabase.SaveAssets();
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save SampleScene.");
            if (retireDuplicateSprites) RetireDuplicateSprites();
        }

        private static void RetireDuplicateSprites()
        {
            var duplicates = new[]
            {
                "Assets/Art/Sprites/blacksmith.png",
                "Assets/Art/Sprites/travelling_merchant.png",
                "Assets/Art/Sprites/herbalist.png"
            }.Where(File.Exists).ToArray();
            if (duplicates.Length == 0) return;
            var otherAssets = AssetDatabase.GetAllAssetPaths().Where(path =>
                path.StartsWith("Assets/", StringComparison.Ordinal) && File.Exists(path) &&
                !duplicates.Contains(path)).ToArray();
            var dependencies = AssetDatabase.GetDependencies(otherAssets, false);
            foreach (var path in duplicates)
                if (!dependencies.Contains(path))
                    AssetDatabase.DeleteAsset(path);
        }

        private static UpgradeDefinition Definition(CapabilityType type, string name, string description, int[] costs, float[] values)
        {
            string path = $"Assets/ScriptableObjects/{name}Upgrade.asset";
            var definition = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<UpgradeDefinition>();
                var so = new SerializedObject(definition);
                so.FindProperty("_id").stringValue = $"upgrade-{name.ToLowerInvariant()}";
                so.FindProperty("_displayName").stringValue = name;
                so.FindProperty("_type").enumValueIndex = (int)type;
                so.FindProperty("_description").stringValue = description;
                var prices = so.FindProperty("_costs");
                prices.arraySize = costs.Length;
                for (int i = 0; i < costs.Length; i++) prices.GetArrayElementAtIndex(i).intValue = costs[i];
                var stats = so.FindProperty("_values");
                stats.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) stats.GetArrayElementAtIndex(i).floatValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, path);
            }
            if (!definition.IsValid || definition.Type != type) throw new InvalidOperationException($"Invalid upgrade: {path}");
            return definition;
        }

        private static void RenameDefault(UpgradeDefinition definition, string previous, string name)
        {
            if (definition.DisplayName != previous) return;
            var so = new SerializedObject(definition);
            so.FindProperty("_displayName").stringValue = name;
            so.ApplyModifiedProperties();
        }

        private static GameObject MerchantPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MerchantPrefabPath);
            if (prefab != null)
            {
                // The painted NPC layer supplies presentation. Retire the separate visual component.
                if (prefab.GetComponent<SpriteRenderer>() != null)
                {
                    var contents = PrefabUtility.LoadPrefabContents(MerchantPrefabPath);
                    try
                    {
                        UnityEngine.Object.DestroyImmediate(contents.GetComponent<SpriteRenderer>());
                        PrefabUtility.SaveAsPrefabAsset(contents, MerchantPrefabPath);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MerchantPrefabPath);
                }
                return prefab;
            }
            var merchant = new GameObject("UpgradeMerchant", typeof(BoxCollider2D), typeof(UpgradeMerchant));
            merchant.layer = LayerMask.NameToLayer("Objective");
            var range = merchant.GetComponent<BoxCollider2D>();
            range.isTrigger = true;
            range.size = new Vector2(0.65f, 0.75f);
            var body = new GameObject("Body");
            body.transform.SetParent(merchant.transform, false);
            var collider = body.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.32f, 0.24f);
            collider.offset = new Vector2(0, -0.22f);
            prefab = PrefabUtility.SaveAsPrefabAsset(merchant, MerchantPrefabPath);
            UnityEngine.Object.DestroyImmediate(merchant);
            return prefab;
        }

        private static void PlaceMerchant(Scene scene, GameObject prefab, SpriteRenderer npcLayer,
            string id, string name, Vector2 pixel, UpgradeDefinition[] offerings)
        {
            var existing = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UpgradeMerchant>(true))
                .SingleOrDefault(m => m.InteractionId == id);
            if (existing != null)
            {
                // The old renderer was removed from the prefab. Drop its unused instance overrides.
                var modifications = PrefabUtility.GetPropertyModifications(existing.gameObject);
                if (modifications != null)
                {
                    var retained = modifications.Where(m => m.propertyPath != "m_Sprite" &&
                        m.propertyPath != "m_WasSpriteAssigned").ToArray();
                    if (retained.Length != modifications.Length)
                    {
                        PrefabUtility.SetPropertyModifications(existing.gameObject, retained);
                        EditorSceneManager.MarkSceneDirty(scene);
                    }
                }
                if (!existing.Offerings.SequenceEqual(offerings))
                    SetArray(new SerializedObject(existing), "_offerings", offerings);
                if (existing.transform.parent == npcLayer.transform) return;
            }

            var instance = existing != null ? existing.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var sprite = npcLayer.sprite;
            var localPosition = new Vector3((pixel.x - sprite.pivot.x) / sprite.pixelsPerUnit,
                (sprite.rect.height - pixel.y - sprite.pivot.y) / sprite.pixelsPerUnit);
            Undo.SetTransformParent(instance.transform, npcLayer.transform, "Align merchant with painted NPC");
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            if (existing != null)
            {
                Debug.Log($"Aligned {name} with the existing NPC artwork at {instance.transform.position}.");
                return;
            }
            instance.name = name;
            var merchant = instance.GetComponent<UpgradeMerchant>();
            var so = new SerializedObject(merchant);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = name;
            SetArray(so, "_offerings", offerings);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            Undo.RegisterCreatedObjectUndo(instance, "Place NPC merchant interaction");
        }
        private static void CreateView(GameObject hud, PlayerInteraction player, PlayerUpgradeService service)
        {
            var font = TMP_Settings.defaultFontAsset;
            var white = new Color(0.94f, 0.96f, 0.93f);
            var overlay = GameplayHudSetup.CreateRect((RectTransform)hud.transform, "Upgrade Modal");
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            GameplayHudSetup.AddBackground(overlay, new Color(0, 0, 0, 0.65f)).raycastTarget = true;
            var panel = GameplayHudSetup.Panel(overlay, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, 720);
            var title = GameplayHudSetup.Label(panel, font, "Title", 34, white, "Adventurer Upgrades");
            title.fontStyle = FontStyles.Bold;
            var coins = GameplayHudSetup.Label(panel, font, "Coins", 28, white);
            var entries = new TMP_Text[3];
            var buttons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                entries[i] = GameplayHudSetup.Label(panel, font, ((CapabilityType)i).ToString(), 24, white);
                buttons[i] = GameplayHudSetup.ActionButton(panel, font, "Upgrade", new Color(0.18f, 0.38f, 0.27f));
            }
            var feedback = GameplayHudSetup.Label(panel, font, "Feedback", 24, white);
            var close = GameplayHudSetup.ActionButton(panel, font, "Close", new Color(0.20f, 0.25f, 0.28f));
            var view = Undo.AddComponent<UpgradeView>(hud);
            GameplayHudSetup.Bind(view, ("_interaction", player), ("_service", service), ("_panel", overlay.gameObject),
                ("_title", title), ("_coins", coins), ("_feedback", feedback), ("_close", close));
            SetArray(new SerializedObject(view), "_entries", entries);
            SetArray(new SerializedObject(view), "_buttons", buttons);
            overlay.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(overlay.gameObject, "Create Upgrade UI");
        }

        private static void SetArray(SerializedObject so, string property, UnityEngine.Object[] values)
        {
            var array = so.FindProperty(property);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedProperties();
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        public static void VerifySetup()
        {
            Configure();
            var baseline = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToDictionary(p => p, Hash);
            Configure();
            CombatObjectiveSetup.VerifySetup();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var merchants = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UpgradeMerchant>(true)).Select(m => m.gameObject).ToArray();
            if (merchants.Length != 2 || merchants.Any(m => m.GetComponent<UpgradeMerchant>().InteractionId == "travelling-merchant") || scene.GetRootGameObjects().Any(r => r.GetComponent<UpgradeStation>() != null)) throw new InvalidOperationException("Incorrect merchant scene setup.");
            if (merchants.Any(m => m.transform.parent == null || m.transform.parent.name != "npcs" || m.GetComponent<SpriteRenderer>() != null))
                throw new InvalidOperationException("Merchant interactions must use the existing NPC layer.");
            foreach (var station in merchants)
            {
            Vector3 position = station.transform.position;
            Vector3 adjusted = position + Vector3.right * 0.2f;
            try
            {
                station.transform.position = adjusted;
                PrefabUtility.RecordPrefabInstancePropertyModifications(station.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save station positioning check.");
                Configure();
                if (station.transform.position != adjusted)
                    throw new InvalidOperationException("Setup did not preserve adjusted station position.");
            }
            finally
            {
                station.transform.position = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(station.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save station positioning check.");
            }
            }
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != baseline.Count)
                throw new InvalidOperationException("Setup changed asset count.");
            foreach (var pair in baseline)
                if (Hash(pair.Key) != pair.Value)
                    throw new InvalidOperationException($"Setup changed {pair.Key}");
            Debug.Log($"Upgrade setup preserved {baseline.Count} asset hashes.");
        }
    }
}










