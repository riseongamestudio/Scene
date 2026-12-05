using System.Linq;
using NUnit.Framework;
using RiseOn.Bootstrapper;
using UnityEditor;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneOwnershipTests {
        [Test] public void BothNamespacesExposeOneSceneFacadeAndOneBootPair() {
            Assert.That(typeof(SceneSdk).FullName, Is.EqualTo("RiseOn.Scene.SceneSdk"));
            var steps = BootCatalogPlan();
            Assert.That(steps.Count(type => type == typeof(SceneSdk.Boot.LoadStep)), Is.EqualTo(1));
            Assert.That(steps.Count(type => type == typeof(SceneSdk.Boot.ActivateStep)), Is.EqualTo(1));
            Assert.That(steps.Any(type => type.Assembly.GetName().Name.StartsWith("RiseOn.Bootstrapper") && (type.Name is "LoadStep" or "ActivateStep")), Is.False);
        }
        private static System.Type[] BootCatalogPlan() {
            var entries = (System.Collections.IDictionary)typeof(BootCatalog).GetField("editor", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            return entries.Values.Cast<object>().Select(entry => ((System.Func<BootStep>)entry.GetType().GetField("factory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(entry))().GetType()).ToArray();
        }
        [Test] public void SceneSettingsCreationUsesCanonicalPathAndKeepsIdentity() {
            const string path = "Assets/RiseOn/Scene/Resources/RiseOnSceneSettings.asset";
            var existed = System.IO.File.Exists(path);
            try {
                SceneSettingsProvider.SaveSettings(SceneSettings.Current, SceneSettings.ResourcePath);
                var guid = AssetDatabase.AssetPathToGUID(path);
                Assert.That(guid, Is.Not.Empty);
                SceneSettingsProvider.SaveSettings(SceneSettings.Current, SceneSettings.ResourcePath);
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
            } finally { if (!existed) AssetDatabase.DeleteAsset(path); }
        }
        [Test] public void ApplyPendingBuildListWritesTheCatalogAndClearsPendingState() {
            var original = SceneBuild.Effective;
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            try {
                provider.SetScenes(original.Reverse().ToArray());
                Assert.That(provider.HasPendingBuildList, Is.True);
                provider.ResolvePendingBuildList(true);
                Assert.That(provider.HasPendingBuildList, Is.False);
                Assert.DoesNotThrow(() => SceneBuild.Validate(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()));
            } finally { provider.SetScenes(original); SceneBuild.Generate(); }
        }
        [Test] public void DiscardPendingBuildListRestoresEntryListWithoutGenerating() {
            var original = SceneBuild.Effective;
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            var code = System.IO.File.ReadAllBytes(SceneBuild.CodePath);
            try {
                provider.SetScenes(original.Reverse().ToArray());
                Assert.That(provider.HasPendingBuildList, Is.True);
                provider.ResolvePendingBuildList(false);
                Assert.That(provider.HasPendingBuildList, Is.False);
                Assert.That(SceneBuild.Effective.Select(scene => scene.path), Is.EqualTo(original.Select(scene => scene.path)));
                Assert.That(System.IO.File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
            } finally { provider.SetScenes(original); }
        }
    }
}