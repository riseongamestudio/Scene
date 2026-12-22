using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Scene.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneEditorTests {
        [TestCase("My Scene.unity", "My_Scene")]
        [TestCase("3 Level.unity", "_3_Level")]
        [TestCase("class.unity", "@class")]
        [TestCase("Gameplay.unity", "Gameplay")]
        [TestCase("__arglist.unity", "@__arglist")]
        public void NormalizesIdentifiers(string path, string expected) { Assert.That(SceneBuild.Identifier(path), Is.EqualTo(expected)); }
        [Test] public void GuidNormalizesAndSurvivesJson() {
            var value = new Holder { scene = new SceneId("ABCDEF0123456789ABCDEF0123456789") };
            var copy = JsonUtility.FromJson<Holder>(JsonUtility.ToJson(value));
            Assert.That(copy.scene, Is.EqualTo(value.scene)); Assert.That(copy.scene.Guid, Is.EqualTo("abcdef0123456789abcdef0123456789"));
            Assert.Throws<ArgumentException>(() => new SceneId("Gameplay"));
        }
        [Serializable] private sealed class Holder { public SceneId scene; }
        [Test] public void GeneratesSameBytesAndBlocksCustomStaleBuild() {
            SceneBuild.Generate(); var bytes = File.ReadAllBytes(SceneBuild.CodePath); SceneBuild.Generate();
            Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(bytes));
            var paths = SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            Assert.DoesNotThrow(() => SceneBuild.Validate(paths));
            Assert.Throws<BuildFailedException>(() => SceneBuild.Validate(paths.Reverse().ToArray()));
            Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 239, 187, 191 })); Assert.That(bytes.Last(), Is.EqualTo((byte)'}'));
        }
        [Test] public void RenderingDesiredRenameKeepsGuid() {
            const string first = "Assets/SceneTests/RenameMe.unity", moved = "Assets/SceneTests/MovedName.unity";
            AssetDatabase.CopyAsset("Assets/SceneTests/Target.unity", first);
            try {
                var before = SceneBuild.Entries(new[] { first }); var oldGuid = before[0].Guid;
                Assert.That(AssetDatabase.MoveAsset(first, moved), Is.Empty);
                var after = SceneBuild.Entries(new[] { moved }); var code = SceneBuild.Render(after);
                Assert.That(after[0].Guid, Is.EqualTo(oldGuid)); Assert.That(code, Does.Contain("MovedName")); Assert.That(code, Does.Not.Contain("RenameMe"));
            } finally { AssetDatabase.DeleteAsset(first); AssetDatabase.DeleteAsset(moved); }
        }
        [Test] public void DuplicateNormalizedNamesAreAnErrorWithBothPaths() {
            const string first = "Assets/SceneTests/My-Scene.unity", second = "Assets/SceneTests/My Scene.unity";
            AssetDatabase.CopyAsset("Assets/SceneTests/Target.unity", first); AssetDatabase.CopyAsset("Assets/SceneTests/Target.unity", second);
            try { var error = Assert.Throws<InvalidOperationException>(() => SceneBuild.Entries(new[] { first, second })); Assert.That(error.Message, Does.Contain(first).And.Contain(second)); }
            finally { AssetDatabase.DeleteAsset(first); AssetDatabase.DeleteAsset(second); }
        }
        [Test] public void GeneratedMembersDoNotConflictWithCatalogInitializer() {
            const string path = "Assets/SceneTests/Install.unity";
            const string conflict = "Assets/SceneTests/Scenes.unity";
            AssetDatabase.CopyAsset("Assets/SceneTests/Target.unity", path);
            AssetDatabase.CopyAsset("Assets/SceneTests/Target.unity", conflict);
            try {
                var code = SceneBuild.Render(SceneBuild.Entries(new[] { path }));
                Assert.That(code, Does.Contain("SceneId Install"));
                Assert.That(code, Does.Contain("global::Scenes.Install"));
                Assert.That(code.IndexOf("namespace RiseOn.Scene.Generated", StringComparison.Ordinal), Is.GreaterThan(code.IndexOf("SceneId Install", StringComparison.Ordinal)));
                Assert.That(Assert.Throws<InvalidOperationException>(() => SceneBuild.Entries(new[] { conflict })).Message, Does.Contain(conflict));
            } finally { AssetDatabase.DeleteAsset(path); AssetDatabase.DeleteAsset(conflict); }
        }
        [Test] public void TransparentCoverPresetIsRejectedBeforeStarted() {
            var root = new GameObject("Invalid Cover", typeof(RectTransform), typeof(CanvasGroup), typeof(UnityEngine.UI.Image), typeof(PresetSceneEffect));
            try {
                var effect = root.GetComponent<PresetSceneEffect>();
                var data = new SerializedObject(effect);
                data.FindProperty("color").colorValue = new Color(0, 0, 0, .5f);
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(Assert.Throws<InvalidOperationException>(() => effect.Initialize(new SceneContext())).Message, Does.Contain("opaque"));
            } finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        [TestCase(0f)]
        [TestCase(1f)]
        public void GradientMaskEndpointsSealEveryPixel(float coverage) {
            if (SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Run this test with batchmode graphics enabled.");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.riseon.scene/Runtime/Shaders/GradientMask.shader");
            Assert.That(shader.isSupported, Is.True);
            var material = new Material(shader);
            var output = new RenderTexture(48, 32, 0, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(48, 32, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try {
                output.Create(); material.SetColor("_Color", Color.black); material.SetFloat("_Coverage", coverage);
                foreach (var mode in new[] { 0, 1, 2 }) foreach (var aspect in new[] { 9f / 16, 16f / 9 }) foreach (var mask in new[] { Texture2D.blackTexture, Texture2D.whiteTexture }) {
                    material.SetFloat("_Mode", mode); material.SetFloat("_Aspect", aspect); material.SetTexture("_MaskTex", mask);
                    RenderTexture.active = output; GL.Clear(true, true, Color.blue);
                    Graphics.Blit(Texture2D.whiteTexture, output, material);
                    RenderTexture.active = output; readback.ReadPixels(new Rect(0, 0, 48, 32), 0, 0); readback.Apply();
                    foreach (var pixel in readback.GetPixels32()) {
                        Assert.That(pixel.r, Is.LessThanOrEqualTo(2));
                        Assert.That(pixel.b, coverage is 0 ? Is.GreaterThanOrEqualTo(253) : Is.LessThanOrEqualTo(2));
                    }
                }
            } finally {
                RenderTexture.active = previous; output.Release();
                UnityEngine.Object.DestroyImmediate(material); UnityEngine.Object.DestroyImmediate(output); UnityEngine.Object.DestroyImmediate(readback);
            }
        }
        [Test] public void WipeUsesAnAuthoredTextureMask() {
            if (SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Run the authored mask check with batchmode graphics enabled.");
            var root = new GameObject("Custom Wipe", typeof(RectTransform), typeof(CanvasGroup), typeof(UnityEngine.UI.Image), typeof(PresetSceneEffect));
            try {
                var effect = root.GetComponent<PresetSceneEffect>();
                var data = new SerializedObject(effect);
                data.FindProperty("preset").enumValueIndex = (int)ScenePreset.Wipe;
                data.FindProperty("maskShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.riseon.scene/Runtime/Shaders/GradientMask.shader");
                data.FindProperty("mask").objectReferenceValue = Texture2D.whiteTexture;
                data.ApplyModifiedPropertiesWithoutUndo();
                effect.Initialize(new SceneContext());
                var material = root.GetComponent<UnityEngine.UI.Image>().material;
                Assert.That(material.GetFloat("_Mode"), Is.EqualTo(2));
                Assert.That(material.GetTexture("_MaskTex"), Is.SameAs(Texture2D.whiteTexture));
                effect.Release();
            } finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        [Test] public void DisabledAndDeletedScenesLeaveNoMember() {
            var original = EditorBuildSettings.scenes;
            try {
                EditorBuildSettings.scenes = original.Select((scene, i) => new EditorBuildSettingsScene(scene.path, i is not 1)).ToArray(); SceneBuild.Generate();
                Assert.That(File.ReadAllText(SceneBuild.CodePath), Does.Not.Contain("SceneId Target"));
                Assert.Throws<InvalidOperationException>(() => SceneBuild.Entries(new[] { "Assets/SceneTests/Deleted.unity" }));
            } finally { EditorBuildSettings.scenes = original; SceneBuild.Generate(); }
        }
        [Test] public void SettingsPageOpeningIsReadOnly() {
            var before = AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith("Assets/")).OrderBy(path => path).ToArray();
            var provider = new SceneSettingsProvider(); Assert.That(provider.settingsPath, Is.EqualTo("Project/RiseOn/Scene"));
            var settings = SceneSettings.Current; Assume.That(AssetDatabase.Contains(settings), Is.False, "Needs a project without saved scene settings.");
            Assert.That(AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith("Assets/")).OrderBy(path => path), Is.EqualTo(before));
        }
        [Test] public void OverridePrecedenceIsDirectedAndUnloadUsesSource() {
            var settings = ScriptableObject.CreateInstance<SceneSettings>();
            var a = new SceneId("00000000000000000000000000000001"); var b = new SceneId("00000000000000000000000000000002");
            var target = new GameObject("Target effect").AddComponent<BootLoadingExit>(); var pair = new GameObject("Pair effect").AddComponent<BootLoadingExit>(); var request = new GameObject("Request effect").AddComponent<BootLoadingExit>();
            try {
                settings.overrides.Add(new SceneOverride { target = b, transition = target }); settings.overrides.Add(new SceneOverride { useSource = true, source = a, target = b, transition = pair });
                var context = new SceneContext { Source = a, Target = b };
                Assert.That(settings.Resolve(context, null).Item1, Is.SameAs(pair));
                Assert.That(settings.Resolve(context, new SceneOptions { Transition = request }).Item1, Is.SameAs(request));
                context.Source = b; context.Target = a; Assert.That(settings.Resolve(context, null).Item1, Is.Null);
                context.Operation = SceneOperation.Unload; Assert.That(settings.Resolve(context, null).Item1, Is.SameAs(target));
            } finally { UnityEngine.Object.DestroyImmediate(settings); UnityEngine.Object.DestroyImmediate(target.gameObject); UnityEngine.Object.DestroyImmediate(pair.gameObject); UnityEngine.Object.DestroyImmediate(request.gameObject); }
        }
        [Test] public void DefaultsAndOdinGatesMatchContract() {
            Assert.That(SceneSettings.Current.sortingOrder, Is.EqualTo(15000));
            foreach (var path in Directory.GetFiles("Packages/com.riseon.scene", "*.asmdef", SearchOption.AllDirectories)) {
                if (path.Contains("Requirements")) continue;
                Assert.That(File.ReadAllText(path), Does.Contain("ODIN_INSPECTOR_4_1"), path);
            }
        }
        [Test] public void ProfileInheritsGlobalUntilExplicitOverride() {
            var profile = ScriptableObject.CreateInstance<BuildProfile>();
            try {
                profile.overrideGlobalScenes = false;
                Assert.That(SceneBuild.ReadScenes(profile).Select(scene => scene.path), Is.EqualTo(EditorBuildSettings.scenes.Select(scene => scene.path)));
                profile.overrideGlobalScenes = true;
                profile.scenes = EditorBuildSettings.scenes.Take(1).ToArray();
                Assert.That(SceneBuild.ReadScenes(profile).Length, Is.EqualTo(1));
                profile.overrideGlobalScenes = false;
                Assert.That(SceneBuild.ReadScenes(profile).Length, Is.EqualTo(EditorBuildSettings.scenes.Length));
            } finally { UnityEngine.Object.DestroyImmediate(profile); }
        }
        [Test] public void EditingGlobalBuildListIsOneUndo() {
            var before = EditorBuildSettings.scenes.Select(scene => scene.path).ToArray();
            try {
                Undo.IncrementCurrentGroup(); new SceneSettingsProvider().SetScenes(EditorBuildSettings.scenes.Reverse().ToArray()); Undo.FlushUndoRecordObjects();
                Assert.That(EditorBuildSettings.scenes.Select(scene => scene.path), Is.EqualTo(before.Reverse()));
                Undo.PerformUndo(); Assert.That(EditorBuildSettings.scenes.Select(scene => scene.path), Is.EqualTo(before));
            } finally { EditorBuildSettings.scenes = before.Select(path => new EditorBuildSettingsScene(path, true)).ToArray(); SceneBuild.Generate(); }
        }
        [Test] public void BootPairDeclaresRealBootstrapperObjects() {
            Assert.That(SceneSdk.Boot.Load, Is.InstanceOf<RiseOn.Bootstrap.BootStep>());
            Assert.That(SceneSdk.Boot.Activate, Is.InstanceOf<RiseOn.Bootstrap.BootStep>());
            var load = SceneSdk.Boot.Load.CreateDefaults(); var activate = SceneSdk.Boot.Activate.CreateDefaults();
            load.Enabled = true;
            Assert.That(SceneSdk.Boot.Load.ValidateProfile(load, _ => activate), Has.Some.Contains("both"));
            activate.Enabled = true;
            Assert.That(SceneSdk.Boot.Load.ValidateProfile(load, _ => activate), Is.Empty);
            activate.Background = true;
            Assert.That(SceneSdk.Boot.Load.ValidateProfile(load, _ => activate), Has.Some.Contains("blocking"));
        }
        [Test] public void ValidationIssuesIdentifyTheirSettingsOwnerAndField() {
            var settings = SceneSettings.Current;
            var order = settings.sortingOrder;
            var boot = SceneBootSettings.Current;
            var destination = boot.destination;
            try {
                settings.sortingOrder = 32768;
                var orderIssue = SceneValidator.Issues().Single(issue => issue.Field is "sortingOrder");
                Assert.That(orderIssue.Owner, Is.SameAs(settings));
                boot.destination = default;
                var destinationIssue = SceneValidator.Issues(true).Single(issue => issue.Field is "destination");
                Assert.That(destinationIssue.Owner, Is.SameAs(boot));
            } finally { settings.sortingOrder = order; boot.destination = destination; }
        }
    }
}