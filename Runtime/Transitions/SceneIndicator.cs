using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class SceneIndicator : MonoBehaviour {
        [SerializeField] protected Text label;
        private long version = -1;
        public virtual void Render(SceneSnapshot snapshot) {
            if (snapshot.Version == version || label == null) return;
            version = snapshot.Version;
            label.text = snapshot.Phase is ScenePhase.PreparingResources
                ? "Preparing resources " + Mathf.FloorToInt(snapshot.ResourceProgress * 100) + "%"
                : snapshot.Phase is ScenePhase.PreparingScene or ScenePhase.Covered
                    ? "Preparing scene " + Mathf.FloorToInt(snapshot.NativePrepareProgress * 100) + "%" : "Opening scene";
        }
        protected virtual void Reset() { SetupEditor(); }
        [ContextMenu("Setup Editor")]
        protected virtual void SetupEditor() { label = GetComponentInChildren<Text>(true); }
        protected virtual void LateUpdate() {
            var safe = Screen.safeArea;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }
        internal static SceneIndicator Create(Transform parent) {
            var root = new GameObject("Loading indicator", typeof(RectTransform), typeof(CanvasGroup), typeof(SceneIndicator));
            root.transform.SetParent(parent, false); SceneHost.Fill((RectTransform)root.transform);
            var text = new GameObject("Stage", typeof(RectTransform), typeof(Text)); text.transform.SetParent(root.transform, false);
            var rect = (RectTransform)text.transform; rect.anchorMin = new Vector2(.1f, .05f); rect.anchorMax = new Vector2(.9f, .12f); rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = text.GetComponent<Text>(); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = 32; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            root.GetComponent<SceneIndicator>().label = label; return root.GetComponent<SceneIndicator>();
        }
    }
}