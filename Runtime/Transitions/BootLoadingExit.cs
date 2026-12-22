using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Scene {
    public class BootLoadingExit : SceneTransition {
        [SerializeField] protected float seconds = .2f;
        private CanvasGroup loading;
        public override SceneTransitionKind Kind => SceneTransitionKind.Continuous;
        public override bool CanRestoreSource => true;
        public override void Initialize(SceneContext context) {
            loading = (context.SourceBinding as LoadingSceneBinding)?.Loading;
            if (loading == null || loading.gameObject.scene != context.SourceHandle.Scene) throw new InvalidOperationException("BootLoadingExit requires a LoadingSceneBinding with its loading CanvasGroup in the exact source scene.");
        }
        public override Task CoverAsync(SceneContext context, CancellationToken token) { token.ThrowIfCancellationRequested(); CheckAlive(); return Task.CompletedTask; }
        public override Task RevealAsync(SceneContext context, CancellationToken token) {
            return SceneClock.Animate(this, loading.alpha, 0, seconds, value => loading.alpha = value, token);
        }
        public override Task RestoreAsync(SceneContext context) {
            return SceneClock.Animate(this, loading.alpha, 1, seconds, value => loading.alpha = value, CancellationToken.None);
        }
    }
}