using RiseOn.Bootstrapper;
using UnityEngine;

namespace RiseOn.Scene {
    internal sealed class SceneBootSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnSceneBootSettings";
        private static SceneBootSettings current;
        [SerializeField] internal SceneId loading;
        [SerializeField] internal SceneId destination;
        [SerializeField] internal SceneTransition loadingExit;
        internal static SceneBootSettings Current {
            get {
                if (current != null) return current;
                current = Resources.Load<SceneBootSettings>(ResourcePath);
                if (current == null) { current = CreateInstance<SceneBootSettings>(); current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }
        internal static void Clear() { current = null; }
    }
}