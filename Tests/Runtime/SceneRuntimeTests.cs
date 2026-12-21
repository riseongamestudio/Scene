using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RiseOn.Scene.Tests {
    [PrebuildSetup("RiseOn.Scene.Editor.Tests.SceneTestSetup")]
    public sealed class SceneRuntimeTests {
        private static readonly SceneId source = new("00000000000000000000000000000001");
        private static readonly SceneId target = new("00000000000000000000000000000002");
        private static readonly SceneId independent = new("00000000000000000000000000000003");
        private static readonly SceneId loading = new("00000000000000000000000000000004");
        private static ProbeEffect prefab;
        private static SceneOptions Options => new() { Transition = prefab };
        [UnitySetUp] public IEnumerator Setup() {
            yield return SceneManager.LoadSceneAsync("Assets/SceneTests/Source.unity", LoadSceneMode.Single);
            SceneRuntime.Reset(); ProbeEffect.ResetState();
            SceneCatalog.Install("test", new[] { source, target, independent, loading }, new[] { "Assets/SceneTests/Source.unity", "Assets/SceneTests/Target.unity", "Assets/SceneTests/Independent.unity", "Assets/SceneTests/Loading.unity" });
            prefab = new GameObject("Test effect template").AddComponent<ProbeEffect>(); UnityEngine.Object.DontDestroyOnLoad(prefab.gameObject);
        }
        [UnityTearDown] public IEnumerator Cleanup() {
            if (prefab != null) UnityEngine.Object.Destroy(prefab.gameObject);
            foreach (var host in UnityEngine.Object.FindObjectsByType<SceneHost>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(host.gameObject);
            Time.timeScale = 1; yield return null;
        }
        private static IEnumerator Run(Task task) {
            var deadline = Time.realtimeSinceStartup + 25;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "Native operation or test timed out.");
            if (task.IsFaulted) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(task.Exception.GetBaseException()).Throw();
            Assert.That(task.IsCanceled, Is.False);
        }
        [UnityTest] public IEnumerator DefaultCoverLoadAndAdditiveComplete() { return Run(Test());
            static async Task Test() {
                if (SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null) {
                    var crossfade = Resources.Load<SceneTransition>("SceneTestEffects/Crossfade");
                    Assert.That(crossfade, Is.Not.Null);
                    var unsupported = await SceneSdk.Load(target, new SceneOptions { Transition = crossfade });
                    Assert.That(unsupported.Outcome, Is.EqualTo(SceneOutcome.Failed));
                    Assert.That(unsupported.Exception.Message, Does.Contain("requires a graphics device"));
                    Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
                }
                var loaded = await SceneSdk.Load(target);
                Assert.That(loaded.Outcome, Is.EqualTo(SceneOutcome.Succeeded), loaded.Exception?.ToString());
                Assert.That(loaded.ReadyForInput, Is.True);
                var additive = await SceneSdk.LoadAdditive(independent);
                Assert.That(additive.Outcome, Is.EqualTo(SceneOutcome.Succeeded), additive.Exception?.ToString());
                Assert.That(additive.ReadyForInput, Is.True);
                Assert.That(additive.Handle.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(loaded.Handle));
                Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator ReplacesCurrentAndNotifiesAfterExactUnload() { return Run(Test());
            static async Task Test() {
                var events = new List<string>(); SceneHandle previous = default;
                SceneSdk.Register(new SceneHooks {
                    TransitionStarted = context => { Assert.That(SceneSdk.IsTransitioning, Is.True); previous = context.SourceHandle; events.Add("Started"); },
                    PrepareDestination = (_, _, progress) => { events.Add("Prepare"); progress.Report(.5f); return Task.CompletedTask; },
                    Covered = _ => events.Add("Covered"),
                    SourceUnloaded = (_, handle) => { Assert.That(handle, Is.EqualTo(previous)); Assert.That(handle.IsLoaded, Is.False); events.Add("Unloaded"); },
                    TransitionEnded = (_, result) => { Assert.That(SceneSdk.IsTransitioning, Is.False); Assert.That(result.ReadyForInput, Is.True); events.Add("Ended"); }
                });
                var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(result.Handle, Is.EqualTo(SceneSdk.Current)); Assert.That(previous.IsLoaded, Is.False);
                Assert.That(SceneManager.GetActiveScene().handle.GetRawData(), Is.EqualTo(result.Handle.Value));
                Assert.That(events, Is.EqualTo(new[] { "Started", "Prepare", "Covered", "Unloaded", "Ended" }));
            }
        }
        [UnityTest] public IEnumerator ParallelPreloadWaitsForEntryAndRevealWaitsForDestinationFrame() { return Run(Test());
            static async Task Test() {
                var sourceScene = SceneManager.GetActiveScene();
                var destinationFrame = new TaskCompletionSource<bool>();
                var rendered = false;
                var revealing = false;
                ProbeEffect.exitGate = new TaskCompletionSource<bool>();
                SceneNative.frameBarrier = async () => {
                    if (SceneSdk.Snapshot.Phase == ScenePhase.Rendering) {
                        await destinationFrame.Task;
                        await Awaitable.NextFrameAsync();
                        rendered = true;
                    }
                };
                ProbeEffect.entering = context => {
                    Assert.That(rendered && context.TargetHandle.IsLoaded, Is.True);
                    revealing = true;
                };
                var task = SceneSdk.Load(target, Options);
                var flags = System.Reflection.BindingFlags.NonPublic;
                var owner = typeof(SceneRuntime).GetField("work", flags | System.Reflection.BindingFlags.Static).GetValue(null);
                var native = (SceneNativeLoad)owner.GetType().GetField("load", flags | System.Reflection.BindingFlags.Instance).GetValue(owner);
                try {
                    var deadline = Time.realtimeSinceStartup + 10;
                    while (native.operation.progress < .9f && Time.realtimeSinceStartup < deadline) await Awaitable.NextFrameAsync();
                    Assert.That(native.operation.progress, Is.GreaterThanOrEqualTo(.9f));
                    Assert.That(native.operation.allowSceneActivation, Is.False);
                    Assert.That(SceneSdk.Snapshot.Phase, Is.EqualTo(ScenePhase.Exiting));
                    Assert.That(sourceScene.isLoaded && SceneManager.GetActiveScene() == sourceScene, Is.True);
                    Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
                    ProbeEffect.exitGate.SetResult(true);
                    while (!task.IsCompleted && SceneSdk.Snapshot.Phase != ScenePhase.Rendering) await Awaitable.NextFrameAsync();
                    Assert.That(SceneSdk.Current.Id, Is.EqualTo(target));
                    Assert.That(SceneSdk.Current.IsLoaded, Is.True);
                    Assert.That(revealing, Is.False);
                } finally {
                    ProbeEffect.exitGate.TrySetResult(true);
                    destinationFrame.TrySetResult(true);
                }
                var result = await task;
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded), result.Exception?.ToString());
                Assert.That(revealing, Is.True);
            }
        }
        [UnityTest] public IEnumerator UnloadFirstKeepsSourceUntilEntryAndWaitsForTargetBeforeReveal() { return Run(Test());
            static async Task Test() {
                var sourceScene = SceneManager.GetActiveScene();
                ProbeEffect.exitGate = new TaskCompletionSource<bool>();
                var options = new SceneOptions { Transition = prefab, MemoryPolicy = SceneMemoryPolicy.UnloadThenLoad };
                var events = new List<string>();
                SceneSdk.Register(new SceneHooks {
                    Covered = _ => { Assert.That(sourceScene.isLoaded, Is.True); events.Add("Covered"); },
                    SourceUnloaded = (_, _) => events.Add("Unloaded")
                });
                ProbeEffect.entering = context => { Assert.That(context.TargetHandle.IsLoaded, Is.True); events.Add("Reveal"); };
                var task = SceneSdk.Load(target, options);
                await Awaitable.NextFrameAsync();
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(sourceScene));
                Assert.That(events, Is.Empty);
                ProbeEffect.exitGate.SetResult(true);
                var result = await task;
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded), result.Exception?.ToString());
                Assert.That(events, Is.EqualTo(new[] { "Covered", "Unloaded", "Reveal" }));
            }
        }
        [UnityTest] public IEnumerator BusyIsImmediateAndDoesNotMutateSnapshot() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>(); var started = 0;
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started++, PrepareDestination = async (_, _, _) => await gate.Task });
                var first = SceneSdk.Load(target, Options); var snapshot = SceneSdk.Snapshot;
                var busy = SceneSdk.Load(independent, Options); Assert.That(busy.IsCompleted, Is.True); Assert.That((await busy).Outcome, Is.EqualTo(SceneOutcome.Busy));
                Assert.That(SceneSdk.Snapshot, Is.SameAs(snapshot)); Assert.That(started, Is.EqualTo(1));
                gate.SetResult(true); Assert.That((await first).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
            }
        }
        [UnityTest] public IEnumerator ReloadCreatesNewInstanceAndAlreadyCurrentDoesNot() { return Run(Test());
            static async Task Test() {
                var initial = await SceneSdk.Load(target, Options); var first = initial.Handle;
                Assert.That((await SceneSdk.Load(target, Options)).Outcome, Is.EqualTo(SceneOutcome.AlreadyCurrent));
                var second = await SceneSdk.Reload(Options); Assert.That(second.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(second.Handle.Value, Is.Not.EqualTo(first.Value)); Assert.That(first.IsLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator IndependentAdditiveSurvivesReplacementAndUnloadsExactlyOnce() { return Run(Test());
            static async Task Test() {
                var active = SceneManager.GetActiveScene(); var shared = await SceneSdk.LoadAdditive(independent, Options);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active)); Assert.That(shared.Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                var duplicate = await SceneSdk.LoadAdditive(independent, Options); Assert.That(duplicate.Outcome, Is.EqualTo(SceneOutcome.AlreadyLoaded)); Assert.That(duplicate.Handle, Is.EqualTo(shared.Handle));
                await SceneSdk.Load(target, Options); await SceneSdk.Reload(Options); Assert.That(shared.Handle.IsLoaded, Is.True);
                Assert.That((await SceneSdk.Unload(SceneSdk.Current, Options)).Outcome, Is.EqualTo(SceneOutcome.NotReady));
                Assert.That((await SceneSdk.Unload(shared.Handle, Options)).Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(shared.Handle.IsLoaded, Is.False);
                Assert.That((await SceneSdk.Unload(shared.Handle, Options)).Outcome, Is.EqualTo(SceneOutcome.NotReady));
            }
        }
        [UnityTest] public IEnumerator PrepareIsSequentialAndPrecedesNativeActivation() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>(); var order = new List<int>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, progress) => { order.Add(1); progress.Report(.5f); await gate.Task; order.Add(2); } });
                SceneSdk.Register(new SceneHooks { PrepareDestination = (_, _, _) => { order.Add(3); return Task.CompletedTask; } });
                var count = SceneManager.sceneCount; var task = SceneSdk.Load(target, Options);
                Assert.That(SceneSdk.Snapshot.ResourceProgress, Is.EqualTo(.25f)); Assert.That(SceneManager.sceneCount, Is.EqualTo(count)); Assert.That(order, Is.EqualTo(new[] { 1 }));
                gate.SetResult(true); Assert.That((await task).Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(order, Is.EqualTo(new[] { 1, 2, 3 }));
            }
        }
        [UnityTest] public IEnumerator InvalidHookFractionFailsWithoutActivatingTarget() { return Run(Test());
            static async Task Test() {
                SceneSdk.Register(new SceneHooks { PrepareDestination = (_, _, progress) => { progress.Report(float.NaN); return Task.CompletedTask; } });
                var result = await SceneSdk.Load(target, Options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed)); Assert.That(result.Exception, Is.InstanceOf<ArgumentOutOfRangeException>()); Assert.That(result.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator CancellationBeforeAcquisitionHasNoHooksOrNativeWork() { return Run(Test());
            static async Task Test() {
                var started = false; SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started = true });
                using var token = new CancellationTokenSource(); token.Cancel(); var count = SceneManager.sceneCount;
                var result = await SceneSdk.Load(target, Options, token.Token); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Canceled)); Assert.That(started, Is.False); Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
            }
        }
        [UnityTest] public IEnumerator CancellationAtCoveredDrainsGateAndRestoresSource() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource(); SceneSdk.Register(new SceneHooks { Covered = _ => token.Cancel() });
                var result = await SceneSdk.Load(target, Options, token.Token); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Canceled)); Assert.That(result.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False); Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator CancellationAfterCommitSettlesActualTarget() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource(); SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, _) => token.Cancel() });
                var result = await SceneSdk.Load(target, Options, token.Token); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(result.CancellationTooLate, Is.True); Assert.That(result.Handle.IsLoaded, Is.True);
            }
        }
        [UnityTest] public IEnumerator CanceledIndependentUnloadPreservesCurrentAndBothInstances() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource();
                SceneSdk.Register(new SceneHooks { Covered = context => { if (context.Operation is SceneOperation.Unload) token.Cancel(); } });
                var shared = await SceneSdk.LoadAdditive(independent, Options);
                var current = SceneSdk.Current;
                var result = await SceneSdk.Unload(shared.Handle, Options, token.Token);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Canceled));
                Assert.That(result.ReadyForInput, Is.True);
                Assert.That(current.IsLoaded && shared.Handle.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(current));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(current.Scene));
                Assert.That((await SceneSdk.Unload(shared.Handle, Options)).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
            }
        }
        [UnityTest] public IEnumerator IndependentUnloadExitFailurePreservesCurrent() { return Run(Test());
            static async Task Test() {
                var shared = await SceneSdk.LoadAdditive(independent, Options);
                var current = SceneSdk.Current;
                ProbeEffect.failExit = true;
                var result = await SceneSdk.Unload(shared.Handle, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed));
                Assert.That(result.ReadyForInput, Is.True);
                Assert.That(current.IsLoaded && shared.Handle.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(current));
            }
        }
        [UnityTest] public IEnumerator ExitFailureDrainsNativeWithoutUnloadingSource() { return Run(Test());
            static async Task Test() {
                ProbeEffect.failExit = true; var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed)); Assert.That(result.Exception.Message, Does.Contain("exit failure")); Assert.That(result.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator EnterFailureRetainsVisualAndBlocksFurtherMutation() { return Run(Test());
            static async Task Test() {
                ProbeEffect.failEnter = true; var ended = false; SceneSdk.Register(new SceneHooks { TransitionEnded = (_, result) => { ended = true; Assert.That(result.ReadyForInput, Is.False); } });
                var result = await SceneSdk.Load(target, Options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed)); Assert.That(result.ReadyForInput, Is.False); Assert.That(ended, Is.True);
                Assert.That((await SceneSdk.Load(independent, Options)).Outcome, Is.EqualTo(SceneOutcome.NotReady)); Assert.That(result.ActualScenes.Any(handle => handle.Id == target && handle.IsLoaded), Is.True);
            }
        }
        [UnityTest] public IEnumerator ContinuousHoldsSourceThroughEnterAndNeverEmitsCovered() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; var covered = false;
                SceneSdk.Register(new SceneHooks { Covered = _ => covered = true });
                ProbeEffect.entering = context => { Assert.That(context.SourceHandle.IsLoaded, Is.True); Assert.That(context.TargetHandle.IsLoaded, Is.True); };
                var result = await SceneSdk.Load(target, Options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(covered, Is.False);
            }
        }
        [UnityTest] public IEnumerator UnloadFirstUsesCarrierAndRejectsContinuous() { return Run(Test());
            static async Task Test() {
                var options = new SceneOptions { Transition = prefab, MemoryPolicy = SceneMemoryPolicy.UnloadThenLoad };
                var result = await SceneSdk.Load(target, options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(SceneManager.GetSceneByName("Scene carrier").isLoaded, Is.False);
                ProbeEffect.continuous = true; result = await SceneSdk.Load(source, options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed));
            }
        }
        [UnityTest] public IEnumerator NotificationsInvokeRemainingObserversAndKeepActualUnloadedState() { return Run(Test());
            static async Task Test() {
                var cleanup = false; var ended = false;
                SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, _) => throw new InvalidOperationException("observer failed"), TransitionEnded = (_, _) => throw new InvalidOperationException("ended failed") });
                SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, handle) => { Assert.That(handle.IsLoaded, Is.False); cleanup = true; }, TransitionEnded = (_, _) => ended = true });
                var result = await SceneSdk.Load(target, Options); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed)); Assert.That(cleanup && ended, Is.True); Assert.That(result.Exception, Is.InstanceOf<AggregateException>()); Assert.That(result.Handle.IsLoaded, Is.True);
            }
        }
        [UnityTest] public IEnumerator StartedFailureStopsNativeButStillEndsEveryObserver() { return Run(Test());
            static async Task Test() {
                var started = false; var ended = false;
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => throw new InvalidOperationException("started failure") });
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started = true, TransitionEnded = (_, _) => ended = true });
                var count = SceneManager.sceneCount; var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed)); Assert.That(started && ended, Is.True); Assert.That(SceneManager.sceneCount, Is.EqualTo(count)); Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator AcquisitionFailureReturnsTheSettledResultAndObserverErrors() { return Run(Test());
            static async Task Test() {
                var original = new InvalidOperationException("started failed");
                var cleanup = new InvalidOperationException("ended failed");
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => throw original, TransitionEnded = (_, _) => throw cleanup });
                var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Phase, Is.EqualTo(ScenePhase.Started));
                Assert.That(result, Is.SameAs(SceneSdk.Snapshot.Result));
                Assert.That(result.Exception, Is.InstanceOf<AggregateException>());
                Assert.That(((AggregateException)result.Exception).InnerExceptions, Is.EqualTo(new[] { original, cleanup }));
                Assert.That(result.ReadyForInput, Is.True);
            }
        }
        [UnityTest] public IEnumerator RegistrationFreezesAndResetAllowsNewApp() { return Run(Test());
            static async Task Test() {
                await SceneSdk.Load(target, Options); Assert.Throws<InvalidOperationException>(() => SceneSdk.Register(new SceneHooks()));
                SceneRuntime.Reset(); Assert.DoesNotThrow(() => SceneSdk.Register(new SceneHooks()));
            }
        }
        [UnityTest] public IEnumerator DefaultFadeCompletesAtTimeScaleZero() { return Run(Test());
            static async Task Test() { Time.timeScale = 0; var result = await SceneSdk.Load(target); Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(result.ReadyForInput, Is.True); }
        }
        [UnityTest] public IEnumerator PauseResumesFromVisibleValueAndKeepsInputBlocked() { return Run(Test());
            static async Task Test() {
                var task = SceneSdk.Load(target);
                while (SceneSdk.Snapshot.Phase is not ScenePhase.Exiting) await Awaitable.NextFrameAsync();
                var effect = UnityEngine.Object.FindObjectsByType<PresetSceneEffect>(FindObjectsSortMode.None).Single();
                SceneClock.Pause(true); var value = effect.Coverage;
                for (var i = 0; i < 8; i++) await Awaitable.NextFrameAsync();
                Assert.That(effect.Coverage, Is.EqualTo(value)); Assert.That(SceneSdk.IsTransitioning, Is.True);
                SceneClock.Pause(false); Assert.That((await task).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
            }
        }
        [UnityTest] public IEnumerator CurrentCannotBeLoadedAsIndependentDuplicate() { return Run(Test());
            static async Task Test() { Assert.That((await SceneSdk.LoadAdditive(source, Options)).Outcome, Is.EqualTo(SceneOutcome.NotReady)); }
        }
        [UnityTest] public IEnumerator SnapshotIsImmutableAndStableWhenNothingChanges() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, progress) => { progress.Report(.25f); progress.Report(.25f); await gate.Task; } });
                var task = SceneSdk.Load(target, Options);
                var snapshot = SceneSdk.Snapshot;
                for (var i = 0; i < 4; i++) await Awaitable.NextFrameAsync();
                Assert.That(SceneSdk.Snapshot, Is.SameAs(snapshot));
                gate.SetResult(true); await task;
                Assert.That(snapshot.Phase, Is.EqualTo(ScenePhase.PreparingResources));
                Assert.That(snapshot.ResourceProgress, Is.EqualTo(.25f));
                Assert.That(SceneSdk.Snapshot.Version, Is.GreaterThan(snapshot.Version));
            }
        }
        [UnityTest] public IEnumerator DisabledExitNeverEmitsCoveredOrUnloadsSource() { return Run(Test());
            static async Task Test() {
                ProbeEffect.interrupted = true;
                var covered = false;
                SceneSdk.Register(new SceneHooks { Covered = _ => covered = true });
                var result = await SceneSdk.Load(target, Options);
                Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Failed));
                Assert.That(covered, Is.False);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator DelayedIndicatorDoesNotExtendPrepareOrEnter() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, _) => await gate.Task });
                var task = SceneSdk.Load(target, Options);
                var host = UnityEngine.Object.FindFirstObjectByType<SceneHost>();
                Assert.That(host.canvas.sortingOrder, Is.EqualTo(15000));
                var indicator = host.indicator.GetComponent<CanvasGroup>();
                Assert.That(indicator.alpha, Is.EqualTo(0));
                var until = Time.realtimeSinceStartup + .55f;
                while (Time.realtimeSinceStartup < until) await Awaitable.NextFrameAsync();
                Assert.That(indicator.alpha, Is.GreaterThan(.9f));
                gate.SetResult(true);
                Assert.That((await task).Outcome, Is.EqualTo(SceneOutcome.Succeeded));
                Assert.That(host == null || !host.gameObject.activeSelf, Is.True);
            }
        }
        [UnityTest] public IEnumerator EveryPresetAndAuthoredGraphSettlesAndReleasesTransientResources() {
            if (SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Run preset lifetime checks with batchmode graphics enabled.");
            return Run(Test());
            static async Task Test() {
                Time.timeScale = 0;
                var opaque = 0;
                SceneSdk.Register(new SceneHooks { Covered = _ => opaque++ });
                foreach (var name in new[] { "Fade", "Crossfade", "Slide", "Wipe", "Iris", "Dissolve", "AuthoredCover" }) {
                    var effect = Resources.Load<SceneTransition>("SceneTestEffects/" + name);
                    Assert.That(effect, Is.Not.Null, name);
                    var result = await SceneSdk.Load(SceneSdk.Current.Id == target ? source : target, new SceneOptions { Transition = effect });
                    Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Succeeded), name + ": " + result.Exception);
                    await Awaitable.NextFrameAsync();
                    Assert.That(Resources.FindObjectsOfTypeAll<RenderTexture>().Count(texture => texture.name is "Scene source snapshot"), Is.EqualTo(0), name);
                    Assert.That(UnityEngine.Object.FindObjectsByType<SceneHost>(FindObjectsSortMode.None), Is.Empty, name);
                }
                Assert.That(opaque, Is.EqualTo(7));
            }
        }
        [UnityTest] public IEnumerator ActualLoadingExitKeepsLoadingUntilHomeIsReady() { return Run(Test());
            static async Task Test() {
                var load = SceneManager.LoadSceneAsync("Assets/SceneTests/Loading.unity", LoadSceneMode.Single);
                while (!load.isDone) await Awaitable.NextFrameAsync();
                SceneRuntime.Reset();
                SceneCatalog.Install("test", new[] { loading, target }, new[] { "Assets/SceneTests/Loading.unity", "Assets/SceneTests/Target.unity" });
                var binding = UnityEngine.Object.FindFirstObjectByType<LoadingSceneBinding>(); var exit = new GameObject("Boot exit template").AddComponent<BootLoadingExit>(); UnityEngine.Object.DontDestroyOnLoad(exit.gameObject);
                try {
                    var prepared = await SceneRuntime.PrepareBoot(loading, target, exit, default);
                    Assert.That(prepared.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(binding.Loading.alpha, Is.EqualTo(1));
                    Assert.That((await SceneRuntime.ActivateBoot(default)).Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(binding == null, Is.True); Assert.That(SceneSdk.Current.Id, Is.EqualTo(target));
                } finally { UnityEngine.Object.Destroy(exit.gameObject); }
            }
        }
        [UnityTest] public IEnumerator BootOwnsGateAcrossStepsAndSkipsDirectPlay() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true;
                var prepared = await SceneRuntime.PrepareBoot(source, target, prefab, default); Assert.That(prepared.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(SceneSdk.IsTransitioning, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False); Assert.That((await SceneSdk.Load(independent, Options)).Outcome, Is.EqualTo(SceneOutcome.Busy));
                await Awaitable.NextFrameAsync(); var activated = await SceneRuntime.ActivateBoot(default); Assert.That(activated.Outcome, Is.EqualTo(SceneOutcome.Succeeded)); Assert.That(SceneSdk.IsTransitioning, Is.False);
                var skipped = await SceneRuntime.PrepareBoot(loading, source, prefab, default); Assert.That(skipped.Reason, Is.EqualTo("NotStartedFromLoadingScene")); Assert.That(SceneSdk.Current.Id, Is.EqualTo(target));
            }
        }
        [UnityTest] public IEnumerator BootCancellationBetweenStepsDrainsBeforeEnded() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; using var token = new CancellationTokenSource(); var ended = new TaskCompletionSource<SceneResult>();
                SceneSdk.Register(new SceneHooks { TransitionEnded = (_, result) => ended.SetResult(result) });
                await SceneRuntime.PrepareBoot(source, target, prefab, token.Token); token.Cancel();
                var result = await ended.Task; Assert.That(result.Outcome, Is.EqualTo(SceneOutcome.Canceled)); Assert.That(SceneSdk.IsTransitioning, Is.False); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        private static RiseOn.Bootstrap.BootStepSettings Schedule(RiseOn.Bootstrap.BootStep step) {
            var settings = step.CreateDefaults(); settings.Enabled = true; return settings;
        }
        internal enum PendingStage { Decision }
        internal sealed class PendingStartup : RiseOn.Bootstrap.BootStep {
            internal readonly TaskCompletionSource<RiseOn.Bootstrap.BootResult> decision = new();
            private readonly RiseOn.Bootstrap.BootStepSettings settings = new();
            internal PendingStartup() { settings.Stages.Add(new("Decision", "Waiting for decision")); }
            public override RiseOn.Bootstrap.BootStepSettings CreateDefaults() { return settings; }
            public override void Declare(RiseOn.Bootstrap.BootDeclaration declaration) { declaration.Stages<PendingStage>(); }
            public override Task<RiseOn.Bootstrap.BootResult> ExecuteAsync(RiseOn.Bootstrap.BootContext context, CancellationToken token) {
                context.Begin(PendingStage.Decision); return decision.Task;
            }
        }
        [UnityTest] public IEnumerator RealBootHandoffWaitsForPendingStartupDecision() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; var settings = SceneBootSettings.Current;
                settings.loading = source; settings.destination = target; settings.loadingExit = prefab;
                var pending = new PendingStartup();
                using var harness = new BootHarness(null, new[] { Schedule(SceneSdk.Boot.Activate), pending.CreateDefaults(), Schedule(SceneSdk.Boot.Load) }, SceneSdk.Boot.Activate, pending, SceneSdk.Boot.Load);
                harness.Start();
                var deadline = Time.realtimeSinceStartup + 10;
                while (!SceneSdk.Boot.Load.WhenReady().IsCompleted && Time.realtimeSinceStartup < deadline) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(SceneSdk.Boot.Load.WhenReady().IsCompleted, Is.True);
                for (var i = 0; i < 5; i++) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(SceneSdk.Current.Id, Is.EqualTo(source));
                Assert.That(SceneSdk.Boot.Activate.WhenReady().IsCompleted, Is.False);
                Assert.That(harness.Completed.IsCompleted, Is.False);
                pending.decision.SetResult(RiseOn.Bootstrap.BootResult.Succeeded());
                deadline = Time.realtimeSinceStartup + 10;
                while (!harness.Completed.IsCompleted && Time.realtimeSinceStartup < deadline) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(harness.Completed.IsCompleted, Is.True);
                Assert.That(SceneSdk.Boot.Activate.WhenReady().Result.Outcome, Is.EqualTo(RiseOn.Bootstrap.BootOutcome.Succeeded));
                Assert.That(SceneSdk.Current.Id, Is.EqualTo(target)); Assert.That(SceneSdk.IsTransitioning, Is.False);


            }
        }
        [UnityTest] public IEnumerator RealBootStepsRunThroughBootstrapperHarness() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; var settings = SceneBootSettings.Current;
                settings.loading = source; settings.destination = target; settings.loadingExit = prefab;
                using var harness = new BootHarness(null, new[] { Schedule(SceneSdk.Boot.Load), Schedule(SceneSdk.Boot.Activate) }, SceneSdk.Boot.Load, SceneSdk.Boot.Activate);
                harness.Start();
                var deadline = Time.realtimeSinceStartup + 20;
                while (!harness.Completed.IsCompleted && Time.realtimeSinceStartup < deadline) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(harness.Completed.IsCompleted, Is.True); Assert.That(SceneSdk.Current.Id, Is.EqualTo(target)); Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
    }
}