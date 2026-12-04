using System.Linq;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneReviewEditorTests {
        [Test] public void AuthoredCoverKeepsSerializedGraphAndShownRestAtOne() {
            var prefab = AssetDatabase.LoadAssetAtPath<TransitionSceneEffect>("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets/AuthoredCover.prefab");
            var effect = Object.Instantiate(prefab);
            try {
                var group = effect.GetComponent<CanvasGroup>();
                effect.Initialize(new SceneContext());
                Assert.That(group.alpha, Is.EqualTo(0).Within(.0001f));
                effect.Preview(.5f);
                Assert.That(group.alpha, Is.GreaterThan(0).And.LessThan(1));
                effect.Preview(1);
                Assert.That(group.alpha, Is.EqualTo(1).Within(.0001f));
                effect.Preview(0);
                Assert.That(group.alpha, Is.EqualTo(0).Within(.0001f));
                effect.Preview(1);
            } finally { Object.DestroyImmediate(effect.gameObject); }
        }
        [Test] public void SlideUsesOffsetAtZeroAndIdentityAtOneWithPublishedTransitions() {
            var canvas = new GameObject("Slide viewport", typeof(RectTransform));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1000, 600);
            var prefab = AssetDatabase.LoadAssetAtPath<PresetSceneEffect>("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets/Slide.prefab");
            var effect = Object.Instantiate(prefab, canvas.transform);
            try {
                var rect = (RectTransform)effect.transform;
                var rest = rect.anchoredPosition;
                effect.Initialize(new SceneContext());
                var hidden = rect.anchoredPosition;
                Assert.That(Vector2.Distance(hidden, rest), Is.GreaterThanOrEqualTo(999));
                effect.Coverage = .5f;
                Assert.That(Vector2.Distance(rect.anchoredPosition, rest), Is.GreaterThan(0).And.LessThan(Vector2.Distance(hidden, rest)));
                effect.Coverage = 1;
                Assert.That(Vector2.Distance(rect.anchoredPosition, rest), Is.LessThan(.001f));
                effect.Coverage = 0;
                Assert.That(Vector2.Distance(rect.anchoredPosition, hidden), Is.LessThan(.001f));
                effect.Coverage = 1;
            } finally { Object.DestroyImmediate(canvas); }
        }
        [Test] public void BootValidatorMustRejectLoadingSceneWithoutItsBuiltinBinding() {
            var settings = SceneBootSettings.Current;
            var oldLoading = settings.loading;
            var oldDestination = settings.destination;
            var oldExit = settings.loadingExit;
            var oldLoad = settings.load.Enabled;
            var oldActivate = settings.activate.Enabled;
            var commonLoad = RiseOn.Bootstrapper.SceneSdk.Boot.Load.Settings;
            var commonActivate = RiseOn.Bootstrapper.SceneSdk.Boot.Activate.Settings;
            var oldCommonLoad = commonLoad.Enabled;
            var oldCommonActivate = commonActivate.Enabled;
            try {
                commonLoad.Enabled = commonActivate.Enabled = false;
                settings.load.Enabled = settings.activate.Enabled = true;
                settings.loading = new SceneId(AssetDatabase.AssetPathToGUID("Assets/SceneTests/Source.unity"));
                settings.destination = new SceneId(AssetDatabase.AssetPathToGUID("Assets/SceneTests/Target.unity"));
                settings.loadingExit = AssetDatabase.LoadAssetAtPath<BootLoadingExit>("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets/BootLoadingExit.prefab");
                Assert.That(settings.loadingExit, Is.Not.Null);
                var errors = SceneValidator.Errors().ToArray();
                Assert.That(errors, Has.Some.Contains("LoadingSceneBinding"), "Build validation accepted BootLoadingExit with a source scene containing no binding. Actual errors: " + string.Join("; ", errors));
            } finally {
                settings.loading = oldLoading; settings.destination = oldDestination; settings.loadingExit = oldExit;
                settings.load.Enabled = oldLoad; settings.activate.Enabled = oldActivate;
                commonLoad.Enabled = oldCommonLoad; commonActivate.Enabled = oldCommonActivate;
            }
        }
        [Test] public void IndicatorWithItsDocumentedRequiredComponentsMustNotThrowDuringLayout() {
            var root = new GameObject("Custom indicator", typeof(CanvasGroup), typeof(SceneIndicator));
            try {
                var indicator = root.GetComponent<SceneIndicator>();
                var update = typeof(SceneIndicator).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.DoesNotThrow(() => update.Invoke(indicator, null), "Adding SceneIndicator to an ordinary GameObject must satisfy the transform requirement of its own layout code.");
            } finally { Object.DestroyImmediate(root); }
        }
        [TestCase("missing")]
        [TestCase("empty")]
        [TestCase("duplicate")]
        [TestCase("valid")]
        public void BootBindingValidationReadsSavedSceneWithoutChangingOpenScenes(string configuration) {
            const string path = "Assets/SceneTests/ReviewLoading.unity";
            if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path)) EditorSceneManager.OpenScene("Assets/SceneTests/Source.unity", OpenSceneMode.Single);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var settings = SceneBootSettings.Current;
            var oldLoading = settings.loading; var oldExit = settings.loadingExit;
            var oldLoad = settings.load.Enabled; var oldActivate = settings.activate.Enabled;
            try {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                if (configuration is not "missing") {
                    var root = new GameObject("Loading art", typeof(CanvasGroup), typeof(LoadingSceneBinding));
                    SceneManager.MoveGameObjectToScene(root, scene);
                    var data = new SerializedObject(root.GetComponent<LoadingSceneBinding>());
                    data.FindProperty("loading").objectReferenceValue = configuration is "empty" ? null : root.GetComponent<CanvasGroup>();
                    data.ApplyModifiedPropertiesWithoutUndo();
                    if (configuration is "duplicate") {
                        var duplicate = new GameObject("Second binding", typeof(LoadingSceneBinding));
                        SceneManager.MoveGameObjectToScene(duplicate, scene);
                    }
                }
                Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
                EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                settings.load.Enabled = settings.activate.Enabled = true;
                settings.loading = new SceneId(AssetDatabase.AssetPathToGUID(path));
                settings.loadingExit = AssetDatabase.LoadAssetAtPath<BootLoadingExit>("Packages/com.riseon.scene/Runtime/Transitions/Assets/Presets/BootLoadingExit.prefab");
                var bytes = File.ReadAllBytes(path);
                var before = EditorSceneManager.GetSceneManagerSetup().Select(item => (item.path, item.isLoaded, item.isActive)).ToArray();
                var dirty = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).isDirty).ToArray();
                var previews = EditorSceneManager.previewSceneCount;
                var issues = SceneValidator.Issues().Where(issue => issue.Field is "loadingBinding").ToArray();
                Assert.That(issues.Length, Is.EqualTo(configuration is "valid" ? 0 : 1));
                if (issues.Length > 0) {
                    Assert.That(AssetDatabase.GetAssetPath(issues[0].Owner), Is.EqualTo(path));
                    Assert.That(issues[0].Message, Does.Contain("LoadingSceneBinding"));
                    if (configuration is "empty") Assert.That(issues[0].Message, Does.Contain("Loading art").And.Contain("Loading"));
                }
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
                Assert.That(EditorSceneManager.GetSceneManagerSetup().Select(item => (item.path, item.isLoaded, item.isActive)), Is.EqualTo(before));
                Assert.That(Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).isDirty), Is.EqualTo(dirty));
                Assert.That(EditorSceneManager.previewSceneCount, Is.EqualTo(previews));
            } finally {
                settings.loading = oldLoading; settings.loadingExit = oldExit;
                settings.load.Enabled = oldLoad; settings.activate.Enabled = oldActivate;
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                AssetDatabase.DeleteAsset(path);
            }
        }
        [Test] public void IndicatorValidatorRejectsLegacyTransformAndAcceptsRectTransformPrefab() {
            const string path = "Assets/SceneTests/ReviewIndicator.prefab";
            var settings = SceneSettings.Current; var previous = settings.indicator;
            var root = new GameObject("Review indicator", typeof(SceneIndicator));
            try {
                Assert.That(root.transform, Is.InstanceOf<RectTransform>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
                settings.indicator = AssetDatabase.LoadAssetAtPath<SceneIndicator>(path);
                Assert.That(SceneValidator.Issues().Any(issue => issue.Owner == settings && issue.Field is "indicator"), Is.False);
                var yaml = File.ReadAllText(path).Replace("!u!224", "!u!4").Replace("RectTransform:", "Transform:");
                File.WriteAllText(path, yaml);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                settings.indicator = AssetDatabase.LoadAssetAtPath<SceneIndicator>(path);
                Assert.That(settings.indicator.transform, Is.Not.InstanceOf<RectTransform>());
                var issue = SceneValidator.Issues().Single(item => item.Owner == settings && item.Field is "indicator");
                Assert.That(issue.Message, Does.Contain("RectTransform"));
            } finally { settings.indicator = previous; Object.DestroyImmediate(root); AssetDatabase.DeleteAsset(path); }
        }

    }
}