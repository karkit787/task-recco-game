using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TaskReccoGame.Player;
using TaskReccoGame.Recommendations;
using TaskReccoGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaskReccoGame.Editor
{
    public static class GuildSharingSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PrefabPath = "Assets/Prefabs/GuildRepresentative.prefab";
        private const string SpritePath = "Assets/Art/Sprites/guild_representative.png";
        private const string SheetPath = "Assets/Art/Background/tiny_dungeon/tilemap_packed.png";
        private static readonly Vector3 Position = new(-3.5f, -4.5f, 0f);

        [MenuItem("Tools/Recommendations/Set Up SampleScene Guild Sharing")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure Guild sharing in Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty) throw new InvalidOperationException("Save SampleScene first.");

            var roots = scene.GetRootGameObjects();
            var knowledge = All<SystemKnowledgeService>(scene).Single();
            var player = All<PlayerInteraction>(scene).Single();
            var perception = player.GetComponent<PlayerPerception>();
            var sources = new SerializedObject(knowledge).FindProperty("_authorizedSources");
            var hud = roots.Single(r => r.name == "Gameplay HUD");
            if (perception == null || string.IsNullOrWhiteSpace(perception.KnowledgeSourceId) ||
                sources.arraySize != 1 || sources.GetArrayElementAtIndex(0).objectReferenceValue != perception ||
                !knowledge.isActiveAndEnabled || hud.GetComponent<GameplayHud>() == null ||
                hud.GetComponent<Canvas>() == null || TMP_Settings.defaultFontAsset == null)
                throw new InvalidOperationException("Guild requires configured knowledge, player and gameplay HUD.");

            var guild = All<GuildRepresentative>(scene).SingleOrDefault();
            var view = All<GuildSharingView>(scene).SingleOrDefault();
            if (guild != null || view != null)
            {
                if (guild == null || view == null || view.gameObject != hud ||
                    !guild.isActiveAndEnabled || guild.GetComponentInChildren<SpriteRenderer>() == null ||
                    new SerializedObject(guild).FindProperty("_knowledge").objectReferenceValue != knowledge ||
                    !ValidView(view, player))
                    throw new InvalidOperationException("Conflicting Guild configuration; inspect existing references.");
                return;
            }

            if (roots.Any(r => r.name == "Guild Representative") || hud.transform.Find("Guild Sharing Modal") != null)
                throw new InvalidOperationException("Conflicting Guild object or modal name.");

            Physics2D.SyncTransforms();
            if (Physics2D.OverlapCircleAll(Position, 0.65f, LayerMask.GetMask("Default", "Objective", "Enemy")).Length != 0)
                throw new InvalidOperationException("Guild placement is obstructed.");

            var prefab = GetPrefab();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Place Guild Representative");
            instance.name = "Guild Representative";
            instance.transform.position = Position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            guild = instance.GetComponent<GuildRepresentative>();
            GameplayHudSetup.Bind(guild, ("_knowledge", knowledge));
            PrefabUtility.RecordPrefabInstancePropertyModifications(guild);
            CreateView(hud, player);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unable to save Guild configuration.");
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        private static bool ValidView(GuildSharingView view, PlayerInteraction player)
        {
            var config = new SerializedObject(view);
            var panel = config.FindProperty("_panel").objectReferenceValue as GameObject;
            var buttons = new[] { "_share", "_notNow", "_close" }
                .Select(name => config.FindProperty(name).objectReferenceValue as Button).ToArray();
            return config.FindProperty("_interaction").objectReferenceValue == player &&
                panel != null && panel.transform.parent == view.transform &&
                buttons.All(button => button != null && button.transform.IsChildOf(panel.transform)) &&
                buttons.Distinct().Count() == buttons.Length;
        }

        private static GameObject GetPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                if (prefab.GetComponent<GuildRepresentative>() == null || prefab.GetComponentInChildren<SpriteRenderer>() == null ||
                    prefab.GetComponent<BoxCollider2D>() == null)
                    throw new InvalidOperationException("Existing Guild prefab conflicts.");
                return prefab;
            }
            var sprite = GetSprite();
            var root = new GameObject("Guild Representative", typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(GuildRepresentative));
            try
            {
                root.layer = LayerMask.NameToLayer("Objective");
                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 10;
                var range = root.GetComponent<BoxCollider2D>();
                range.isTrigger = true;
                range.size = new Vector2(0.65f, 0.75f);
                var body = new GameObject("Body", typeof(BoxCollider2D));
                body.transform.SetParent(root.transform, false);
                var collider = body.GetComponent<BoxCollider2D>();
                collider.size = new Vector2(0.32f, 0.24f);
                collider.offset = new Vector2(0, -0.22f);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static Sprite GetSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            if (sprite != null) return sprite;
            if (File.Exists(SpritePath)) throw new InvalidOperationException("Guild sprite asset is invalid.");

            // The CC0 Tiny Dungeon packed sheet contains a purple-hatted civilian at column 0, row 7.
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var tile = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            try
            {
                if (!sheet.LoadImage(File.ReadAllBytes(SheetPath))) throw new InvalidOperationException("Cannot load NPC artwork.");
                tile.SetPixels(sheet.GetPixels(0, sheet.height - 8 * 16, 16, 16));
                tile.Apply();
                File.WriteAllBytes(SpritePath, tile.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
                UnityEngine.Object.DestroyImmediate(tile);
            }
            AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        private static void CreateView(GameObject hud, PlayerInteraction player)
        {
            var font = TMP_Settings.defaultFontAsset;
            var white = new Color(0.94f, 0.96f, 0.93f);
            var overlay = GameplayHudSetup.CreateRect((RectTransform)hud.transform, "Guild Sharing Modal");
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            GameplayHudSetup.AddBackground(overlay, new Color(0, 0, 0, 0.65f)).raycastTarget = true;
            var panel = GameplayHudSetup.Panel(overlay, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, 720);
            var title = GameplayHudSetup.Label(panel, font, "Title", 34, white, "Adventurer's Guild — Information Sharing");
            title.fontStyle = FontStyles.Bold;
            GameplayHudSetup.Label(panel, font, "Consent", 26, white,
                "Share your current location and information about nearby available objectives with the Guild?\n\n" +
                "Sharing may improve future recommendations. Your location is recorded only when you choose to share.\n\n" +
                "You can continue exploring and completing objectives if you decline.");
            var choiceColor = new Color(0.18f, 0.38f, 0.27f);
            var share = GameplayHudSetup.ActionButton(panel, font, "Share Information", choiceColor);
            var notNow = GameplayHudSetup.ActionButton(panel, font, "Not Now", choiceColor);
            var close = GameplayHudSetup.ActionButton(panel, font, "Close", new Color(0.20f, 0.25f, 0.28f));
            var view = Undo.AddComponent<GuildSharingView>(hud);
            GameplayHudSetup.Bind(view, ("_interaction", player), ("_panel", overlay.gameObject),
                ("_share", share), ("_notNow", notNow), ("_close", close));
            overlay.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(overlay.gameObject, "Create Guild Sharing UI");
        }

        public static void VerifySetup()
        {
            Configure();
            var hashes = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Concat(new[] { "ProjectSettings/TagManager.asset" }).ToDictionary(path => path, Hash);
            Configure();
            SystemKnowledgeSetup.VerifySetup();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var guild = All<GuildRepresentative>(scene).Single();
            if (All<GuildSharingView>(scene).Length != 1)
                throw new InvalidOperationException("Guild UI was duplicated.");
            var original = guild.transform.position;
            try
            {
                guild.transform.position = original + Vector3.right * 0.2f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(guild.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Configure();
                if (guild.transform.position != original + Vector3.right * 0.2f)
                    throw new InvalidOperationException("Guild position was reset.");
            }
            finally
            {
                guild.transform.position = original;
                PrefabUtility.RecordPrefabInstancePropertyModifications(guild.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length + 1 != hashes.Count ||
                hashes.Any(pair => Hash(pair.Key) != pair.Value))
                throw new InvalidOperationException("Guild setup changed asset hashes.");
            Debug.Log($"Guild setup preserved {hashes.Count} asset hashes.");
        }

        private static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
