using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Scene.Tests {
    public sealed class SceneUiTests {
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