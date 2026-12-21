using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class SceneIndicator : MonoBehaviour {
        [SerializeField] protected Text label;
        private long version = -1;
        private SceneProgressBar bar;
        private RectTransform spinner;
        private bool resourceStage;
        private int percent = -1;
        public virtual void Render(SceneSnapshot snapshot) {
            if (spinner != null && !SceneClock.Paused)
                spinner.Rotate(0, 0, -360f * Time.unscaledDeltaTime);
            if (snapshot.Version == version || label == null) return;
            version = snapshot.Version;
            if (bar != null) {
                // Split the range only when a resource stage actually spans a rendered frame.
                if (snapshot.Phase == ScenePhase.PreparingResources) resourceStage = true;
                var fraction = resourceStage ? (snapshot.ResourceProgress + snapshot.NativePrepareProgress) * .5f : snapshot.NativePrepareProgress;
                var next = Mathf.Clamp(Mathf.FloorToInt(fraction * 100), 0, 100);
                if (next <= percent) return;
                percent = next;
                bar.SetProgress(percent * .01f);
                label.text = percent + "%";
                var width = label.preferredWidth;
                spinner.anchoredPosition = new Vector2(-.5f * (width + 14), 0);
                return;
            }
            // Only authored prefabs with an explicitly bound stage label use this format.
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
            if (Screen.width == 0 || Screen.height == 0) return;
            rect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            if (bar != null) {
                var width = Mathf.Min(640, rect.rect.width * .72f);
                if (!Mathf.Approximately(bar.rectTransform.sizeDelta.x, width))
                    bar.rectTransform.sizeDelta = new Vector2(width, 72);
            }
        }
        internal static SceneIndicator Create(Transform parent) {
            var root = new GameObject("Loading indicator", typeof(RectTransform), typeof(CanvasGroup), typeof(SceneIndicator));
            root.transform.SetParent(parent, false);
            SceneHost.Fill((RectTransform)root.transform);
            var view = root.GetComponent<SceneIndicator>();
            view.bar = Child<SceneProgressBar>("Progress", root.transform);
            var rect = view.bar.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .1f);
            rect.sizeDelta = new Vector2(640, 72);
            view.spinner = Child<SceneSpinner>("Spinner", rect).rectTransform;
            view.spinner.sizeDelta = new Vector2(32, 32);
            view.label = Child<Text>("Percentage", rect);
            view.label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            view.label.fontSize = 34;
            view.label.fontStyle = FontStyle.Bold;
            view.label.alignment = TextAnchor.MiddleCenter;
            view.label.rectTransform.sizeDelta = new Vector2(132, 64);
            view.label.rectTransform.anchoredPosition = new Vector2(23, 0);
            return view;

            static T Child<T>(string name, Transform parent) where T : Graphic {
                var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
                child.transform.SetParent(parent, false);
                var graphic = child.AddComponent<T>();
                graphic.raycastTarget = false;
                return graphic;
            }
        }
    }
}