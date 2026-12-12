using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using NativeScene = UnityEngine.SceneManagement.Scene;

namespace RiseOn.Scene {
    internal sealed class SceneNativeLoad : IDisposable {
        private readonly string path;
        private readonly SceneId id;
        internal readonly AsyncOperation operation;
        internal SceneHandle Handle { get; private set; }
        internal SceneNativeLoad(SceneId id) {
            this.id = id; path = SceneCatalog.Path(id);
            SceneManager.sceneLoaded += Loaded;
            try {
                operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive) ?? throw new InvalidOperationException("Unity did not create a scene load.");
                operation.allowSceneActivation = false;
            } catch { Dispose(); throw; }
        }
        private void Loaded(NativeScene scene, LoadSceneMode mode) {
            if (scene.path == path && mode is LoadSceneMode.Additive) {
                Handle = new SceneHandle(scene, id);
                SceneManager.sceneLoaded -= Loaded;
            }
        }
        internal async Task Activate() {
            operation.allowSceneActivation = true;
            while (!operation.isDone) await Awaitable.NextFrameAsync();
            if (!Handle.IsLoaded) throw new InvalidOperationException("The native scene load completed without its exact scene instance.");
        }
        public void Dispose() { SceneManager.sceneLoaded -= Loaded; }
    }

    internal static class SceneNative {
        internal static SceneHandle[] Actual() {
            var scenes = new SceneHandle[SceneManager.sceneCount];
            for (var i = 0; i < scenes.Length; i++) {
                var scene = SceneManager.GetSceneAt(i);
                scenes[i] = new SceneHandle(scene, SceneCatalog.Identify(scene.path));
            }
            return scenes;
        }
        internal static async Task Unload(SceneHandle handle) {
            if (!handle.IsLoaded) throw new InvalidOperationException("The requested scene instance is no longer loaded.");
            var operation = SceneManager.UnloadSceneAsync(handle.Scene) ?? throw new InvalidOperationException("Unity rejected the scene unload.");
            while (!operation.isDone) await Awaitable.NextFrameAsync();
            if (handle.IsLoaded) throw new InvalidOperationException("Native unload completed but the exact source still exists.");
        }
        internal static SceneVisualBinding Binding(SceneHandle handle) {
            if (!handle.IsLoaded) return null;
            SceneVisualBinding result = null;
            foreach (var root in handle.Scene.GetRootGameObjects()) {
                foreach (var binding in root.GetComponentsInChildren<SceneVisualBinding>(true)) {
                    if (result != null) throw new InvalidOperationException("Keep one scene visual binding in each scene instance.");
                    result = binding;
                }
            }
            return result;
        }
        internal static Func<Task> frameBarrier = RenderBarrier;
        internal static void ResetFrameBarrier() { frameBarrier = RenderBarrier; }
        private static async Task RenderBarrier() {
            await Awaitable.NextFrameAsync();
            // Batch mode never reaches an end of frame, so the next frame closes the rendered one.
            if (Application.isBatchMode) await Awaitable.NextFrameAsync();
            else await Awaitable.EndOfFrameAsync();
        }
    }
}