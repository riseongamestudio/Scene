using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RiseOn.Scene.Tests {
    [PrebuildSetup("RiseOn.Scene.Editor.Tests.SceneTestSetup")]
    public sealed class SceneReview2Tests {
        private SceneRuntimeTests fixture;
        private static readonly SceneId independent = new("00000000000000000000000000000003");
        private static SceneOptions Options => new() { Transition = UnityEngine.Object.FindFirstObjectByType<ProbeEffect>() };
        [UnitySetUp] public IEnumerator Setup() { fixture = new SceneRuntimeTests(); return fixture.Setup(); }
        [UnityTearDown] public IEnumerator Cleanup() { return fixture.Cleanup(); }
        private static IEnumerator Run(Task task) {
            var deadline = Time.realtimeSinceStartup + 25;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "Review probe timed out.");
            if (task.IsFaulted) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(task.Exception.GetBaseException()).Throw();
        }
        [UnityTest] public IEnumerator RemovedIndependentMustRejectBeforeStartingAnotherNativeLoad() { return Run(Test());
            static async Task Test() {
                var started = 0;
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started++ });
                var shared = await SceneSdk.LoadAdditive(independent, Options);
                Assert.That(shared.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                var removed = SceneManager.UnloadSceneAsync(shared.Handle.Scene);
                while (!removed.isDone) await Awaitable.NextFrameAsync();
                var previousVersion = SceneSdk.Snapshot.Version;
                var result = await SceneSdk.LoadAdditive(independent, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.NotReady).Or.EqualTo(SceneOutcome.Failed),
                    "Externally removed additive was silently replaced: outcome=" + result.Outcome + ", Started=" + started + ", oldHandle=" + shared.Handle.Value + ", newHandle=" + result.Handle.Value + ", snapshotVersion=" + previousVersion + "->" + SceneSdk.Snapshot.Version);
                Assert.That(started, Is.EqualTo(1));
                Assert.That(result.Reason, Does.Contain("SceneSdk"));
            }
        }
        [UnityTest] public IEnumerator MissingAdditiveRejectsRequestsForOtherScenesWithoutChangingState() { return Run(Test(false)); }
        [UnityTest] public IEnumerator MissingCurrentRejectsEveryRequestWithoutReadopting() { return Run(Test(true)); }
        private static async Task Test(bool removeCurrent) {
            var started = 0;
            SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started++ });
            var shared = await SceneSdk.LoadAdditive(independent, Options);
            Assert.That(shared.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
            var current = SceneSdk.Current;
            var missing = removeCurrent ? current : shared.Handle;
            var removed = SceneManager.UnloadSceneAsync(missing.Scene);
            while (!removed.isDone) await Awaitable.NextFrameAsync();
            var snapshot = SceneSdk.Snapshot;
            var count = SceneManager.sceneCount;
            var other = new SceneId("00000000000000000000000000000002");
            var requests = new System.Func<Task<SceneResult>>[] {
                () => SceneSdk.Load(other, Options), () => SceneSdk.Reload(Options),
                () => SceneSdk.LoadAdditive(other, Options), () => SceneSdk.LoadAdditive(independent, Options),
                () => SceneSdk.Unload(shared.Handle, Options),
                () => SceneRuntime.PrepareBoot(current.Id, other, Options.Transition, default)
            };
            foreach (var request in requests) {
                var task = request();
                Assert.That(task.IsCompleted, Is.True);
                var result = await task;
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.NotReady));
                Assert.That(result.ReadyForInput, Is.False);
                Assert.That(result.Handle, Is.EqualTo(missing));
                Assert.That(result.Reason, Does.Contain(missing.Id.Guid).And.Contain("exact handle " + missing.Value).And.Contain("outside SceneSdk"));
                Assert.That(SceneSdk.Current, Is.EqualTo(current));
                Assert.That(SceneSdk.Snapshot, Is.SameAs(snapshot));
                Assert.That(started, Is.EqualTo(1));
                Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
                Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
            using var cancellation = new System.Threading.CancellationTokenSource();
            cancellation.Cancel();
            Assert.That((await SceneSdk.Load(other, Options, cancellation.Token)).Outcome, Is.EqualTo(SceneOutcome.Canceled));
            Assert.That(SceneSdk.Snapshot, Is.SameAs(snapshot));
        }
        [UnityTest] public IEnumerator RemovedCurrentMustNotSilentlyAdoptIndependentScene() { return Run(Test());
            static async Task Test() {
                var shared = await SceneSdk.LoadAdditive(independent, Options);
                Assert.That(shared.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                var original = SceneSdk.Current;
                var removed = SceneManager.UnloadSceneAsync(original.Scene);
                while (!removed.isDone) await Awaitable.NextFrameAsync();
                var result = await SceneSdk.Load(independent, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.NotReady).Or.EqualTo(SceneOutcome.Failed),
                    "Externally removed Current was silently reassigned: outcome=" + result.Outcome + ", original=" + original.Value + ", Current=" + SceneSdk.Current.Value + ", independent=" + shared.Handle.Value);
                Assert.That(SceneSdk.Current, Is.EqualTo(original));
                Assert.That(result.Reason, Does.Contain("SceneSdk"));
            }
        }
    }
}