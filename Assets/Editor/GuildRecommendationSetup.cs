using System;
using System.IO;
using System.Linq;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.Recommendations;
using TaskReccoGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Editor
{
    public static class GuildRecommendationSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        [MenuItem("Tools/Recommendations/Set Up SampleScene Guild Recommendations")]
        public static void Configure()
        {
            RecommendationRankingSetup.Configure();
            GuildSharingSetup.Configure();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var player = All<PlayerInteraction>(scene).Single();
            var ranking = All<RecommendationRankingService>(scene).Single();
            var candidates = All<RecommendationCandidateService>(scene).Single();
            var hud = All<GuildSharingView>(scene).Single().gameObject;
            if (player.GetComponent<PlayerActiveObjectives>() == null || player.GetComponent<PlayerCapabilities>() == null)
                throw new InvalidOperationException("Missing player acceptance or capabilities.");
            ranking.Configuration.Validate();
            var controller = All<GuildRecommendationController>(scene).SingleOrDefault();
            var view = All<GuildRecommendationView>(scene).SingleOrDefault();
            if (controller != null || view != null)
            {
                if (controller == null || view == null || controller.gameObject != hud || view.gameObject != hud ||
                    !Matches(controller, "_interaction", player) || !Matches(controller, "_ranking", ranking) ||
                    !Matches(controller, "_candidates", candidates) || !Matches(view, "_interaction", player) ||
                    !Matches(view, "_controller", controller) ||
                    new[] { "_menu", "_panel", "_details", "_share", "_request", "_menuClose", "_consent",
                        "_accept", "_reject", "_next", "_close" }.Any(field =>
                        new SerializedObject(view).FindProperty(field).objectReferenceValue == null))
                    throw new InvalidOperationException("Conflicting Guild recommendation UI configuration.");
                return;
            }

            if (hud.transform.Find("Guild Menu Modal") != null || hud.transform.Find("Guild Recommendation Modal") != null)
                throw new InvalidOperationException("Conflicting Guild modal names.");
            controller = Undo.AddComponent<GuildRecommendationController>(hud);
            GameplayHudSetup.Bind(controller, ("_interaction", player), ("_ranking", ranking), ("_candidates", candidates));
            view = Undo.AddComponent<GuildRecommendationView>(hud);
            var menu = Overlay(hud, "Guild Menu Modal");
            var panel = Overlay(hud, "Guild Recommendation Modal");
            var font = TMP_Settings.defaultFontAsset;
            var white = new Color(0.94f, 0.96f, 0.93f);
            var green = new Color(0.18f, 0.38f, 0.27f);
            var neutral = new Color(0.20f, 0.25f, 0.28f);
            var menuBody = GameplayHudSetup.Panel(menu, "Panel", new Vector2(.5f, .5f), Vector2.zero, 720);
            var body = GameplayHudSetup.Panel(panel, "Panel", new Vector2(.5f, .5f), Vector2.zero, 780);
            GameplayHudSetup.Label(menuBody, font, "Title", 34, white, "Adventurer's Guild").fontStyle = FontStyles.Bold;
            GameplayHudSetup.Label(body, font, "Title", 34, white, "Recommended Objective").fontStyle = FontStyles.Bold;
            var details = GameplayHudSetup.Label(body, font, "Details", 26, white);
            GameplayHudSetup.Bind(view, ("_interaction", player), ("_controller", controller),
                ("_menu", menu.gameObject), ("_panel", panel.gameObject), ("_details", details),
                ("_share", GameplayHudSetup.ActionButton(menuBody, font, "Share Information", green)),
                ("_request", GameplayHudSetup.ActionButton(menuBody, font, "Request Recommendation", green)),
                ("_menuClose", GameplayHudSetup.ActionButton(menuBody, font, "Close", neutral)),
                ("_consent", GameplayHudSetup.ActionButton(body, font, "Share Information", green)),
                ("_accept", GameplayHudSetup.ActionButton(body, font, "Accept", green)),
                ("_reject", GameplayHudSetup.ActionButton(body, font, "Reject", neutral)),
                ("_next", GameplayHudSetup.ActionButton(body, font, "Next Recommendation", neutral)),
                ("_close", GameplayHudSetup.ActionButton(body, font, "Close", neutral)));
            menu.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save Guild UI.");
        }

        private static bool Matches(Component component, string field, UnityEngine.Object value) =>
            new SerializedObject(component).FindProperty(field).objectReferenceValue == value;

        private static RectTransform Overlay(GameObject hud, string name)
        {
            var rect = GameplayHudSetup.CreateRect((RectTransform)hud.transform, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            GameplayHudSetup.AddBackground(rect, new Color(0, 0, 0, .65f)).raycastTarget = true;
            Undo.RegisterCreatedObjectUndo(rect.gameObject, name);
            return rect;
        }

        private static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        public static void VerifySetup()
        {
            Configure();
            var hashes = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .ToDictionary(path => path, path => Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(path))));
            Configure();
            RecommendationRankingSetup.VerifySetup();
            GuildSharingSetup.VerifySetup();
            Configure();
            if (Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Length != hashes.Count ||
                hashes.Any(pair => pair.Value != Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(pair.Key)))))
                throw new InvalidOperationException("Guild recommendation setup changed asset hashes.");
            Debug.Log($"Guild recommendation setup preserved {hashes.Count} asset hashes.");
        }
    }
}
