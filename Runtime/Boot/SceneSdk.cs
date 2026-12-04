using System;
using System.Threading;
using System.Threading.Tasks;

namespace RiseOn.Scene {
    public static partial class SceneSdk {
        public static SceneHandle Current => SceneRuntime.Current;
        public static bool IsTransitioning => SceneRuntime.IsTransitioning;
        public static SceneSnapshot Snapshot => SceneRuntime.Snapshot;
        public static IDisposable Register(SceneHooks hooks) { return SceneRuntime.Register(hooks); }
        public static Task<SceneResult> Load(SceneId target, SceneOptions options = null, CancellationToken token = default) {
            return SceneRuntime.Request(SceneOperation.Load, target, default, options, token);
        }
        public static Task<SceneResult> Reload(SceneOptions options = null, CancellationToken token = default) {
            return SceneRuntime.Request(SceneOperation.Reload, default, default, options, token);
        }
        public static Task<SceneResult> LoadAdditive(SceneId target, SceneOptions options = null, CancellationToken token = default) {
            return SceneRuntime.Request(SceneOperation.LoadAdditive, target, default, options, token);
        }
        public static Task<SceneResult> Unload(SceneHandle handle, SceneOptions options = null, CancellationToken token = default) {
            return SceneRuntime.Request(SceneOperation.Unload, default, handle, options, token);
        }
    }
}