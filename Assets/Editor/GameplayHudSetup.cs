using System;
using System.Linq;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TaskReccoGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaskReccoGame.Editor
{
    public static class GameplayHudSetup
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string CanvasName = "Gameplay HUD";
        private static readonly Color _panelColor = new(0.055f, 0.085f, 0.10f, 0.96f);
        private static readonly Color _textColor = new(0.94f, 0.96f, 0.93f);
        private static readonly Color _mutedColor = new(0.77f, 0.83f, 0.81f);
        private static readonly Color _accentColor = new(0.56f, 0.86f, 0.67f);

        [MenuItem("Tools/UI/Set Up SampleScene Gameplay HUD")]
        public static void Configure()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded && scene.isDirty)
            {
                Debug.LogWarning("Save SampleScene before configuring the HUD.");
                return;
            }

            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var roots = scene.GetRootGameObjects();
            var root = roots.SingleOrDefault(item => item.name == CanvasName);
            if (root != null && root.TryGetComponent<ActiveObjectivesTracker>(out _))
            {
                if (!root.TryGetComponent<ObjectivePreviewView>(out _))
                {
                    var existingPlayer = roots.Select(item => item.GetComponent<PlayerInteraction>())
                        .Single(component => component != null);
                    CreatePreview((RectTransform)root.transform, existingPlayer, TMP_Settings.defaultFontAsset,
                        FindWorldCamera(roots));
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException($"Could not save {ScenePath}.");
                }
                return;
            }

            var player = roots.Select(root => root.GetComponent<PlayerInteraction>()).Single(component => component != null);
            var progression = player.GetComponent<PlayerProgression>();
            var perception = player.GetComponent<PlayerPerception>();
            var font = TMP_Settings.defaultFontAsset;
            if (progression == null || perception == null || font == null ||
                (root != null && (!root.TryGetComponent<GameplayHud>(out _) || !root.TryGetComponent<Canvas>(out _))))
            {
                throw new InvalidOperationException("The HUD needs a unique root, player progression and perception, and a TMP default font.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Gameplay HUD");
            if (root == null)
            {
                root = CreateHud(scene, progression, font);
            }

            if (!player.TryGetComponent<PlayerActiveObjectives>(out var active))
            {
                active = Undo.AddComponent<PlayerActiveObjectives>(player.gameObject);
            }
            if (!root.TryGetComponent<GraphicRaycaster>(out _))
            {
                Undo.AddComponent<GraphicRaycaster>(root);
            }
            ConfigureEventSystem(scene, roots);

            var rect = (RectTransform)root.transform;
            var oldTracker = rect.Find("Objective Tracker");
            if (oldTracker != null)
            {
                Undo.DestroyObjectImmediate(oldTracker.gameObject);
                if (rect.Find("Interaction Prompt") is RectTransform prompt && prompt.sizeDelta.x < 320f)
                {
                    Undo.RecordObject(prompt, "Widen Interaction Prompt");
                    prompt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 320f);
                }
            }

            Bind(root.GetComponent<GameplayHud>(), ("_interaction", player), ("_activeObjectives", active));
            CreateTracker(rect, active, font);
            CreatePreview(rect, player, font, FindWorldCamera(roots));
            CreateInspection(rect, player, font);
            NameInteractionMarkers(roots);
            Canvas.ForceUpdateCanvases();
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            }
        }

        private static GameObject CreateHud(Scene scene, PlayerProgression progression, TMP_FontAsset font)
        {
            var root = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(root, scene);
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var rect = (RectTransform)root.transform;

            var balances = Panel(rect, "Balances", new Vector2(0f, 1f), new Vector2(28f, -28f), 206f);
            var coins = Label(balances, font, "Coins", 28f, _textColor, "Coins  0");
            var score = Label(balances, font, "Score", 28f, _textColor, "Score  0");
            Bind(root.AddComponent<ProgressionHud>(), ("_progression", progression), ("_coins", coins), ("_score", score));
            var prompt = Panel(rect, "Interaction Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 30f), 320f);
            var promptLabel = Label(prompt, font, "Text", 27f, _textColor, alignment: TextAlignmentOptions.Center);
            var notice = Panel(rect, "Notification", new Vector2(0.5f, 0f), new Vector2(0f, 112f), 550f);
            var noticeLabel = Label(notice, font, "Text", 25f, _textColor, alignment: TextAlignmentOptions.Center);
            Bind(root.AddComponent<GameplayHud>(), ("_prompt", promptLabel), ("_notification", noticeLabel));
            prompt.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(root, "Create Gameplay HUD");
            return root;
        }

        private static void CreateTracker(RectTransform root, PlayerActiveObjectives active, TMP_FontAsset font)
        {
            var tracker = Panel(root, "Active Objectives", Vector2.one, new Vector2(-28f, -28f), 422f);
            var heading = Label(tracker, font, "Heading", 23f, _accentColor);
            heading.fontStyle = FontStyles.Bold;
            var viewport = CreateRect(tracker, "Viewport");
            AddBackground(viewport, Color.clear).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var height = viewport.gameObject.AddComponent<LayoutElement>();
            var content = CreateRect(viewport, "Entries");
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            VerticalList(content, new RectOffset(), 8f);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            var row = CreateRect(tracker, "Entry Template");
            VerticalList(row, new RectOffset(12, 12, 9, 9), 4f);
            AddBackground(row, new Color(0.11f, 0.16f, 0.18f));
            var title = Label(row, font, "Name", 26f, _textColor);
            title.fontStyle = FontStyles.Bold;
            var instruction = Label(row, font, "Instruction", 22f, _textColor);
            var track = CreateRect(row, "Progress Bar");
            track.gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;
            AddBackground(track, new Color(0.22f, 0.31f, 0.31f));
            var fill = CreateRect(track, "Fill");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.up;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            AddBackground(fill, _accentColor);

            var navigation = CreateRect(row, "Navigation");
            var navigationLayout = navigation.gameObject.AddComponent<HorizontalLayoutGroup>();
            navigationLayout.spacing = 8f;
            navigationLayout.childControlWidth = true;
            navigationLayout.childControlHeight = true;
            navigationLayout.childForceExpandWidth = false;
            var distance = Label(navigation, font, "Distance", 21f, _mutedColor);
            var direction = CreateRect(navigation, "Direction");
            var arrowSize = direction.gameObject.AddComponent<LayoutElement>();
            arrowSize.preferredWidth = 24f;
            arrowSize.preferredHeight = 24f;
            ArrowStroke(direction, "Stem", new Vector2(0f, -2f), 14f, 0f);
            ArrowStroke(direction, "Left", new Vector2(-3f, 4f), 9f, -45f);
            ArrowStroke(direction, "Right", new Vector2(3f, 4f), 9f, 45f);
            var entry = row.gameObject.AddComponent<ActiveObjectiveEntry>();
            Bind(entry, ("_title", title), ("_instruction", instruction), ("_distance", distance),
                ("_direction", direction), ("_fill", fill));
            row.gameObject.SetActive(false);
            Bind(Undo.AddComponent<ActiveObjectivesTracker>(root.gameObject), ("_activeObjectives", active),
                ("_panel", tracker.gameObject), ("_heading", heading), ("_content", content),
                ("_viewportLayout", height), ("_template", entry));
            tracker.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(tracker.gameObject, "Create Active Objectives Tracker");
        }

        private static void ArrowStroke(RectTransform parent, string name, Vector2 offset, float length, float rotation)
        {
            var stroke = CreateRect(parent, name);
            stroke.anchorMin = stroke.anchorMax = new Vector2(0.5f, 0.5f);
            stroke.anchoredPosition = offset;
            stroke.sizeDelta = new Vector2(2.5f, length);
            stroke.localRotation = Quaternion.Euler(0f, 0f, rotation);
            AddBackground(stroke, _accentColor);
        }

        private static UnityEngine.Camera FindWorldCamera(GameObject[] roots) =>
            roots.SelectMany(root => root.GetComponentsInChildren<UnityEngine.Camera>(true))
                .Single(camera => camera.CompareTag("MainCamera"));

        private static void CreatePreview(RectTransform root, PlayerInteraction player, TMP_FontAsset font,
            UnityEngine.Camera camera)
        {
            if (font == null || player.GetComponent<PlayerPerception>() == null)
                throw new InvalidOperationException("Objective previews require the existing font and player perception.");

            var panel = Panel(root, "Objective Preview", new Vector2(0.5f, 0.5f), Vector2.zero, 360f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(14, 14, 10, 10);
            var title = Label(panel, font, "Name", 25f, _textColor);
            title.fontStyle = FontStyles.Bold;
            var status = Label(panel, font, "Status", 20f, _accentColor);
            status.fontStyle = FontStyles.Bold;
            var details = Label(panel, font, "Details", 21f, _textColor);
            Bind(Undo.AddComponent<ObjectivePreviewView>(root.gameObject),
                ("_perception", player.GetComponent<PlayerPerception>()), ("_interaction", player),
                ("_worldCamera", camera), ("_canvas", root), ("_panel", panel),
                ("_title", title), ("_status", status), ("_details", details));
            panel.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create Objective Preview");
        }

        private static void CreateInspection(RectTransform root, PlayerInteraction player, TMP_FontAsset font)
        {
            var overlay = CreateRect(root, "Objective Inspection");
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
            AddBackground(overlay, new Color(0f, 0f, 0f, 0.52f)).raycastTarget = true;

            var panel = Panel(overlay, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, 560f);
            panel.GetComponent<VerticalLayoutGroup>().spacing = 12f;
            var title = Label(panel, font, "Name", 32f, _textColor);
            title.fontStyle = FontStyles.Bold;
            var details = Label(panel, font, "Details", 25f, _textColor);
            var distance = Label(panel, font, "Distance", 22f, _mutedColor);
            var actions = CreateRect(panel, "Actions");
            var layout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            var accept = ActionButton(actions, font, "Accept", new Color(0.18f, 0.38f, 0.27f));
            var decline = ActionButton(actions, font, "Decline", new Color(0.20f, 0.25f, 0.28f));
            Bind(Undo.AddComponent<ObjectiveInspectionView>(root.gameObject), ("_interaction", player),
                ("_panel", overlay.gameObject), ("_title", title), ("_details", details), ("_distance", distance),
                ("_accept", accept), ("_decline", decline));
            overlay.gameObject.SetActive(false);
            Undo.RegisterCreatedObjectUndo(overlay.gameObject, "Create Objective Inspection");
        }

        internal static Button ActionButton(RectTransform parent, TMP_FontAsset font, string name, Color color)
        {
            var rect = CreateRect(parent, name);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            var background = AddBackground(rect, color);
            background.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var label = Label(rect, font, "Text", 25f, _textColor, name, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        private static void ConfigureEventSystem(Scene scene, GameObject[] roots)
        {
            var system = roots.SelectMany(root => root.GetComponentsInChildren<EventSystem>(true)).SingleOrDefault();
            if (system == null)
            {
                var root = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Create EventSystem");
                system = root.GetComponent<EventSystem>();
            }
            if (!system.TryGetComponent<InputSystemUIInputModule>(out _))
            {
                var legacy = system.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    Undo.DestroyObjectImmediate(legacy);
                }
                // An unconfigured module loads the Input System's standard UI actions on enable.
                Undo.AddComponent<InputSystemUIInputModule>(system.gameObject);
            }
        }

        private static void NameInteractionMarkers(GameObject[] roots)
        {
            foreach (var objective in roots.SelectMany(root => root.GetComponentsInChildren<WorldObjective>(true)))
            {
                var name = objective.InstanceId switch
                {
                    "sample-scene-square-marker" => "Inspect Square Marker",
                    "sample-scene-east-meadow-marker" => "Inspect East Meadow Marker",
                    "sample-scene-west-lane-marker" => "Inspect West Lane Marker",
                    "sample-scene-south-bridge-marker" => "Inspect South Bridge Marker",
                    _ => null
                };
                if (name == null)
                {
                    continue;
                }

                var config = new SerializedObject(objective);
                var field = config.FindProperty("_displayNameOverride");
                if (string.IsNullOrWhiteSpace(field.stringValue))
                {
                    field.stringValue = name;
                    config.ApplyModifiedProperties();
                }
            }
        }

        internal static void Bind(Component component, params (string Name, UnityEngine.Object Value)[] fields)
        {
            var config = new SerializedObject(component);
            foreach (var field in fields)
            {
                config.FindProperty(field.Name).objectReferenceValue = field.Value;
            }
            config.ApplyModifiedProperties();
        }

        internal static RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 offset, float width)
        {
            var rect = CreateRect(parent, name);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(width, 0f);
            AddBackground(rect, _panelColor);
            VerticalList(rect, new RectOffset(18, 18, 12, 12), 5f);
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }

        private static void VerticalList(RectTransform rect, RectOffset padding, float spacing)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        internal static TMP_Text Label(RectTransform parent, TMP_FontAsset font, string name, float size,
            Color color, string text = "", TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = CreateRect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        internal static RectTransform CreateRect(RectTransform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static Image AddBackground(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
