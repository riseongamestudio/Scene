using System;
using System.Threading;
using RiseOn.Transition;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    public enum ScenePreset { Fade, Crossfade, Slide, Wipe, Iris, Dissolve }

    [RequireComponent(typeof(CanvasGroup), typeof(Image))]
    public class PresetSceneEffect : SceneTransition {
        [SerializeField] protected ScenePreset preset;
        [SerializeField] protected Color color = Color.black;
        [SerializeField] protected float exitSeconds = .3f;
        [SerializeField] protected float enterSeconds = .3f;
        [SerializeField] protected Vector2 direction = Vector2.right;
        [SerializeField] protected Shader maskShader;
        [SerializeField] protected Texture2D mask;
        [SerializeField] protected bool invertMask;
        [SerializeField] protected float featherPixels = 2;
        private static readonly int coverageId = Shader.PropertyToID("_Coverage");
        private static readonly int aspectId = Shader.PropertyToID("_Aspect");
        private CanvasGroup group;
        private Image image;
        private RawImage snapshot;
        private RenderTexture capture;
        private Material material;
        private global::RiseOn.Transition.Transition slide;
        private float coverage;
        public override SceneTransitionKind Kind => SceneTransitionKind.Cover;
        public override bool SupportsUnloadFirst => true;
        public override bool IsCovered => coverage is 1 && (preset is not ScenePreset.Crossfade || capture != null);
        internal ScenePreset Preset => preset;
        internal float ExitSeconds => exitSeconds;
        internal float EnterSeconds => enterSeconds;
        public float Coverage {
            get => coverage;
            set {
                coverage = Mathf.Clamp01(value);
                if (group == null) return;
                if (preset is ScenePreset.Fade) group.alpha = coverage;
                else if (preset is ScenePreset.Crossfade) { if (snapshot != null) snapshot.color = new Color(1, 1, 1, coverage); }
                else if (preset is ScenePreset.Slide) slide?.Apply(coverage);
                else material?.SetFloat(coverageId, coverage);
            }
        }
        protected virtual void Reset() { SetupEditor(); }
        [ContextMenu("Setup Editor")]
        public virtual void SetupEditor() { group = GetComponent<CanvasGroup>(); image = GetComponent<Image>(); image.color = color; image.raycastTarget = false; }
        public override void Initialize(SceneContext context) {
            if (preset is ScenePreset.Crossfade && SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("Crossfade requires a graphics device to capture the source scene.");
            SetupEditor();
            if (!float.IsFinite(exitSeconds) || !float.IsFinite(enterSeconds) || exitSeconds < 0 || enterSeconds < 0) throw new InvalidOperationException("Transition durations must be finite and nonnegative.");
            if (preset is not ScenePreset.Crossfade && color.a is not 1) throw new InvalidOperationException("A Cover preset requires an opaque color to seal the viewport.");
            if (!float.IsFinite(featherPixels) || featherPixels < 0) throw new InvalidOperationException("Mask feather must be finite and nonnegative.");
            if (preset is ScenePreset.Wipe or ScenePreset.Slide && (!float.IsFinite(direction.x) || !float.IsFinite(direction.y) || direction.sqrMagnitude <= 0)) throw new InvalidOperationException("Wipe and Slide require a finite nonzero direction.");
            group.alpha = 1;
            if (preset is ScenePreset.Crossfade) {
                image.enabled = false;
                var visual = new GameObject("Source snapshot", typeof(RectTransform), typeof(RawImage)); visual.transform.SetParent(transform, false); SceneHost.Fill((RectTransform)visual.transform);
                snapshot = visual.GetComponent<RawImage>(); snapshot.raycastTarget = false; snapshot.color = Color.clear;
            } else if (preset is ScenePreset.Slide) {
                slide = new global::RiseOn.Transition.Transition();
                var rect = (RectTransform)transform;
                var side = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
                    ? direction.x >= 0 ? RiseOn.Core.Direction.Right : RiseOn.Core.Direction.Left
                    : direction.y >= 0 ? RiseOn.Core.Direction.Up : RiseOn.Core.Direction.Down;
                slide.Add(rect).Add(value => value.anchoredPosition, new AdditionModifier<RectTransform, Vector2>(new OffsetSource(side)));
                slide.Link(this); slide.Apply(0);
            } else if (preset is ScenePreset.Wipe or ScenePreset.Iris or ScenePreset.Dissolve) {
                if (maskShader == null || !maskShader.isSupported) throw new InvalidOperationException("The selected mask shader is missing or unsupported.");
                if (preset is ScenePreset.Dissolve && mask == null) throw new InvalidOperationException("Dissolve requires a baked linear noise mask.");
                material = new Material(maskShader); image.material = material;
                material.SetFloat("_Mode", mask != null ? 2 : preset is ScenePreset.Wipe ? 0 : 1);
                material.SetFloat("_Invert", invertMask ? 1 : 0); material.SetVector("_Direction", direction.normalized);
                material.SetTexture("_MaskTex", mask); material.SetFloat("_FeatherPixels", featherPixels);
            }
            Coverage = 0;
        }
        protected virtual void LateUpdate() { SetAspect(Screen.width / (float)Mathf.Max(1, Screen.height)); }
        internal void SetAspect(float aspect) { if (material != null) material.SetFloat(aspectId, aspect); }
        public override async UniTask CoverAsync(SceneContext context, CancellationToken token) {
            if (preset is ScenePreset.Crossfade) {
                // Capture all Unity world/HUD overlays, excluding this transition's canvas. Native surfaces are outside Unity.
                var host = context.Host.GetComponent<SceneHost>();
                group.alpha = 0; host.Capture(true);
                try {
                    await SceneNative.frameBarrier(); token.ThrowIfCancellationRequested(); CheckAlive();
                    capture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "Scene source snapshot", useMipMap = false, autoGenerateMips = false, antiAliasing = 1 };
                    capture.Create(); ScreenCapture.CaptureScreenshotIntoRenderTexture(capture); snapshot.texture = capture;
                } finally { if (group != null) group.alpha = 1; if (host != null) host.Capture(false); }
                Coverage = 1;
            } else await SceneClock.Animate(this, Coverage, 1, exitSeconds, value => Coverage = value, token);
            CheckAlive(); Coverage = 1;
        }
        public override async UniTask RevealAsync(SceneContext context, CancellationToken token) {
            await SceneClock.Animate(this, Coverage, 0, enterSeconds, value => Coverage = value, token);
            CheckAlive(); Coverage = 0;
        }
        public override void Release() {
            if (capture != null) { capture.Release(); DestroyOwned(capture); capture = null; }
            if (material != null) { DestroyOwned(material); material = null; }
        }
        private static void DestroyOwned(UnityEngine.Object value) {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
        protected virtual void OnDestroy() { Release(); }
    }
}