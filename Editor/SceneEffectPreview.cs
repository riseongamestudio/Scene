using System;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene.Editor {
    internal sealed class SceneEffectPreview : IDisposable {
        private PreviewRenderUtility renderer;
        private SceneTransition source, effect;
        private GameObject root;
        private float value, aspect = 9f / 16;
        private int direction;
        private double tick;
        private string error;
        internal void Draw(SceneTransition prefab) {
            if (source != prefab || renderer == null) {
                Dispose(); source = prefab; error = null;
                try { Create(prefab); }
                catch (Exception exception) { error = exception.Message; }
            }
            ChoiceFieldUtility.Value(new GUIContent("Aspect"), new (string, float)[] { ("9:16", 9f / 16), ("16:9", 16f / 9), ("1:1", 1) }, aspect, picked => aspect = picked);
            if (error != null) { EditorGUILayout.HelpBox(error, MessageType.Info); return; }
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button("Cover → hold")) { direction = 1; tick = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("Reveal")) { direction = -1; tick = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("Restore")) { direction = 0; value = 0; Apply(); }
            }
            EditorGUI.BeginChangeCheck(); value = EditorGUILayout.Slider("Coverage", value, 0, 1);
            if (EditorGUI.EndChangeCheck()) { direction = 0; Apply(); }
            var rect = GUILayoutUtility.GetAspectRect(aspect, GUILayout.MaxHeight(300));
            if (Event.current.type is EventType.Repaint && renderer != null) {
                var canvas = root.GetComponent<RectTransform>(); canvas.sizeDelta = new Vector2(1920 * aspect, 1920);
                if (effect is PresetSceneEffect preset) preset.SetAspect(aspect);
                renderer.camera.orthographicSize = 960; renderer.camera.aspect = aspect;
                renderer.BeginPreview(rect, GUIStyle.none); renderer.Render(); GUI.DrawTexture(rect, renderer.EndPreview(), ScaleMode.StretchToFill);
            }
            if (direction is not 0) RepaintUtility.Request();
        }
        private void Create(SceneTransition prefab) {
            if (prefab != null && prefab is not (PresetSceneEffect or TransitionSceneEffect)) throw new NotSupportedException("Binding-based effects are previewed in their authored source/destination scenes in Play mode.");
            if (prefab is PresetSceneEffect preset && preset.Preset is ScenePreset.Crossfade) throw new NotSupportedException("Crossfade captures the actual Player framebuffer. Preview it in Play mode with a source scene.");
            renderer = new PreviewRenderUtility(); renderer.camera.orthographic = true; renderer.camera.transform.position = new Vector3(0, 0, -10);
            renderer.camera.clearFlags = CameraClearFlags.SolidColor; renderer.camera.backgroundColor = new Color(.12f, .35f, .6f);
            root = new GameObject("Scene preview", typeof(RectTransform), typeof(Canvas)); root.hideFlags = HideFlags.HideAndDontSave;
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = renderer.camera;
            renderer.AddSingleGO(root);
            if (prefab != null) effect = UnityEngine.Object.Instantiate(prefab, root.transform);
            else {
                var visual = new GameObject("Fade", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(PresetSceneEffect)); visual.transform.SetParent(root.transform, false); SceneHost.Fill((RectTransform)visual.transform);
                effect = visual.GetComponent<PresetSceneEffect>();
            }
            effect.Initialize(new SceneContext { Host = canvas }); Apply();
            tick = EditorApplication.timeSinceStartup; EditorApplication.update += Update;
        }
        private void Update() {
            var now = EditorApplication.timeSinceStartup;
            if (direction is not 0) {
                var seconds = effect is PresetSceneEffect preset ? direction > 0 ? preset.ExitSeconds : preset.EnterSeconds : direction > 0 ? .15f : .2f;
                value = Mathf.Clamp01(value + direction * (float)(now - tick) / Mathf.Max(.001f, seconds)); Apply();
                if (value is 0 or 1) direction = 0;
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            tick = now;
        }
        private void Apply() {
            if (effect is PresetSceneEffect preset) preset.Coverage = value;
            else if (effect is TransitionSceneEffect authored) authored.Preview(value);
        }
        public void Dispose() {
            EditorApplication.update -= Update; direction = 0;
            if (effect != null) { if (effect is TransitionSceneEffect authored) authored.Preview(1); effect.Release(); }
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            renderer?.Cleanup(); renderer = null; effect = null; root = null;
        }
    }
}