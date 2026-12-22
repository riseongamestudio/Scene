using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Scene {
    [Serializable]
    internal sealed class SceneOverride {
        [SerializeField] internal bool useSource;
        [SerializeField] internal SceneId source;
        [SerializeField] internal SceneId target;
        [SerializeField] internal SceneTransition transition;
        [SerializeField] internal SceneMemoryPolicy memoryPolicy;
    }

    internal sealed class SceneSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnSceneSettings";
        private static SceneSettings current;
        [SerializeField] internal int sortingOrder = 15000;
        [SerializeField] internal SceneTransition customEffectView;
        [SerializeField] internal SceneIndicator customStatusView;
        [SerializeField] internal List<SceneOverride> overrides = new();
        internal static SceneSettings Current {
            get {
                if (current != null) return current;
                current = Resources.Load<SceneSettings>(ResourcePath);
                if (current == null) { current = CreateInstance<SceneSettings>(); current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }
        internal static void Clear() {
            if (current != null && !Application.isEditor && (current.hideFlags & HideFlags.DontSave) is not 0) Destroy(current);
            current = null;
        }
        internal (SceneTransition, SceneMemoryPolicy) Resolve(SceneContext context, SceneOptions options) {
            SceneOverride chosen = null;
            var target = context.Operation is SceneOperation.Unload ? context.Source : context.Target;
            foreach (var item in overrides) {
                if (item.target != target) continue;
                if (context.Operation is not SceneOperation.Unload && item.useSource && item.source == context.Source) { chosen = item; break; }
                if (!item.useSource) chosen = item;
            }
            return (options?.Transition != null ? options.Transition : chosen?.transition != null ? chosen.transition : customEffectView,
                options?.MemoryPolicy ?? chosen?.memoryPolicy ?? SceneMemoryPolicy.LoadThenUnload);
        }
    }
}