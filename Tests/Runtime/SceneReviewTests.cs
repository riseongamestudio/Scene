using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RiseOn.Scene.Tests {
    [PrebuildSetup("RiseOn.Scene.Editor.Tests.SceneTestSetup")]
    public sealed class SceneReviewTests {
        private SceneRuntimeTests fixture;
        private static readonly SceneId source = new("00000000000000000000000000000001");
        private static readonly SceneId target = new("00000000000000000000000000000002");
        [UnitySetUp] public IEnumerator Setup() { fixture = new SceneRuntimeTests(); return fixture.Setup(); }
        [UnityTearDown] public IEnumerator Cleanup() { return fixture.Cleanup(); }
        private static SceneOptions Options => new() { Transition = UnityEngine.Object.FindFirstObjectByType<ProbeEffect>() };
        private static IEnumerator Run(Task task) {
            var deadline = Time.realtimeSinceStartup + 25;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "Review probe timed out.");
            if (task.IsFaulted) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(task.Exception.GetBaseException()).Throw();
        }
        [UnityTest] public IEnumerator MulticastPrepareMustFinishEveryDelegateBeforeNativeLoad() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                var firstFinished = false;
                var hooks = new SceneHooks();
                hooks.PrepareDestination += async (_, _, _) => { await gate.Task; firstFinished = true; };
                hooks.PrepareDestination += (_, _, _) => Task.CompletedTask;
                SceneSdk.Register(hooks);
                var transition = SceneSdk.Load(target, Options);
                while (!transition.IsCompleted && SceneSdk.Snapshot.Phase != ScenePhase.PreparingResources) await Awaitable.NextFrameAsync();
                var advancedBeforePrepare = SceneSdk.Snapshot.Phase is not ScenePhase.PreparingResources;
                for (var i = 0; i < 3; i++) await Awaitable.NextFrameAsync();
                advancedBeforePrepare |= SceneSdk.Snapshot.Phase is not ScenePhase.PreparingResources;
                gate.SetResult(true);
                var result = await transition;
                Assert.That(firstFinished, Is.True);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(advancedBeforePrepare, Is.False, "Native load advanced while the first accepted Prepare delegate was pending.");
            }
        }
        [UnityTest] public IEnumerator MulticastNotificationMustNotifyRemainingDelegateAfterThrow() { return Run(Test());
            static async Task Test() {
                var visited = false;
                var hooks = new SceneHooks();
                hooks.TransitionStarted += _ => throw new InvalidOperationException("first observer");
                hooks.TransitionStarted += _ => visited = true;
                SceneSdk.Register(hooks);
                var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed));
                Assert.That(visited, Is.True, "An accepted notification delegate was skipped after another delegate threw.");
            }
        }
        [UnityTest] public IEnumerator ActivateCancellationBeforeContinuousCommitMustRestoreSource() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true;
                using var cancellation = new CancellationTokenSource();
                var prepared = await SceneRuntime.PrepareBoot(source, target, Options.Transition, default);
                Assert.That(prepared.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                void Loaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode) {
                    if (scene.path == "Assets/SceneTests/Target.unity") cancellation.Cancel();
                }
                SceneManager.sceneLoaded += Loaded;
                SceneResult result;
                try { result = await SceneRuntime.ActivateBoot(cancellation.Token); }
                finally { SceneManager.sceneLoaded -= Loaded; }
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Canceled), "Activate token was canceled before handoff/commit.");
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True);
            }
        }
        [UnityTest] public IEnumerator ContinuousReplacementMustRunFinalBarrierAfterSourceUnloaded() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true;
                var sourceUnloaded = false;
                var finalBarriers = 0;
                SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, _) => sourceUnloaded = true });
                SceneNative.frameBarrier = async () => {
                    if (sourceUnloaded) finalBarriers++;
                    await Awaitable.NextFrameAsync();
                };
                var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(sourceUnloaded, Is.True);
                Assert.That(finalBarriers, Is.GreaterThan(0), "Continuous replacement ended without a frame barrier after source teardown.");
            }
        }
        [UnityTest] public IEnumerator MulticastPrepareTracksEachFractionAndClosesEachReporter() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                var order = new List<int>();
                IProgress<float> first = null;
                var hooks = new SceneHooks();
                hooks.PrepareDestination += async (_, _, progress) => { first = progress; order.Add(1); progress.Report(.5f); await gate.Task; };
                hooks.PrepareDestination += (_, _, progress) => {
                    order.Add(2);
                    Assert.Throws<InvalidOperationException>(() => first.Report(.9f));
                    Assert.That(SceneSdk.Snapshot.ResourceProgress, Is.EqualTo(.5f));
                    progress.Report(.5f);
                    Assert.That(SceneSdk.Snapshot.ResourceProgress, Is.EqualTo(.75f));
                    return Task.CompletedTask;
                };
                SceneSdk.Register(new SceneHooks { PrepareDestination = (_, _, _) => throw new Exception("disposed") }).Dispose();
                SceneSdk.Register(hooks);
                hooks.PrepareDestination = (_, _, _) => throw new Exception("mutation after Register");
                var task = SceneSdk.Load(target, Options);
                while (!task.IsCompleted && order.Count == 0) await Awaitable.NextFrameAsync();
                Assert.That(SceneSdk.Snapshot.ResourceProgress, Is.EqualTo(.25f));
                Assert.That(order, Is.EqualTo(new[] { 1 }));
                gate.SetResult(true);
                Assert.That((await task).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(order, Is.EqualTo(new[] { 1, 2 }));
            }
        }
        [TestCase("Started")]
        [TestCase("Covered")]
        [TestCase("Unloaded")]
        [TestCase("Ended")]
        public void MulticastNotificationsPreserveOrderAndAggregateEveryException(string phase) {
            var registry = new SceneHookRegistry();
            var hooks = new SceneHooks();
            var calls = new List<int>();
            Action first = () => { calls.Add(1); throw new InvalidOperationException("first"); };
            Action second = () => { calls.Add(2); throw new ArgumentException("second"); };
            Action last = () => calls.Add(3);
            hooks.TransitionStarted = _ => first(); hooks.TransitionStarted += _ => second(); hooks.TransitionStarted += _ => last();
            hooks.Covered = _ => first(); hooks.Covered += _ => second(); hooks.Covered += _ => last();
            hooks.SourceUnloaded = (_, _) => first(); hooks.SourceUnloaded += (_, _) => second(); hooks.SourceUnloaded += (_, _) => last();
            hooks.TransitionEnded = (_, _) => first(); hooks.TransitionEnded += (_, _) => second(); hooks.TransitionEnded += (_, _) => last();
            registry.Register(hooks);
            hooks.TransitionStarted = null; hooks.Covered = null; hooks.SourceUnloaded = null; hooks.TransitionEnded = null;
            var context = new SceneContext();
            var error = phase switch {
                "Started" => registry.NotifyStarted(context), "Covered" => registry.NotifyCovered(context),
                "Unloaded" => registry.NotifyUnloaded(context, default), _ => registry.NotifyEnded(context, null)
            };
            Assert.That(calls, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(((AggregateException)error).InnerExceptions, Has.Count.EqualTo(2));
        }
        [UnityTest] public IEnumerator ContinuousReloadAndBootKeepOwnershipThroughFinalBarrier() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true;
                var unloaded = false;
                var barriers = 0;
                var ended = false;
                SceneSdk.Register(new SceneHooks {
                    SourceUnloaded = (_, _) => unloaded = true,
                    TransitionEnded = (_, _) => { Assert.That(barriers, Is.EqualTo(1)); ended = true; }
                });
                SceneNative.frameBarrier = async () => {
                    if (unloaded) {
                        barriers++;
                        Assert.That(SceneSdk.IsTransitioning, Is.True);
                        Assert.That(ended, Is.False);
                        Assert.That(UnityEngine.Object.FindFirstObjectByType<SceneHost>(), Is.Not.Null);
                    }
                    await Awaitable.NextFrameAsync();
                };
                Assert.That((await SceneSdk.Reload(Options)).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(ended, Is.True);
                unloaded = ended = false; barriers = 0;
                Assert.That((await SceneRuntime.PrepareBoot(source, target, Options.Transition, default)).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That((await SceneRuntime.ActivateBoot(default)).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(ended, Is.True);
            }
        }

    }
}