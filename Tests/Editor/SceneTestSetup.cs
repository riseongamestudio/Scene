using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Scene.Editor.Tests {
    public sealed class SceneTestSetup : IPrebuildSetup {
        public void Setup() { new RiseOn.Bootstrap.Testing.BootTestSetup().Setup(); Create(); }
        public static void Create() {
            Directory.CreateDirectory("Assets/SceneTests");
            var active = EditorSceneManager.GetActiveScene();
            foreach (var name in new[] { "Source", "Target", "Independent", "Loading" }) {
                var path = "Assets/SceneTests/" + name + ".unity";
                if (File.Exists(path)) continue;
                // Play Mode runs start from a saved scene that belongs to the test runner. Closing it would hang the run.
                var single = string.IsNullOrEmpty(active.path);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, single ? NewSceneMode.Single : NewSceneMode.Additive);
                EditorSceneManager.SetActiveScene(scene);
                if (name is "Loading") {
                    var root = new GameObject("Loading art", typeof(Canvas), typeof(CanvasGroup), typeof(LoadingSceneBinding));
                    var data = new SerializedObject(root.GetComponent<LoadingSceneBinding>()); data.FindProperty("loading").objectReferenceValue = root.GetComponent<CanvasGroup>(); data.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.SaveScene(scene, path);
                if (single) active = scene;
                else {
                    EditorSceneManager.SetActiveScene(active);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            EditorBuildSettings.scenes = new[] { "Source", "Target", "Independent", "Loading" }.Select(name => new EditorBuildSettingsScene("Assets/SceneTests/" + name + ".unity", true)).ToArray();
            var importer = AssetImporter.GetAtPath("Packages/com.riseon.scene/Runtime/Transitions/Assets/Noise.png") as TextureImporter;
            if (importer != null && (importer.sRGBTexture || importer.mipmapEnabled || importer.isReadable || importer.wrapMode is not TextureWrapMode.Clamp)) {
                importer.sRGBTexture = false; importer.mipmapEnabled = false; importer.isReadable = false; importer.wrapMode = TextureWrapMode.Clamp; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.filterMode = FilterMode.Bilinear; importer.SaveAndReimport();
            }
            SceneBuild.Generate(); AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Assets/SceneTests/Resources/SceneTestEffects");
            AssetDatabase.Refresh();
            foreach (var name in new[] { "Fade", "Crossfade", "Slide", "Wipe", "Iris", "Dissolve", "AuthoredCover" }) {
                var destination = "Assets/SceneTests/Resources/SceneTestEffects/" + name + ".prefab";
                if (File.Exists(destination)) AssetDatabase.DeleteAsset(destination);
                if (!AssetDatabase.CopyAsset("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets/" + name + ".prefab", destination)) throw new IOException("Could not copy the effect fixture: " + name);
            }
        }
        public static void Presets() { ScenePresetAssets.Create("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets"); }
        public static void CaptureSettings() {
            SettingsService.OpenProjectSettings("Project/RiseOn/Scene");
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>().Where(window => window.GetType().Name.Contains("SettingsWindow")).ToArray();
            File.WriteAllText("../settings-capture.txt", windows.Length is 0 ? "Unity batchmode did not create a SettingsWindow. Pixel/theme/DPI/narrow-layout verification requires an interactive Editor session. No GUI Editor was opened." : "SettingsWindow exists in batchmode; native capture is unavailable to this harness.");
        }
    }
}