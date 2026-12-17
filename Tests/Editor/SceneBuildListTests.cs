using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneBuildListTests {
        private BuildProfile originalProfile, first, second;
        private EditorBuildSettingsScene[] originalGlobal, global, own;
        private byte[] catalog;
        private const string FirstPath = "Assets/SceneTests/DiscardFirst.asset";
        private const string SecondPath = "Assets/SceneTests/DiscardSecond.asset";
        [SetUp] public void SetUp() {
            originalProfile = BuildProfile.GetActiveBuildProfile();
            originalGlobal = EditorBuildSettings.globalScenes;
            BuildProfile.SetActiveBuildProfile(null);
            global = originalGlobal.Select((scene, index) => new EditorBuildSettingsScene(scene.path, index is not 1)).ToArray();
            Assert.That(global.Length, Is.GreaterThanOrEqualTo(4));
            EditorBuildSettings.globalScenes = global;
            own = global.Take(2).Reverse().ToArray();
            first = CreateProfile(FirstPath, own); second = CreateProfile(SecondPath, global.Skip(1).Take(3).ToArray());
            catalog = File.ReadAllBytes(SceneBuild.CodePath);
        }
        [TearDown] public void TearDown() {
            BuildProfile.SetActiveBuildProfile(originalProfile); EditorBuildSettings.globalScenes = originalGlobal;
            AssetDatabase.DeleteAsset(FirstPath); AssetDatabase.DeleteAsset(SecondPath);
        }
        private static BuildProfile CreateProfile(string path, EditorBuildSettingsScene[] scenes) {
            var create = typeof(BuildProfile).GetMethod("CreateInstance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(BuildTarget), typeof(StandaloneBuildSubtarget) }, null);
            var profile = (BuildProfile)create.Invoke(null, new object[] { BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player });
            AssetDatabase.CreateAsset(profile, path); profile.overrideGlobalScenes = true; profile.scenes = scenes;
            return profile;
        }
        private static void AssertScenes(EditorBuildSettingsScene[] actual, EditorBuildSettingsScene[] expected) {
            Assert.That(actual.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(expected.Select(scene => (scene.path, scene.enabled))));
        }
        private void AssertDiscard(SceneSettingsProvider provider) {
            provider.ResolvePendingBuildList(false);
            Assert.That(provider.HasPendingBuildList, Is.False);
            AssertScenes(EditorBuildSettings.globalScenes, global); AssertScenes(first.scenes, own);
            Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(catalog));
        }
        [TestCase(true)] [TestCase(false)]
        public void DiscardRestoresDistinctListsAndOverrideMode(bool startWithOverride) {
            first.overrideGlobalScenes = startWithOverride; BuildProfile.SetActiveBuildProfile(first);
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetOverride(!startWithOverride);
            provider.SetScenes(global.Take(1).ToArray());
            Assert.That(provider.HasPendingBuildList, Is.True);
            AssertDiscard(provider);
            Assert.That(first.overrideGlobalScenes, Is.EqualTo(startWithOverride));
            Assert.That(BuildProfile.GetActiveBuildProfile(), Is.SameAs(first));
        }
        [Test] public void TogglingOverrideThenDiscardDoesNotCopyProfileIntoGlobal() {
            BuildProfile.SetActiveBuildProfile(first);
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetOverride(false);
            Assert.That(provider.HasPendingBuildList, Is.True);
            AssertDiscard(provider); Assert.That(first.overrideGlobalScenes, Is.True);
        }
        [Test] public void SwitchingFromGlobalBeforeEditingProfileCapturesThatProfile() {
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            BuildProfile.SetActiveBuildProfile(first);
            Assert.That(provider.HasPendingBuildList, Is.False);
            provider.SetScenes(global.Take(1).ToArray());
            Assert.That(provider.HasPendingBuildList, Is.True);
            AssertDiscard(provider); Assert.That(first.overrideGlobalScenes, Is.True);
        }
        [Test] public void DiscardRestoresEveryEditedOwnerAcrossProfileSwitches() {
            var secondScenes = second.scenes;
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetScenes(global.Take(1).ToArray());
            BuildProfile.SetActiveBuildProfile(first); provider.SetScenes(global.Skip(2).ToArray());
            BuildProfile.SetActiveBuildProfile(second); provider.SetOverride(false); provider.SetScenes(global.Reverse().ToArray());
            Assert.That(provider.HasPendingBuildList, Is.True);
            AssertDiscard(provider);
            AssertScenes(second.scenes, secondScenes); Assert.That(second.overrideGlobalScenes, Is.True);
            Assert.That(BuildProfile.GetActiveBuildProfile(), Is.SameAs(second));
            provider.ResolvePendingBuildList(false); Assert.That(provider.HasPendingBuildList, Is.False);
        }
        [Test] public void ReadingAnInheritingProfileUsesGlobalEvenWhenActiveProfileOverridesIt() {
            second.overrideGlobalScenes = false; BuildProfile.SetActiveBuildProfile(first);
            AssertScenes(SceneBuild.ReadScenes(second), global);
        }
        [Test] public void DirectProfileSelectionKeepsEachOwnerAndDiscardCheckpoint() {
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SelectProfile(first);
            Assert.That(BuildProfile.GetActiveBuildProfile(), Is.SameAs(first));
            AssertScenes(SceneBuild.Effective, own);
            provider.SetScenes(own.Take(1).ToArray());
            provider.SelectProfile(second);
            provider.SetOverride(false);
            AssertScenes(SceneBuild.Effective, global);
            provider.SelectProfile(null);
            Assert.That(BuildProfile.GetActiveBuildProfile(), Is.Null);
            AssertScenes(SceneBuild.Effective, global);
            AssertDiscard(provider);
            Assert.That(second.overrideGlobalScenes, Is.True);
        }
        [Test] public void PickerAndDropInsertionPreservesOrderFlagsAndUndoWithoutDuplicates() {
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetScenes(global.Take(2).ToArray());
            Undo.FlushUndoRecordObjects(); Undo.IncrementCurrentGroup();
            var added = AssetDatabase.LoadAssetAtPath<SceneAsset>(global[2].path);
            var last = AssetDatabase.LoadAssetAtPath<SceneAsset>(global[3].path);
            var listed = AssetDatabase.LoadAssetAtPath<SceneAsset>(global[0].path);
            Assert.That(provider.CanInsertScene(added), Is.True);
            Assert.That(provider.CanInsertScene(listed), Is.False);
            Assert.That(provider.CanInsertScene(first), Is.False);
            Assert.That(provider.InsertSceneAssets(1, new UnityEngine.Object[] { added, listed, null, added, first, last }), Is.True);
            Undo.FlushUndoRecordObjects();
            AssertScenes(SceneBuild.Effective, new[] { global[0], new EditorBuildSettingsScene(global[2].path, true), new EditorBuildSettingsScene(global[3].path, true), global[1] });
            Assert.That(provider.InsertSceneAssets(0, new UnityEngine.Object[] { added, listed, null }), Is.False);
            Undo.PerformUndo();
            AssertScenes(SceneBuild.Effective, global.Take(2).ToArray());
            AssertDiscard(provider);
        }
        [Test] public void EmptyListAcceptsInsertionWithoutTouchingCatalogAndClampsTheDropIndex() {
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetScenes(Array.Empty<EditorBuildSettingsScene>());
            Assert.That(provider.InsertSceneAssets(100, new[] { AssetDatabase.LoadAssetAtPath<SceneAsset>(global[1].path) }), Is.True);
            AssertScenes(SceneBuild.Effective, new[] { new EditorBuildSettingsScene(global[1].path, true) });
            Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(catalog));
            Assert.That(provider.HasPendingBuildList, Is.True);
            AssertDiscard(provider);
        }
        [Test] public void DiscardRemainsOneUndoForTheProfileListAndOverrideMode() {
            BuildProfile.SetActiveBuildProfile(first);
            var provider = new SceneSettingsProvider(); provider.OnActivate("", null);
            provider.SetOverride(false); provider.SetScenes(global.Take(1).ToArray());
            Undo.FlushUndoRecordObjects(); Undo.IncrementCurrentGroup();
            provider.ResolvePendingBuildList(false); Undo.FlushUndoRecordObjects();
            Assert.That(first.overrideGlobalScenes, Is.True);
            Undo.PerformUndo();
            Assert.That(first.overrideGlobalScenes, Is.False);
            AssertScenes(EditorBuildSettings.globalScenes, global.Take(1).ToArray());
        }
    }
}