using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Scene.Tests {
    public sealed class SceneUiTests {
        [UnityTest] public IEnumerator DefaultFadeHasIntermediateFramesEvenAfterAStall() {
            var host = SceneHost.Create(new SceneContext(), null);
            var effect = (PresetSceneEffect)host.effect;
            try {
                foreach (var entering in new[] { false, true }) {
                    var task = entering ? effect.EnterAsync(null, default) : effect.ExitAsync(null, default);
                    System.Threading.Thread.Sleep(220);
                    var partialFrames = 0;
                    var deadline = Time.realtimeSinceStartup + 5;
                    while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) {
                        yield return null;
                        if (effect.Coverage > 0 && effect.Coverage < 1) partialFrames++;
                    }
                    Assert.That(task.IsCompletedSuccessfully, Is.True, task.Exception?.ToString());
                    Assert.That(partialFrames, Is.GreaterThanOrEqualTo(3));
                    Assert.That(effect.Coverage, Is.EqualTo(entering ? 0f : 1f));
                }
            } finally { host.Release(); }
        }
        [UnityTest] public IEnumerator SpinnerMovesAtZeroTimeScaleAndStopsDuringAppPause() {
            var host = SceneHost.Create(new SceneContext { Phase = ScenePhase.PreparingScene }, null);
            var previous = Time.timeScale;
            try {
                var spinner = host.indicator.GetComponentInChildren<SceneSpinner>().transform;
                Time.timeScale = 0;
                var start = spinner.localRotation;
                yield return new WaitForSecondsRealtime(.55f);
                Assert.That(host.indicator.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(.9f));
                Assert.That(Quaternion.Angle(start, spinner.localRotation), Is.GreaterThan(1));
                SceneClock.Pause(true);
                var paused = spinner.localRotation;
                yield return null;
                yield return null;
                Assert.That(spinner.localRotation, Is.EqualTo(paused));
                SceneClock.Pause(false);
                yield return new WaitForSecondsRealtime(.1f);
                Assert.That(Quaternion.Angle(paused, spinner.localRotation), Is.GreaterThan(1));
            } finally {
                SceneClock.Pause(false);
                Time.timeScale = previous;
                host.Release();
            }
        }
        [UnityTest] public IEnumerator HostKeepsGameEventSystemAndBlocksOnlyThroughRaycaster() {
            var before = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            var oldOrder = SceneSettings.Current.sortingOrder;
            SceneSettings.Current.sortingOrder = 1234;
            var host = SceneHost.Create(new SceneContext(), null);
            GameObject events = null;
            try {
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None), Is.EquivalentTo(before));
                Assert.That(host.canvas.sortingOrder, Is.EqualTo(1234));
                Assert.That(host.canvas.sortingLayerID, Is.Zero);
                Assert.That(host.indicator.GetComponent<CanvasGroup>().alpha, Is.Zero);
                host.SealFailureCover();
                Assert.That(host.transform.Find("Failure safety cover").GetComponent<Image>().color, Is.EqualTo(Color.black));
                host.Capture(true);
                Assert.That(host.indicator.GetComponent<CanvasGroup>().alpha, Is.Zero);
                host.Capture(false);
                events = new GameObject("Game EventSystem", typeof(EventSystem));
                var system = events.GetComponent<EventSystem>();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var hits = new List<RaycastResult>();
                host.GetComponent<GraphicRaycaster>().Raycast(new PointerEventData(system) { position = new Vector2(Screen.width * .5f, Screen.height * .5f) }, hits);
                Assert.That(hits, Is.Not.Empty, "Scene cover should be hit by the game's uGUI raycaster pipeline.");
                Assert.That(system.currentInputModule, Is.Null, "A raycast does not repair a missing game input module.");
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(before.Length + 1));
            } finally {
                SceneSettings.Current.sortingOrder = oldOrder;
                if (events != null) Object.Destroy(events);
                host.Release();
            }
            yield return null;
            Assert.That(host == null, Is.True);
        }
    }
}