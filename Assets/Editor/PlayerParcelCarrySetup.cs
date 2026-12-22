using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TaskReccoGame.Player;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    internal static class PlayerParcelCarrySetup
    {
        private const string SourcePath = "Assets/Art/Sprites/char_spritesheet.png";
        private const string CarrySheetPath = "Assets/Art/Sprites/char_carry_spritesheet.png";
        private const string ControllerPath = "Assets/Animations/Player/PlayerCarry.overrideController";
        private const int FrameWidth = 32;
        private const int FrameHeight = 48;

        internal static void Configure(GameObject player)
        {
            if (player.GetComponent<PlayerParcelCarry>() != null)
                return;

            var animator = player.GetComponent<Animator>();
            var playerRenderer = player.GetComponent<SpriteRenderer>();
            if (animator == null || playerRenderer == null || animator.runtimeAnimatorController == null)
                throw new InvalidOperationException("Parcel carrying requires the existing player animator and sprite renderer.");

            var controller = GetController(animator.runtimeAnimatorController);
            var attachment = new GameObject("Carried Parcel");
            Undo.RegisterCreatedObjectUndo(attachment, "Create carried parcel attachment");
            attachment.transform.SetParent(player.transform, false);
            attachment.transform.localPosition = new Vector3(0f, 1.625f);
            var renderer = Undo.AddComponent<SpriteRenderer>(attachment);
            renderer.sharedMaterial = playerRenderer.sharedMaterial;
            renderer.sortingLayerID = playerRenderer.sortingLayerID;
            renderer.sortingOrder = playerRenderer.sortingOrder + 1;
            renderer.enabled = false;

            var carry = Undo.AddComponent<PlayerParcelCarry>(player);
            var config = new SerializedObject(carry);
            config.FindProperty("_carryController").objectReferenceValue = controller;
            config.FindProperty("_parcel").objectReferenceValue = renderer;
            config.ApplyModifiedProperties();
        }

        private static AnimatorOverrideController GetController(RuntimeAnimatorController baseController)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ControllerPath);
            if (existing != null)
                return existing;

            EnsureCarrySheet();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(CarrySheetPath).OfType<Sprite>()
                .ToDictionary(sprite => sprite.name);
            var controller = new AnimatorOverrideController(baseController);
            AssetDatabase.CreateAsset(controller, ControllerPath);

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            foreach (var clip in baseController.animationClips.Distinct())
            {
                var carryClip = Object.Instantiate(clip);
                carryClip.name = clip.name + "_Carry";
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(carryClip))
                {
                    if (binding.type != typeof(SpriteRenderer) || binding.propertyName != "m_Sprite")
                        continue;

                    var frames = AnimationUtility.GetObjectReferenceCurve(carryClip, binding);
                    for (int i = 0; i < frames.Length; i++)
                    {
                        var original = (Sprite)frames[i].value;
                        string index = original.name.Substring("char_spritesheet_".Length);
                        frames[i].value = sprites["carry_" + index];
                    }
                    AnimationUtility.SetObjectReferenceCurve(carryClip, binding, frames);
                }
                AssetDatabase.AddObjectToAsset(carryClip, controller);
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(clip, carryClip));
            }
            controller.ApplyOverrides(overrides);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void EnsureCarrySheet()
        {
            if (AssetDatabase.LoadAllAssetsAtPath(CarrySheetPath).OfType<Sprite>().Any())
                return;

            var source = new Texture2D(2, 2);
            var output = new Texture2D(FrameWidth * 4, FrameHeight * 4, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(SourcePath)) ||
                    source.width != output.width || source.height != output.height)
                    throw new InvalidOperationException("The carry pose expects the existing 4-by-4 character sheet.");

                for (int row = 0; row < 4; row++)
                {
                    for (int column = 0; column < 4; column++)
                        DrawCarryFrame(source, output, row, column);
                }
                output.Apply();
                File.WriteAllBytes(CarrySheetPath, output.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(output);
            }

            AssetDatabase.ImportAsset(CarrySheetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(CarrySheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = new SpriteRect[16];
            for (int i = 0; i < rects.Length; i++)
            {
                rects[i] = new SpriteRect
                {
                    name = "carry_" + i,
                    spriteID = GUID.Generate(),
                    rect = new Rect(i % 4 * FrameWidth, (3 - i / 4) * FrameHeight, FrameWidth, FrameHeight),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                .SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void DrawCarryFrame(Texture2D source, Texture2D output, int row, int column)
        {
            int startX = column * FrameWidth;
            int startY = (3 - row) * FrameHeight;
            var shirt = new Color32(51, 72, 40, 255);
            var dark = new Color32(28, 38, 24, 255);
            var skin = new Color32(255, 202, 157, 255);
            var skinShadow = new Color32(190, 120, 83, 255);

            // The original walking legs are retained. A fixed upper body supports the raised arms.
            for (int y = 0; y < FrameHeight; y++)
            {
                for (int x = 0; x < FrameWidth; x++)
                {
                    int sourceX = y < 36 ? x : startX + x;
                    Color32 color = source.GetPixel(sourceX, startY + FrameHeight - 1 - y);
                    if (y >= 25 && y < 36)
                    {
                        if (x < 9 || x > 22)
                            color = new Color32(0, 0, 0, 0);
                        else if (color.r > 160 && color.g > 95 && color.a > 0)
                            color = shirt;
                    }
                    output.SetPixel(startX + x, startY + FrameHeight - 1 - y, color);
                }
            }

            void Paint(int x, int y, Color32 color) =>
                output.SetPixel(startX + x, startY + FrameHeight - 1 - y, color);

            void Stroke(Vector2Int from, Vector2Int to, int radius, Color32 color)
            {
                int length = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
                for (int i = 0; i <= length; i++)
                {
                    float t = length == 0 ? 0 : (float)i / length;
                    int x = Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t));
                    int y = Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t));
                    for (int dx = -radius; dx <= radius; dx++)
                        for (int dy = -radius; dy <= radius; dy++)
                            if (x + dx >= 0 && x + dx < FrameWidth && y + dy >= 0 && y + dy < FrameHeight)
                                Paint(x + dx, y + dy, color);
                }
            }

            void Arm(int shoulder, int elbow, int hand)
            {
                var shoulderPoint = new Vector2Int(shoulder, 27);
                var elbowPoint = new Vector2Int(elbow, 15);
                var handPoint = new Vector2Int(hand, 3);
                Stroke(shoulderPoint, elbowPoint, 2, dark);
                Stroke(elbowPoint, handPoint, 1, dark);
                Stroke(shoulderPoint, elbowPoint, 1, shirt);
                Stroke(elbowPoint, handPoint, 0, skinShadow);
                Stroke(new Vector2Int(hand, 2), new Vector2Int(hand, 5), 1, skin);
            }

            if (row == 0 || row == 3)
            {
                Arm(9, 5, 10);
                Arm(22, 26, 21);
            }
            else if (row == 1)
            {
                Arm(17, 8, 10);
            }
            else
            {
                Arm(14, 23, 21);
            }
        }
    }
}
