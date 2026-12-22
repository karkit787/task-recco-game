using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TaskReccoGame.Editor
{
    internal static class CombatAnimationSetup
    {
        private const string PlayerSheet = "Assets/Art/Sprites/char_attack_spritesheet.png";
        private const string SlimeSheet = "Assets/Art/Sprites/slime_combat_spritesheet.png";
        private const string SlimeAttackSheet = "Assets/Art/Sprites/slime_attack_spritesheet.png";
        private const int AttackFrameSize = 112;
        private const string Folder = "Assets/Animations/Combat";
        private static readonly string[] Directions = { "Down", "Left", "Right", "Up" };

        internal static AnimatorController Configure(Animator animator)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Animations", "Combat");
            var playerController = animator.runtimeAnimatorController as AnimatorController;
            if (playerController == null)
                throw new InvalidOperationException("Combat requires the existing base player Animator Controller in Edit Mode.");

            UpgradeAttackSheet();
            var attackSprites = EnsureSheet(PlayerSheet, AttackFrameSize, AttackFrameSize, 3, 4, DrawPlayerSheet);
            var machine = playerController.layers[0].stateMachine;
            for (int direction = 0; direction < Directions.Length; direction++)
            {
                string name = "Attack" + Directions[direction];
                var clip = EnsureClip(name, attackSprites.Skip(direction * 3).Take(3).ToArray(), 7.5f, false);
                EnsureState(machine, name, clip);
            }
            EditorUtility.SetDirty(playerController);

            var slimeSprites = EnsureSheet(SlimeSheet, 16, 16, 3, 4, DrawSlimeSheet);
            string path = Folder + "/Slime.controller";
            var enemyController = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (enemyController == null)
                enemyController = AnimatorController.CreateAnimatorControllerAtPath(path);

            var enemyMachine = enemyController.layers[0].stateMachine;
            string[] states = { "Idle", "Move", "Hurt", "Death" };
            for (int i = 0; i < states.Length; i++)
            {
                var clip = EnsureClip("Slime" + states[i], slimeSprites.Skip(i * 3).Take(3).ToArray(),
                    i == 0 ? 4f : i == 1 ? 8f : i == 2 ? 15f : 6f, i < 2);
                var state = EnsureState(enemyMachine, states[i], clip);
                if (i == 0 && enemyMachine.defaultState != state)
                    enemyMachine.defaultState = state;
            }
            var enemyAttackSprites = EnsureSheet(SlimeAttackSheet, 16, 16, 3, 2, DrawSlimeAttackSheet);
            EnsureState(enemyMachine, "Telegraph", EnsureClip("SlimeTelegraph", enemyAttackSprites.Take(3).ToArray(), 5.5f, false));
            EnsureState(enemyMachine, "Attack", EnsureClip("SlimeAttack", enemyAttackSprites.Skip(3).Take(3).ToArray(), 13.6f, false));
            AssetDatabase.SaveAssets();
            return enemyController;
        }

        private static AnimatorState EnsureState(AnimatorStateMachine machine, string name, AnimationClip clip)
        {
            var existing = machine.states.SingleOrDefault(item => item.state.name == name).state;
            if (existing != null)
            {
                if (existing.motion != clip)
                    throw new InvalidOperationException($"Conflicting Animator state: {name}.");
                return existing;
            }
            var state = machine.AddState(name);
            state.motion = clip;
            return state;
        }

        private static AnimationClip EnsureClip(string name, Sprite[] sprites, float fps, bool loop)
        {
            string path = Folder + "/" + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
                return existing;

            var clip = new AnimationClip { name = name, frameRate = fps };
            var frames = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), frames);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static Sprite[] EnsureSheet(string path, int width, int height, int columns, int rows,
            Action<Texture2D> draw)
        {
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            if (existing.Length > 0)
            {
                if (existing.Length != columns * rows)
                    throw new InvalidOperationException($"Unexpected sprites in {path}.");
                return existing.OrderBy(sprite => int.Parse(sprite.name.Split('_').Last())).ToArray();
            }

            WriteSheet(path, width, height, columns, rows, draw);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = new SpriteRect[columns * rows];
            for (int i = 0; i < rects.Length; i++)
            {
                rects[i] = new SpriteRect
                {
                    name = Path.GetFileNameWithoutExtension(path) + "_" + i,
                    spriteID = GUID.Generate(),
                    rect = new Rect(i % columns * width, (rows - 1 - i / columns) * height, width, height),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                .SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(sprite => int.Parse(sprite.name.Split('_').Last())).ToArray();
        }

        // Explicit artwork iteration only. The normal setup preserves imported sprites and their GUIDs.
        public static void RegenerateArtwork()
        {
            if (!File.Exists(PlayerSheet) || !File.Exists(SlimeSheet))
                throw new InvalidOperationException("Run combat setup before regenerating combat artwork.");

            UpgradeAttackSheet();
            WriteSheet(PlayerSheet, AttackFrameSize, AttackFrameSize, 3, 4, DrawPlayerSheet);
            WriteSheet(SlimeSheet, 16, 16, 3, 4, DrawSlimeSheet);
            AssetDatabase.ImportAsset(PlayerSheet, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(SlimeSheet, ImportAssetOptions.ForceSynchronousImport);
            if (File.Exists(SlimeAttackSheet))
            {
                WriteSheet(SlimeAttackSheet, 16, 16, 3, 2, DrawSlimeAttackSheet);
                AssetDatabase.ImportAsset(SlimeAttackSheet, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void UpgradeAttackSheet()
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(PlayerSheet).OfType<Sprite>().ToArray();
            if (sprites.Length == 0 || sprites.All(sprite => sprite.rect.width == AttackFrameSize && sprite.rect.height == AttackFrameSize))
                return;
            if (sprites.Length != 12 || sprites.Any(sprite => sprite.rect.width != 48 || sprite.rect.height != 64))
                throw new InvalidOperationException("The attack sprite sheet has unexpected dimensions. Preserve custom artwork and update the frame layout explicitly.");

            var importer = (TextureImporter)AssetImporter.GetAtPath(PlayerSheet);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rects = provider.GetSpriteRects();
            foreach (var rect in rects)
            {
                int index = int.Parse(rect.name.Split('_').Last());
                rect.rect = new Rect(index % 3 * AttackFrameSize, (3 - index / 3) * AttackFrameSize,
                    AttackFrameSize, AttackFrameSize);
            }
            // Retain the SpriteRect IDs so existing attack clips continue to reference the same sprites.
            WriteSheet(PlayerSheet, AttackFrameSize, AttackFrameSize, 3, 4, DrawPlayerSheet);
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void WriteSheet(string path, int width, int height, int columns, int rows,
            Action<Texture2D> draw)
        {
            var texture = new Texture2D(width * columns, height * rows, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels(new Color[texture.width * texture.height]);
                draw(texture);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static void DrawPlayerSheet(Texture2D output)
        {
            var source = new Texture2D(2, 2);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes("Assets/Art/Sprites/char_spritesheet.png")) ||
                    source.width != 128 || source.height != 192)
                    throw new InvalidOperationException("Unexpected player source sheet dimensions.");

                Vector2Int[] facing = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
                for (int row = 0; row < 4; row++)
                for (int frame = 0; frame < 3; frame++)
                {
                    int x0 = frame * AttackFrameSize;
                    int y0 = (3 - row) * AttackFrameSize;
                    var pixels = source.GetPixels(0, (3 - row) * 48, 32, 48);
                    // Remove the idle weapon arm; the other arm and the feet retain the original pose.
                    for (int y = 25; y <= 36; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        int index = (47 - y) * 32 + x;
                        Color32 pixel = pixels[index];
                        if ((row == 0 && x < 10) || (row == 3 && x > 21))
                            pixels[index] = Color.clear;
                        else if ((row == 1 || row == 2) && pixel.a > 0 && pixel.r > 160 && pixel.g > 95)
                            pixels[index] = new Color32(51, 72, 40, 255);
                    }
                    output.SetPixels(x0 + 40, y0 + 32, 32, 48, pixels);
                    Vector2Int direction = facing[row];
                    Vector2Int side = new(-direction.y, direction.x);
                    Vector2Int grip = new Vector2Int(56, 54) + direction * (frame == 1 ? 10 : 5)
                        + side * (frame == 0 ? -11 : frame == 2 ? 9 : 0);
                    Vector2Int tip = grip + direction * (frame == 1 ? 34 : 24)
                        + side * (frame == 0 ? -14 : frame == 2 ? 14 : 0);
                    Vector2Int shoulder = new(row == 0 ? 49 : row == 3 ? 62 : row == 1 ? 57 : 54, 55);
                    Vector2Int elbow = shoulder + (grip - shoulder) / 2 + side * (frame == 0 ? -2 : 0);
                    var sleeveOutline = new Color32(28, 38, 24, 255);
                    var sleeve = new Color32(51, 72, 40, 255);
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, shoulder, elbow, 2, sleeveOutline);
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, elbow, grip, 2, sleeveOutline);
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, shoulder, elbow, 1, sleeve);
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, elbow, grip, 1, sleeve);
                    Vector2Int baseBlade = grip + direction * 2;
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, grip, baseBlade, 2, new Color32(74, 49, 31, 255));
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, baseBlade - side * 3, baseBlade + side * 3, 1, new Color32(190, 132, 57, 255));
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, baseBlade, tip, 2, new Color32(46, 54, 64, 255));
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, baseBlade, tip, 1, new Color32(218, 234, 237, 255));
                    Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, grip, grip, 1, new Color32(255, 202, 157, 255));
                    if (frame == 1)
                    {
                        Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, tip + side * 10 - direction * 3, tip + side * 18 - direction * 11,
                            1, new Color32(246, 228, 162, 255));
                        Stroke(output, x0, y0, AttackFrameSize, AttackFrameSize, tip + side * 10 - direction * 3,
                            tip - side * 3, 1, new Color32(246, 228, 162, 255));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        private static void Stroke(Texture2D texture, int x0, int y0, int width, int height,
            Vector2Int start, Vector2Int end, int radius, Color32 color)
        {
            int length = Mathf.Max(Mathf.Abs(end.x - start.x), Mathf.Abs(end.y - start.y));
            for (int i = 0; i <= length; i++)
            {
                float t = length == 0 ? 0f : (float)i / length;
                int x = Mathf.RoundToInt(Mathf.Lerp(start.x, end.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(start.y, end.y, t));
                for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                    if (x + dx >= 0 && x + dx < width && y + dy >= 0 && y + dy < height)
                        texture.SetPixel(x0 + x + dx, y0 + y + dy, color);
            }
        }

        private static void DrawSlimeAttackSheet(Texture2D texture)
        {
            for (int row = 0; row < 2; row++)
            for (int frame = 0; frame < 3; frame++)
            {
                int x0 = frame * 16;
                int y0 = (1 - row) * 16;
                float radiusX = row == 0 ? 5.5f + frame * 0.4f : frame == 1 ? 4.5f : 6.4f;
                float radiusY = row == 0 ? 4.5f - frame * 0.75f : frame == 1 ? 5.5f : 3.3f;
                float centerY = 2f + radiusY + (row == 1 && frame == 1 ? 2f : 0f);
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float distance = Mathf.Pow((x - 7.5f) / radiusX, 2) + Mathf.Pow((y - centerY) / radiusY, 2);
                    if (distance > 1f)
                        continue;
                    Color32 color = distance > 0.72f ? new Color32(28, 49, 65, 255) :
                        row == 0 ? new Color32(251, 191, 82, 255) :
                        y > centerY ? new Color32(148, 244, 234, 255) : new Color32(47, 140, 165, 255);
                    texture.SetPixel(x0 + x, y0 + y, color);
                }
                int eyeY = Mathf.RoundToInt(centerY);
                texture.SetPixel(x0 + 5, y0 + eyeY, new Color32(30, 45, 34, 255));
                texture.SetPixel(x0 + 10, y0 + eyeY, new Color32(30, 45, 34, 255));
            }
        }

        private static void DrawSlimeSheet(Texture2D texture)
        {
            for (int row = 0; row < 4; row++)
            for (int frame = 0; frame < 3; frame++)
            {
                int x0 = frame * 16;
                int y0 = (3 - row) * 16;
                float radiusX = row == 3 ? 6f - frame : row == 2 ? 6.5f - frame * 0.5f : 5.5f + (frame == 1 ? 0.5f : 0f);
                float radiusY = row == 3 ? 4f - frame * 1.35f : row == 2 ? 3.3f + frame * 0.45f : 4.5f + (frame == 1 ? 1f : 0f);
                float lift = row == 1 && frame == 1 ? 2f : 0f;
                float centerY = 2f + radiusY + lift;
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float distance = Mathf.Pow((x - 7.5f) / radiusX, 2) + Mathf.Pow((y - centerY) / radiusY, 2);
                    if (distance > 1f)
                        continue;
                    Color32 color = distance > 0.72f ? new Color32(28, 49, 65, 255) :
                        row == 2 ? (frame == 0 ? new Color32(235, 166, 95, 255) : new Color32(180, 208, 99, 255)) :
                        y > centerY ? new Color32(105, 220, 212, 255) : new Color32(46, 129, 158, 255);
                    texture.SetPixel(x0 + x, y0 + y, color);
                }

                if (row != 3)
                {
                    int eyeY = Mathf.RoundToInt(centerY);
                    var eye = new Color32(30, 45, 34, 255);
                    texture.SetPixel(x0 + 5, y0 + eyeY, eye);
                    texture.SetPixel(x0 + 10, y0 + eyeY, eye);
                    texture.SetPixel(x0 + 4, y0 + eyeY + 2, new Color32(224, 250, 235, 255));
                    texture.SetPixel(x0 + 5, y0 + eyeY + 2, new Color32(224, 250, 235, 255));
                }
            }
        }
    }
}
