using Cysharp.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Scene.Samples {
    public class SceneDemoManager : MonoBehaviour {
        [SerializeField] protected SceneId next;
        [SerializeField] protected SceneTransition transition;
        [SerializeField] protected GameObject backdrop;
        private string message;
        protected virtual void Awake() {
            var staged = SceneSdk.IsTransitioning;
            var binding = GetComponent<SharedSpriteBinding>();
            binding.Content.alpha = staged ? 0 : 1;
            binding.Logo.enabled = !staged;
            if (backdrop != null) {
                if (staged) {
                    foreach (var camera in backdrop.GetComponentsInChildren<Camera>()) camera.enabled = false;
                    Destroy(backdrop);
                } else DontDestroyOnLoad(backdrop);
            }
        }
        protected virtual void OnGUI() {
            GUI.enabled = !SceneSdk.IsTransitioning;
            if (GUI.Button(new Rect(20, 20, 180, 40), "Next scene")) Switch().Forget();
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(message)) GUI.Label(new Rect(20, 65, 500, 50), message);
        }
        private async UniTaskVoid Switch() {
            var result = await SceneSdk.LoadAsync(next, new SceneOptions { Transition = transition });
            message = result.IsSuccess ? "" : result.ToString();
        }
    }
}