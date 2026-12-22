using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Scene.Samples {
    [RequireComponent(typeof(CanvasGroup))]
    public class CustomFade : SceneTransition {
        [SerializeField] protected CanvasGroup cover;
        private float alpha;
        public override SceneTransitionKind Kind => SceneTransitionKind.Cover;
        public override bool SupportsUnloadFirst => true;
        public override bool IsCovered => alpha is 1 && cover != null && cover.alpha is 1;
        public override void Initialize(SceneContext context) {
            if (cover == null) throw new InvalidOperationException("Assign a full-viewport opaque cover CanvasGroup.");
            cover.alpha = alpha = 0;
        }
        public override UniTask CoverAsync(SceneContext context, CancellationToken token) { return Fade(1, .15f, context, token); }
        public override UniTask RevealAsync(SceneContext context, CancellationToken token) { return Fade(0, .2f, context, token); }
        private async UniTask Fade(float target, float seconds, SceneContext context, CancellationToken token) {
            var from = alpha;
            for (var elapsed = 0f; elapsed < seconds;) {
                token.ThrowIfCancellationRequested(); CheckAlive();
                if (!context.IsPaused) elapsed += Time.unscaledDeltaTime;
                alpha = Mathf.Lerp(from, target, Mathf.Clamp01(elapsed / seconds)); cover.alpha = alpha;
                await Awaitable.NextFrameAsync(token);
            }
            CheckAlive(); cover.alpha = alpha = target;
        }
        protected virtual void Reset() { cover = GetComponent<CanvasGroup>(); }
    }
}