using RiseOn.Bootstrapper;
using UnityEngine;

namespace RiseOn.Scene {
    internal sealed class SceneBootSettings : ScriptableObject {
        internal const string ResourcePath = "RiseOnSceneBootSettings";
        private static SceneBootSettings current;
        [SerializeField] internal SceneId loading;
        [SerializeField] internal SceneId destination;
        [SerializeField] internal SceneTransition loadingExit;
        [SerializeField] internal BootStepSettings load = Load();
        [SerializeField] internal BootStepSettings activate = Stage("Present", "Opening Home");
        internal static SceneBootSettings Current {
            get {
                if (current != null) return current;
                current = Resources.Load<SceneBootSettings>(ResourcePath);
                if (current == null) { current = CreateInstance<SceneBootSettings>(); current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }
        internal static void Clear() { current = null; }
        private static BootStepSettings Stage(string key, string text) {
            var settings = new BootStepSettings { Enabled = false }; settings.Stages.Add(new BootStageSettings(key, text)); return settings;
        }
        private static BootStepSettings Load() {
            var settings = Stage("Resources", "Preparing resources"); settings.Stages.Add(new BootStageSettings("Load", "Preparing Home")); return settings;
        }
    }
}