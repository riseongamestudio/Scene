using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using System.Threading;

namespace RiseOn.Scene {
    internal sealed class SceneHost : MonoBehaviour {
        internal Canvas canvas;
        internal SceneTransition effect;
        internal SceneIndicator indicator;
        private CanvasGroup indicatorGroup;
        private SceneContext context;
        private float waiting, shown;
        private bool waitingStage;
        private CanvasGroup failureCover;
        private bool capturing;
        internal static SceneHost Create(SceneContext context, SceneTransition prefab) {
            var root = new GameObject("Scene transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(SceneHost));
            DontDestroyOnLoad(root);
            var host = root.GetComponent<SceneHost>();
            host.context = context;
            host.canvas = root.GetComponent<Canvas>(); host.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            host.canvas.sortingOrder = SceneSettings.Current.sortingOrder;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            context.Host = host.canvas;
            var blocker = new GameObject("Pointer blocker", typeof(RectTransform), typeof(Image));
            blocker.transform.SetParent(root.transform, false); Fill((RectTransform)blocker.transform);
            blocker.GetComponent<Image>().color = Color.clear;
            try {
                host.effect = prefab != null ? Instantiate(prefab, root.transform) : CreateDefault(root.transform);
                host.effect.Initialize(context);
                var indicatorPrefab = host.effect.Indicator != null ? host.effect.Indicator : SceneSettings.Current.customStatusView;
                host.indicator = indicatorPrefab != null ? Instantiate(indicatorPrefab, root.transform) : SceneIndicator.Create(root.transform);
                host.indicatorGroup = host.indicator.GetComponent<CanvasGroup>();
                if (host.indicatorGroup == null || host.indicator.transform is not RectTransform) throw new InvalidOperationException("A scene indicator prefab needs a RectTransform and CanvasGroup.");
                host.indicatorGroup.alpha = 0; host.indicatorGroup.blocksRaycasts = false;
                return host;
            } catch { Destroy(root); throw; }

            static SceneTransition CreateDefault(Transform parent) {
                var effect = new GameObject("Fade", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(PresetSceneEffect));
                effect.transform.SetParent(parent, false); Fill((RectTransform)effect.transform);
                var preset = effect.GetComponent<PresetSceneEffect>(); preset.SetupEditor(); return preset;
            }
        }
        internal static void Fill(RectTransform rect) {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private void OnApplicationPause(bool paused) { SceneClock.Pause(paused); }
        private void Update() {
            if (context == null || indicator == null || indicatorGroup == null || SceneClock.Paused) return;
            var waitingNow = context.Phase is ScenePhase.PreparingResources or ScenePhase.PreparingScene or ScenePhase.Covered;
            if (waitingNow) {
                if (!waitingStage) waiting = 0;
                waiting += Time.unscaledDeltaTime;
                if (waiting >= .35f) shown = Mathf.MoveTowards(shown, 1, Time.unscaledDeltaTime / .1f);
            } else {
                waiting = 0;
                shown = Mathf.MoveTowards(shown, 0, Time.unscaledDeltaTime / .1f);
            }
            waitingStage = waitingNow; indicatorGroup.alpha = capturing ? 0 : shown;
            indicator.Render(SceneRuntime.Snapshot);
        }
        internal void Release() {
            if (effect != null) effect.Release();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
        internal void SealFailureCover() {
            if (failureCover != null) return;
            var visual = new GameObject("Failure safety cover", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            visual.transform.SetParent(transform, false); Fill((RectTransform)visual.transform);
            visual.GetComponent<Image>().color = Color.black;
            failureCover = visual.GetComponent<CanvasGroup>();
        }
        internal UniTask RevealRestoredSource() {
            return failureCover == null ? UniTask.CompletedTask : SceneClock.Animate(this, 1, 0, .2f, value => failureCover.alpha = value, CancellationToken.None);
        }
        internal void Capture(bool active) { capturing = active; if (indicatorGroup != null) indicatorGroup.alpha = active ? 0 : shown; }
    }
}