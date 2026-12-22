using System;
using System.IO;
using TaskReccoGame.Combat;
using TaskReccoGame.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    internal static class CombatRefinementSetup
    {
        private const string SparkPath = "Assets/Art/Sprites/combat_hit_spark.png";
        private const string WarningPath = "Assets/Art/Sprites/slime_attack_warning.png";

        internal static PlayerHealth ConfigurePlayer(GameObject player, GameplayHud hud, PlayerCombat combat)
        {
            bool upgrade = !player.TryGetComponent<PlayerHealth>(out var health);
            if (upgrade)
                health = Undo.AddComponent<PlayerHealth>(player);

            var healthConfig = new SerializedObject(health);
            var hurtboxProperty = healthConfig.FindProperty("_hurtbox");
            if (hurtboxProperty.objectReferenceValue == null)
            {
                if (player.transform.Find("Player Hurtbox") != null)
                    throw new InvalidOperationException("Existing Player Hurtbox has no assigned health reference.");

                var hurtbox = new GameObject("Player Hurtbox") { layer = player.layer };
                Undo.RegisterCreatedObjectUndo(hurtbox, "Create player hurtbox");
                hurtbox.transform.SetParent(player.transform, false);
                hurtbox.transform.localPosition = new Vector3(0f, -0.22f);
                var collider = Undo.AddComponent<CircleCollider2D>(hurtbox);
                collider.isTrigger = true;
                collider.radius = 0.68f;
                hurtboxProperty.objectReferenceValue = collider;
                healthConfig.ApplyModifiedProperties();
            }

            if (upgrade)
            {
                var combatConfig = new SerializedObject(combat);
                var range = combatConfig.FindProperty("_range");
                if (Mathf.Approximately(range.floatValue, 1f))
                    range.floatValue = 1.5f;
                combatConfig.ApplyModifiedProperties();
            }

            var hudConfig = new SerializedObject(hud);
            var labelProperty = hudConfig.FindProperty("_healthLabel");
            if (labelProperty.objectReferenceValue == null)
            {
                var balances = hud.transform.Find("Balances");
                if (balances == null || balances.Find("Score") == null)
                    throw new InvalidOperationException("The existing HUD balance labels are required.");
                if (balances.Find("Health") != null)
                    throw new InvalidOperationException("An unassigned HUD Health label already exists.");

                var label = Object.Instantiate(balances.Find("Score").gameObject, balances);
                Undo.RegisterCreatedObjectUndo(label, "Add player health label");
                label.name = "Health";
                var text = label.GetComponent<TMP_Text>();
                text.text = $"HP: {health.MaxHealth} / {health.MaxHealth}";
                text.color = new Color(1f, 0.73f, 0.66f);
                labelProperty.objectReferenceValue = text;
                hudConfig.ApplyModifiedProperties();
            }
            return health;
        }

        internal static void ConfigureEnemy(EnemyHealth enemy, PlayerHealth target)
        {
            var behaviour = enemy.GetComponent<EnemyBehaviour>();
            if (behaviour == null)
                throw new InvalidOperationException($"{enemy.name} is missing EnemyBehaviour.");
            var config = new SerializedObject(behaviour);
            var property = config.FindProperty("_target");
            if (property.objectReferenceValue != null && property.objectReferenceValue != target)
                throw new InvalidOperationException($"{enemy.name} already points at another player.");
            if (property.objectReferenceValue == null)
            {
                property.objectReferenceValue = target;
                config.ApplyModifiedProperties();
            }
        }

        internal static void ConfigureEnemyPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab.GetComponent<EnemyHitFeedback>() != null)
            {
                ConfigureWarning(path, prefab);
                return;
            }
            var spark = GetIndicator(SparkPath, false);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var actor = root.GetComponent<SpriteRenderer>();
                var sparkObject = new GameObject("Hit Spark");
                sparkObject.transform.SetParent(root.transform, false);
                sparkObject.transform.localPosition = new Vector3(0f, 0.12f);
                var renderer = sparkObject.AddComponent<SpriteRenderer>();
                renderer.sprite = spark;
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
                renderer.sortingLayerID = actor.sortingLayerID;
                renderer.sortingOrder = actor.sortingOrder + 4;
                renderer.enabled = false;

                var numberObject = new GameObject("Damage Number");
                numberObject.transform.SetParent(root.transform, false);
                numberObject.transform.localPosition = new Vector3(0f, 0.65f);
                var number = numberObject.AddComponent<TextMeshPro>();
                number.font = TMP_Settings.defaultFontAsset;
                number.fontSize = 4f;
                number.alignment = TextAlignmentOptions.Center;
                number.color = new Color(1f, 0.86f, 0.35f);
                number.rectTransform.sizeDelta = new Vector2(2f, 1f);
                number.sortingLayerID = actor.sortingLayerID;
                number.sortingOrder = actor.sortingOrder + 5;
                number.text = "1";
                number.enabled = false;

                var feedback = root.AddComponent<EnemyHitFeedback>();
                var config = new SerializedObject(feedback);
                config.FindProperty("_spark").objectReferenceValue = renderer;
                config.FindProperty("_number").objectReferenceValue = number;
                config.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            ConfigureWarning(path, AssetDatabase.LoadAssetAtPath<GameObject>(path));
        }

        private static void ConfigureWarning(string path, GameObject prefab)
        {
            var existing = new SerializedObject(prefab.GetComponent<EnemyBehaviour>()).FindProperty("_warning");
            if (existing.objectReferenceValue != null)
                return;
            if (prefab.transform.Find("Attack Warning") != null)
                throw new InvalidOperationException("An unassigned attack warning already exists.");

            var sprite = GetIndicator(WarningPath, true);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var actor = root.GetComponent<SpriteRenderer>();
                var warning = new GameObject("Attack Warning");
                warning.transform.SetParent(root.transform, false);
                warning.transform.localPosition = new Vector3(0f, 0.78f);
                var renderer = warning.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
                renderer.sortingLayerID = actor.sortingLayerID;
                renderer.sortingOrder = actor.sortingOrder + 6;
                renderer.enabled = false;
                var config = new SerializedObject(root.GetComponent<EnemyBehaviour>());
                config.FindProperty("_warning").objectReferenceValue = renderer;
                config.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Sprite GetIndicator(string path, bool warning)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                return sprite;

            if (!File.Exists(path))
            {
                var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                try
                {
                    texture.SetPixels(new Color[256]);
                    for (int y = 2; y < 14; y++)
                    for (int x = 2; x < 14; x++)
                    {
                        float dx = Mathf.Abs(x - 7.5f);
                        float dy = Mathf.Abs(y - 7.5f);
                        if (warning)
                        {
                            bool stem = x >= 6 && x <= 9 && y >= 7 && y <= 13;
                            bool dot = x >= 6 && x <= 9 && y >= 3 && y <= 5;
                            if (stem || dot)
                            {
                                bool outline = x == 6 || x == 9 || y == 3 || y == 5 || y == 7 || y == 13;
                                texture.SetPixel(x, y, outline ? new Color32(85, 35, 23, 255) : new Color32(255, 193, 71, 255));
                            }
                        }
                        else if ((dx <= 1f || dy <= 1f) && dx + dy < 7f)
                            texture.SetPixel(x, y, dx + dy < 3f ? Color.white : new Color32(255, 219, 85, 255));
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
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
