using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.Art
{
    public static class Droid04ArtVerification
    {
        public static void Run()
        {
            Verify(true);
        }

        [MenuItem("Game/Art/Verify Approved D4")]
        public static void VerifyInEditor()
        {
            Verify(false);
        }

        private static void Verify(bool exit)
        {
            var output = Path.GetFullPath("output/imagegen/droid4/production");
            var results = new List<string>();
            GameObject instance = null;
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var prefab = Resources.Load<GameObject>("Visuals/Characters/DroidRig04");
                if (prefab == null) throw new Exception("D4 prefab is missing");
                instance = UnityEngine.Object.Instantiate(prefab);
                instance.transform.position = new Vector3(1000, 1000, 0);
                var platform = instance.transform.Find("Platform");
                var legs = platform.GetComponent<SpriteRenderer>();
                var upper = instance.transform.Find("Upper Assembly").GetComponent<SpriteRenderer>();
                var fixedSprite = upper.sprite;
                var fixedPosition = upper.transform.localPosition;
                var fixedScale = upper.transform.localScale;
                var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art/Characters/Droid04/Droid04Idle.anim");
                var run = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art/Characters/Droid04/Droid04Move.anim");
                var binding = AnimationUtility.GetObjectReferenceCurveBindings(run);
                if (binding.Length != 1 || binding[0].path != "Platform")
                    throw new Exception("Only the leg renderer may swap sprites");
                if (AnimationUtility.GetObjectReferenceCurve(run, binding[0]).Length != 6)
                    throw new Exception("Six run frames required");
                if (!AnimationUtility.GetAnimationClipSettings(run).loopTime || Math.Abs(run.frameRate - 12) > .001f)
                    throw new Exception("Expected a looping 12 fps clip");
                for (var i = 0; i < 7; i++)
                {
                    (i == 0 ? idle : run).SampleAnimation(instance, i == 0 ? 0 : (i - 1) / 12f + .001f);
                    var expected = i == 0 ? "idle" : "locomotion_" + i.ToString("D2");
                    if (legs.sprite == null || legs.sprite.name != expected || upper.sprite != fixedSprite ||
                        upper.transform.localPosition != fixedPosition || upper.transform.localScale != fixedScale)
                        throw new Exception("Frame or stationary upper mismatch: " + expected);
                    if (legs.sprite.rect.size != new Vector2(768, 655) || fixedSprite.rect != legs.sprite.rect ||
                        fixedSprite.pivot != legs.sprite.pivot || legs.sprite.pixelsPerUnit != 100)
                        throw new Exception("Canvas, pivot or PPU mismatch");
                    Render(instance, Path.Combine(output, "qa/unity_" + expected + ".png"));
                    results.Add(expected + ": imported clip, fixed upper transform/sprite, matching canvas/pivot/PPU");
                    foreach (var side in new[] { "Left", "Right", "Rear Left", "Rear Right" })
                    {
                        var nozzle = instance.transform.Find("JumpJetNozzles/" + side + " Nozzle");
                        var local = platform.InverseTransformPoint(nozzle.position);
                        var pixel = (Vector2)local * 100 + legs.sprite.pivot;
                        pixel.y = legs.sprite.rect.height - pixel.y;
                        results.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "emitter {0} {1}: {2:F4},{3:F4}", expected, side, pixel.x, pixel.y));
                    }
                }
                foreach (var part in new[] { "preview", "head", "body", "chassis", "booster" })
                {
                    var texture = Resources.Load<Texture2D>("UI/Generated/Droids/droid_04_" + part);
                    if (texture == null) throw new Exception("Missing workshop " + part);
                    var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
                    if (importer == null || importer.textureType != TextureImporterType.Default || importer.mipmapEnabled)
                        throw new Exception("Workshop importer mismatch: " + part);
                    results.Add("Workshop " + part + ": " + texture.width + "x" + texture.height);
                }
                results.Add("PASS");
                var cradleLocal = platform.InverseTransformPoint(instance.transform.Find("WeaponCradle").position);
                var cradlePixel = (Vector2)cradleLocal * 100 + legs.sprite.pivot;
                cradlePixel.y = legs.sprite.rect.height - cradlePixel.y;
                results.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "cradle: {0:F4},{1:F4}", cradlePixel.x, cradlePixel.y));
                File.WriteAllLines(Path.Combine(output, "unity_verification.txt"), results);
                Debug.Log("D4 art verification passed: seven poses and five workshop resources.");
                if (exit) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                File.WriteAllText(Path.Combine(output, "unity_verification.txt"), "FAIL: " + e);
                Debug.LogException(e);
                if (exit) EditorApplication.Exit(2);
            }
            finally
            {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void Render(GameObject instance, string path)
        {
            var holder = new GameObject("D4 Verification Camera");
            var camera = holder.AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(768, 768, 24);
            var image = new Texture2D(768, 768, TextureFormat.RGBA32, false);
            var active = RenderTexture.active;
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = 5.7f;
                camera.transform.position = instance.transform.position + new Vector3(0, .7f, -10);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.12f,.2f,.28f,1);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,768,768),0,0);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
