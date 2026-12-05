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
        [Test] public void DefaultStatusChangesThemeWithoutChangingContentOrCover() {
            var parent = new GameObject("Status test");
            var indicator = SceneIndicator.Create(parent.transform);
            try {
                var label = indicator.GetComponentInChildren<Text>();
                var surface = indicator.GetComponentInChildren<Image>();
                indicator.Render(SceneRuntime.Snapshot); var text = label.text;
                indicator.ApplyTheme(false);
                Assert.That(label.color, Is.EqualTo(Color.black)); Assert.That(surface.color.r, Is.GreaterThan(.9f));
                indicator.ApplyTheme(true);
                Assert.That(label.color, Is.EqualTo(Color.white)); Assert.That(surface.color.r, Is.LessThan(.2f));
                Assert.That(label.text, Is.EqualTo(text));
                indicator.Render(SceneRuntime.Snapshot);
                Assert.That(label.color, Is.EqualTo(SceneTheme.IsDark ? Color.white : Color.black));
                Assert.That(SceneTheme.IsDark, Is.EqualTo(UnityEditor.EditorGUIUtility.isProSkin));
                Assert.That(indicator.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget), Is.True);
            } finally { Object.DestroyImmediate(parent); }
        }
        [TestCase(RuntimePlatform.OSXPlayer)] [TestCase(RuntimePlatform.LinuxPlayer)] [TestCase(RuntimePlatform.WebGLPlayer)] [TestCase((RuntimePlatform)(-1))]
        public void UnsupportedThemePlatformThrowsInsteadOfInventingLight(RuntimePlatform platform) {
            var error = Assert.Throws<System.ArgumentOutOfRangeException>(() => SceneTheme.Read(platform));
            Assert.That(error.Message, Does.Contain("Status View Prefab"));
        }
        [Test] public void CustomStatusKeepsItsArt() {
            var root = new GameObject("Custom status", typeof(SceneIndicator));
            var child = new GameObject("Custom label", typeof(RectTransform), typeof(Text)); child.transform.SetParent(root.transform, false);
            var data = new UnityEditor.SerializedObject(root.GetComponent<SceneIndicator>());
            data.FindProperty("label").objectReferenceValue = child.GetComponent<Text>(); data.ApplyModifiedPropertiesWithoutUndo();
            try {
                var label = child.GetComponent<Text>(); label.color = Color.magenta;
                root.GetComponent<SceneIndicator>().ApplyTheme(false);
                root.GetComponent<SceneIndicator>().Render(SceneRuntime.Snapshot);
                Assert.That(label.color, Is.EqualTo(Color.magenta));
            } finally { Object.DestroyImmediate(root); }
        }
    }
}