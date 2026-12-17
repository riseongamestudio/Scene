using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor.Tests {
    public sealed class SceneSettingsLayoutTests {
        private bool initialOverrideFold;
        [SetUp] public void CaptureFold() { initialOverrideFold = SessionState.GetBool("RiseOn.Scene.Overrides", false); }
        [TearDown] public void RestoreFold() { SessionState.SetBool("RiseOn.Scene.Overrides", initialOverrideFold); }
        [TestCase(160, 11)] [TestCase(240, 14)] [TestCase(480, 18)]
        public void FirstButtonFitsMeasuredFontWithoutOverlappingTheSceneField(float width, int fontSize) {
            var style = new GUIStyle { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), fontSize = fontSize, padding = new RectOffset(6, 6, 2, 2) };
            Assert.That(style.font, Is.Not.Null);
            var line = new Rect(7, 3, width, 22);
            var row = SceneSettingsProvider.BuildSceneRowRects(line, style);
            Assert.That(row.First.width, Is.GreaterThanOrEqualTo(style.CalcSize(new GUIContent("First")).x));
            Assert.That(row.Asset.width, Is.GreaterThan(0));
            Assert.That(row.Enabled.xMax, Is.LessThan(row.Asset.xMin));
            Assert.That(row.Asset.xMax, Is.LessThan(row.First.xMin));
            Assert.That(row.First.xMax, Is.EqualTo(line.xMax));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void FirstEnablesOnlyTheChosenSceneAndPreservesTheOtherRows(int index) {
            var scenes = new[] { new EditorBuildSettingsScene("Assets/A.unity", false), new EditorBuildSettingsScene("Assets/B.unity", true), new EditorBuildSettingsScene("Assets/C.unity", false) };
            var before = scenes.Select(scene => (scene.path, scene.enabled)).ToArray();
            var result = SceneSettingsProvider.FirstScene(scenes, index);
            Assert.That(result[0].path, Is.EqualTo(scenes[index].path));
            Assert.That(result[0].enabled, Is.True);
            Assert.That(result.Skip(1).Select(scene => (scene.path, scene.enabled)), Is.EqualTo(before.Where((scene, at) => at != index)));
            Assert.That(scenes.Select(scene => (scene.path, scene.enabled)), Is.EqualTo(before), "Computing First must not mutate the source rows.");
        }
        [Test]
        public void DuplicateCopiesAllOverrideValuesAndRetainsTheEffectReference() {
            var settings = ScriptableObject.CreateInstance<SceneSettings>();
            var effectObject = new GameObject("Scene override regression");
            try {
                var original = new SceneOverride {
                    useSource = true,
                    source = new SceneId("11111111111111111111111111111111"),
                    target = new SceneId("22222222222222222222222222222222"),
                    transition = effectObject.AddComponent<PresetSceneEffect>(),
                    memoryPolicy = SceneMemoryPolicy.UnloadThenLoad
                };
                settings.overrides.Add(original);
                var copy = SceneSettingsProvider.DuplicateOverride(settings, 0);
                Assert.That(settings.overrides, Has.Count.EqualTo(2));
                Assert.That(settings.overrides[1], Is.SameAs(copy));
                Assert.That(copy, Is.Not.SameAs(original));
                Assert.That(copy.useSource, Is.EqualTo(original.useSource));
                Assert.That(copy.source, Is.EqualTo(original.source));
                Assert.That(copy.target, Is.EqualTo(original.target));
                Assert.That(copy.transition, Is.SameAs(original.transition));
                Assert.That(copy.memoryPolicy, Is.EqualTo(original.memoryPolicy));
                copy.useSource = false;
                Assert.That(original.useSource, Is.True, "Duplicating must not alias the mutable item.");
            } finally { Undo.ClearUndo(settings); Object.DestroyImmediate(settings); Object.DestroyImmediate(effectObject); }
        }
        [Test]
        public void ReorderKeepsEveryItemAndItsReferenceAndRemoveOnlyRemovesChosenItem() {
            var settings = ScriptableObject.CreateInstance<SceneSettings>();
            try {
                var first = SceneSettingsProvider.AddOverride(settings);
                var second = SceneSettingsProvider.AddOverride(settings);
                var third = SceneSettingsProvider.AddOverride(settings);
                SceneSettingsProvider.MoveOverride(settings, 0, 2);
                Assert.That(settings.overrides, Is.EqualTo(new[] { second, third, first }));
                SceneSettingsProvider.MoveOverride(settings, 2, 0);
                Assert.That(settings.overrides, Is.EqualTo(new[] { first, second, third }));
                SceneSettingsProvider.RemoveOverride(settings, 1);
                Assert.That(settings.overrides, Is.EqualTo(new[] { first, third }));
            } finally { Undo.ClearUndo(settings); Object.DestroyImmediate(settings); }
        }
        [Test]
        public void AddToEmptyAndDuplicateAreUndoableAndOpenTheList() {
            var settings = ScriptableObject.CreateInstance<SceneSettings>();
            var fold = SessionState.GetBool("RiseOn.Scene.Overrides", false);
            try {
                SessionState.SetBool("RiseOn.Scene.Overrides", false);
                Undo.IncrementCurrentGroup();
                SceneSettingsProvider.AddOverride(settings);
                Undo.FlushUndoRecordObjects();
                Assert.That(settings.overrides, Has.Count.EqualTo(1));
                Assert.That(SessionState.GetBool("RiseOn.Scene.Overrides", false), Is.True);
                Undo.PerformUndo();
                Assert.That(settings.overrides, Is.Empty);
                Undo.PerformRedo();
                Assert.That(settings.overrides, Has.Count.EqualTo(1));
                Undo.IncrementCurrentGroup();
                SceneSettingsProvider.DuplicateOverride(settings, 0);
                Undo.FlushUndoRecordObjects();
                Assert.That(settings.overrides, Has.Count.EqualTo(2));
                Undo.PerformUndo();
                Assert.That(settings.overrides, Has.Count.EqualTo(1));
            } finally {
                Undo.ClearUndo(settings); Object.DestroyImmediate(settings);
                SessionState.SetBool("RiseOn.Scene.Overrides", fold);
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void ReorderAndRemoveUndoRestoreTheSerializedOverrideList(bool remove) {
            var settings = ScriptableObject.CreateInstance<SceneSettings>();
            try {
                settings.overrides.Add(new SceneOverride { target = new SceneId("11111111111111111111111111111111") });
                settings.overrides.Add(new SceneOverride { target = new SceneId("22222222222222222222222222222222"), useSource = true });
                var before = JsonUtility.ToJson(settings);
                Undo.IncrementCurrentGroup();
                if (remove) SceneSettingsProvider.RemoveOverride(settings, 0);
                else SceneSettingsProvider.MoveOverride(settings, 0, 1);
                Undo.FlushUndoRecordObjects();
                Assert.That(JsonUtility.ToJson(settings), Is.Not.EqualTo(before));
                Undo.PerformUndo();
                Assert.That(JsonUtility.ToJson(settings), Is.EqualTo(before));
            } finally { Undo.ClearUndo(settings); Object.DestroyImmediate(settings); }
        }
    }
}