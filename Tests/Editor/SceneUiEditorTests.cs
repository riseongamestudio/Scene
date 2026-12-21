using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene.Editor.Tests {
    public sealed class SceneUiEditorTests {
        [TestCase(-32768, true)] [TestCase(0, true)] [TestCase(9999, true)]
        [TestCase(15000, true)] [TestCase(32767, true)] [TestCase(-32769, false)] [TestCase(32768, false)]
        public void CoverOrderUsesCanvasLimits(int order, bool valid) {
            var settings = SceneSettings.Current; var previous = settings.sortingOrder;
            try {
                settings.sortingOrder = order;
                Assert.That(SceneValidator.Issues().Any(issue => issue.Field is "sortingOrder"), Is.EqualTo(!valid));
            } finally { settings.sortingOrder = previous; }
        }
        [Test] public void DefaultStatusContainsOnlyProgressSpinnerAndPercentage() {
            var parent = new GameObject("Status test", typeof(RectTransform));
            var indicator = SceneIndicator.Create(parent.transform);
            try {
                var label = indicator.GetComponentInChildren<Text>();
                var bar = indicator.GetComponentInChildren<SceneProgressBar>();
                var spinner = indicator.GetComponentInChildren<SceneSpinner>();
                Assert.That(label.transform.parent, Is.EqualTo(bar.transform));
                Assert.That(spinner.transform.parent, Is.EqualTo(bar.transform));
                var graphics = indicator.GetComponentsInChildren<Graphic>();
                Assert.That(graphics.Length, Is.EqualTo(3));
                Assert.That(graphics.All(graphic => !graphic.raycastTarget), Is.True);
                var context = new SceneContext { Phase = ScenePhase.PreparingScene, NativePrepareProgress = .68f };
                indicator.Render(new SceneSnapshot(1, context, null));
                Assert.That(label.text, Is.EqualTo("68%"));
                context.Phase = ScenePhase.Activating;
                context.NativePrepareProgress = 1;
                indicator.Render(new SceneSnapshot(2, context, null));
                Assert.That(label.text, Is.EqualTo("100%"));
            } finally { Object.DestroyImmediate(parent); }
        }
        [Test] public void ProgressDoesNotRestartBetweenResourceAndNativePreparation() {
            var parent = new GameObject("Status test", typeof(RectTransform));
            var indicator = SceneIndicator.Create(parent.transform);
            try {
                var label = indicator.GetComponentInChildren<Text>();
                var context = new SceneContext { Phase = ScenePhase.PreparingResources, ResourceProgress = .8f };
                indicator.Render(new SceneSnapshot(1, context, null));
                Assert.That(label.text, Is.EqualTo("40%"));
                context.ResourceProgress = 1;
                context.Phase = ScenePhase.PreparingScene;
                indicator.Render(new SceneSnapshot(2, context, null));
                Assert.That(label.text, Is.EqualTo("50%"));
                context.NativePrepareProgress = .5f;
                indicator.Render(new SceneSnapshot(3, context, null));
                Assert.That(label.text, Is.EqualTo("75%"));
            } finally { Object.DestroyImmediate(parent); }
        }
        [Test] public void CustomStatusKeepsItsArt() {
            var root = new GameObject("Custom status", typeof(SceneIndicator));
            var child = new GameObject("Custom label", typeof(RectTransform), typeof(Text)); child.transform.SetParent(root.transform, false);
            var data = new UnityEditor.SerializedObject(root.GetComponent<SceneIndicator>());
            data.FindProperty("label").objectReferenceValue = child.GetComponent<Text>(); data.ApplyModifiedPropertiesWithoutUndo();
            try {
                var label = child.GetComponent<Text>(); label.color = Color.magenta;
                root.GetComponent<SceneIndicator>().Render(SceneRuntime.Snapshot);
                Assert.That(label.color, Is.EqualTo(Color.magenta));
                Assert.That(root.GetComponentInChildren<SceneSpinner>(), Is.Null);
            } finally { Object.DestroyImmediate(root); }
        }
    }
}