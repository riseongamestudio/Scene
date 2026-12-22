using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using RiseOn.Core;

namespace RiseOn.Scene {
    public static partial class SceneSdk {
        public static SceneHandle Current => SceneRuntime.Current;
        public static bool IsTransitioning => SceneRuntime.IsTransitioning;
        public static SceneSnapshot Snapshot => SceneRuntime.Snapshot;
        public static IDisposable Register(SceneHooks hooks) { return SceneRuntime.Register(hooks); }
        /// <summary>Replaces the current scene. Canceling before the change is committed throws OperationCanceledException; later the call completes.</summary>
        public static UniTask<Result<SceneHandle, SceneCode>> LoadAsync(SceneId target, SceneOptions options = null, CancellationToken token = default) {
            return Settle(SceneRuntime.Request(SceneOperation.Load, target, default, options, token), SceneOperation.Load, token);
        }
        public static UniTask<Result<SceneHandle, SceneCode>> ReloadAsync(SceneOptions options = null, CancellationToken token = default) {
            return Settle(SceneRuntime.Request(SceneOperation.Reload, default, default, options, token), SceneOperation.Reload, token);
        }
        public static UniTask<Result<SceneHandle, SceneCode>> LoadAdditiveAsync(SceneId target, SceneOptions options = null, CancellationToken token = default) {
            return Settle(SceneRuntime.Request(SceneOperation.LoadAdditive, target, default, options, token), SceneOperation.LoadAdditive, token);
        }
        public static UniTask<Result<SceneHandle, SceneCode>> UnloadAsync(SceneHandle handle, SceneOptions options = null, CancellationToken token = default) {
            return Settle(SceneRuntime.Request(SceneOperation.Unload, default, handle, options, token), SceneOperation.Unload, token);
        }
        private static async UniTask<Result<SceneHandle, SceneCode>> Settle(Task<SceneReport> request, SceneOperation operation, CancellationToken token) {
            var report = await request;
            if (report.Code is SceneCode.Canceled) token.ThrowIfCancellationRequested();
            return report.ToResult(operation);
        }
    }
}