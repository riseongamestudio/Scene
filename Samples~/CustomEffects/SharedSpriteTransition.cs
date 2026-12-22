using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene.Samples {
    public class SharedSpriteTransition : SceneTransition {
        private SharedSpriteBinding source;
        private Image proxy;
        public override SceneTransitionKind Kind => SceneTransitionKind.Continuous;
        public override bool CanRestoreSource => source != null && source.Content != null;
        public override void Initialize(SceneContext context) {
            source = context.SourceBinding as SharedSpriteBinding;
            if (source == null || source.Logo == null || source.Content == null) throw new InvalidOperationException("The source needs its typed SharedSpriteBinding.");
        }
        public override async UniTask CoverAsync(SceneContext context, CancellationToken token) {
            var root = new GameObject("Shared logo proxy", typeof(RectTransform), typeof(Image)); root.transform.SetParent(context.Host.transform, false);
            proxy = root.GetComponent<Image>(); proxy.sprite = source.Logo.sprite; proxy.color = source.Logo.color; proxy.preserveAspect = true; proxy.raycastTarget = false;
            Pose(source.Logo.rectTransform, context.Host, out var center, out var size);
            proxy.rectTransform.anchorMin = proxy.rectTransform.anchorMax = new Vector2(.5f, .5f); proxy.rectTransform.anchoredPosition = center; proxy.rectTransform.sizeDelta = size;
            source.Logo.enabled = false;
            await Animate(.15f, context, t => source.Content.alpha = 1 - t, token);
        }
        public override async UniTask RevealAsync(SceneContext context, CancellationToken token) {
            var destination = context.TargetBinding as SharedSpriteBinding;
            if (destination == null || destination.Content == null || destination.Logo == null || destination.Content.alpha is not 0 || destination.Logo.enabled || destination.Logo.sprite != proxy.sprite)
                throw new InvalidOperationException("Stage the destination content at alpha 0, disable its matching logo, and assign a SharedSpriteBinding using the same sprite.");
            Pose(destination.Logo.rectTransform, context.Host, out var center, out var size);
            var start = proxy.rectTransform.anchoredPosition; var startSize = proxy.rectTransform.sizeDelta;
            await Animate(.2f, context, t => {
                proxy.rectTransform.anchoredPosition = Vector2.Lerp(start, center, t); proxy.rectTransform.sizeDelta = Vector2.Lerp(startSize, size, t);
                destination.Content.alpha = t;
            }, token);
            destination.Logo.enabled = true; Destroy(proxy.gameObject); proxy = null;
        }
        public override async UniTask RestoreAsync(SceneContext context) {
            var from = source.Content.alpha;
            await Animate(.15f, context, t => source.Content.alpha = Mathf.Lerp(from, 1, t), CancellationToken.None);
            source.Logo.enabled = true; Release();
        }
        public override void Release() { if (proxy != null) { Destroy(proxy.gameObject); proxy = null; } }
        private async UniTask Animate(float seconds, SceneContext context, Action<float> apply, CancellationToken token) {
            for (var elapsed = 0f; elapsed < seconds;) {
                token.ThrowIfCancellationRequested(); CheckAlive();
                if (!context.IsPaused) elapsed += Time.unscaledDeltaTime;
                apply(Mathf.Clamp01(elapsed / seconds)); await Awaitable.NextFrameAsync(token);
            }
            CheckAlive(); apply(1);
        }
        private static void Pose(RectTransform visual, Canvas host, out Vector2 center, out Vector2 size) {
            var canvas = visual.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode is RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4]; visual.GetWorldCorners(corners);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)host.transform, RectTransformUtility.WorldToScreenPoint(camera, corners[0]), null, out var minimum);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)host.transform, RectTransformUtility.WorldToScreenPoint(camera, corners[2]), null, out var maximum);
            center = (minimum + maximum) * .5f; size = maximum - minimum;
        }
    }
}