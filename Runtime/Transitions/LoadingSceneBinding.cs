using UnityEngine;

namespace RiseOn.Scene {
    public class LoadingSceneBinding : SceneVisualBinding {
        [SerializeField] protected CanvasGroup loading;
        public CanvasGroup Loading => loading;
        protected virtual void Reset() { SetupEditor(); }
        [ContextMenu("Setup Editor")]
        protected virtual void SetupEditor() { loading = GetComponent<CanvasGroup>(); }
    }
}