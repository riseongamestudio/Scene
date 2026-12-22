using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Bootstrap.Testing;
using RiseOn.Core;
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
        private static async Task Canceled(UniTask<Result<SceneHandle, SceneCode>> request) {
            var thrown = false;
            try { await request; } catch (OperationCanceledException) { thrown = true; }
            Assert.That(thrown, Is.True, "A canceled request must throw.");
        }
        [UnityTest] public IEnumerator DefaultCoverLoadAndAdditiveComplete() { return Run(Test());
            static async Task Test() {
                if (SystemInfo.graphicsDeviceType is UnityEngine.Rendering.GraphicsDeviceType.Null) {
                    var crossfade = Resources.Load<SceneTransition>("SceneTestEffects/Crossfade");
                    Assert.That(crossfade, Is.Not.Null);
                    var unsupported = await SceneSdk.LoadAsync(target, new SceneOptions { Transition = crossfade });
                    Assert.That(unsupported.Code, Is.EqualTo(SceneCode.Failed));
                    Assert.That(unsupported.Error.Exception.Message, Does.Contain("requires a graphics device"));
                    Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
                }
                var loaded = await SceneSdk.LoadAsync(target);
                Assert.That(loaded.Code, Is.EqualTo(SceneCode.Succeeded), loaded.ToString());
                Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                var additive = await SceneSdk.LoadAdditiveAsync(independent);
                Assert.That(additive.Code, Is.EqualTo(SceneCode.Succeeded), additive.ToString());
                Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(additive.Value.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(loaded.Value));
                Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator ReplacesCurrentAndNotifiesAfterExactUnload() { return Run(Test());
            static async Task Test() {
                var events = new List<string>(); SceneHandle previous = default;
                SceneSdk.Register(new SceneHooks {
                    TransitionStarted = context => { Assert.That(SceneSdk.IsTransitioning, Is.True); previous = context.SourceHandle; events.Add("Started"); },
                    PrepareDestination = (_, _, progress) => { events.Add("Prepare"); progress.Report(.5f); return UniTask.CompletedTask; },
                    Covered = _ => events.Add("Covered"),
                    SourceUnloaded = (_, handle) => { Assert.That(handle, Is.EqualTo(previous)); Assert.That(handle.IsLoaded, Is.False); events.Add("Unloaded"); },
                    TransitionEnded = (_, result) => { Assert.That(SceneSdk.IsTransitioning, Is.False); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True); events.Add("Ended"); }
                });
                var result = await SceneSdk.LoadAsync(target, Options);
                Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(result.Value, Is.EqualTo(SceneSdk.Current)); Assert.That(previous.IsLoaded, Is.False);
                Assert.That(SceneManager.GetActiveScene().handle.GetRawData(), Is.EqualTo(result.Value.Value));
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
                var task = SceneSdk.LoadAsync(target, Options).AsTask();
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
                Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded), result.ToString());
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
                var task = SceneSdk.LoadAsync(target, options).AsTask();
                await Awaitable.NextFrameAsync();
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(sourceScene));
                Assert.That(events, Is.Empty);
                ProbeEffect.exitGate.SetResult(true);
                var result = await task;
                Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded), result.ToString());
                Assert.That(events, Is.EqualTo(new[] { "Covered", "Unloaded", "Reveal" }));
            }
        }
        [UnityTest] public IEnumerator BusyIsImmediateAndDoesNotMutateSnapshot() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>(); var started = 0;
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started++, PrepareDestination = async (_, _, _) => await gate.Task });
                var first = SceneSdk.LoadAsync(target, Options).AsTask(); var snapshot = SceneSdk.Snapshot;
                var busy = SceneSdk.LoadAsync(independent, Options).AsTask(); Assert.That(busy.IsCompleted, Is.True); Assert.That((await busy).Code, Is.EqualTo(SceneCode.Busy));
                Assert.That(SceneSdk.Snapshot, Is.SameAs(snapshot)); Assert.That(started, Is.EqualTo(1));
                gate.SetResult(true); Assert.That((await first).Code, Is.EqualTo(SceneCode.Succeeded));
            }
        }
        [UnityTest] public IEnumerator ReloadCreatesNewInstanceAndAlreadyCurrentDoesNot() { return Run(Test());
            static async Task Test() {
                var initial = await SceneSdk.LoadAsync(target, Options); var first = initial.Value;
                Assert.That((await SceneSdk.LoadAsync(target, Options)).Code, Is.EqualTo(SceneCode.AlreadyCurrent));
                var second = await SceneSdk.ReloadAsync(Options); Assert.That(second.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(second.Value.Value, Is.Not.EqualTo(first.Value)); Assert.That(first.IsLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator IndependentAdditiveSurvivesReplacementAndUnloadsExactlyOnce() { return Run(Test());
            static async Task Test() {
                var active = SceneManager.GetActiveScene(); var shared = await SceneSdk.LoadAdditiveAsync(independent, Options);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active)); Assert.That(shared.Code, Is.EqualTo(SceneCode.Succeeded));
                var duplicate = await SceneSdk.LoadAdditiveAsync(independent, Options); Assert.That(duplicate.Code, Is.EqualTo(SceneCode.AlreadyLoaded)); Assert.That(duplicate.Value, Is.EqualTo(shared.Value));
                await SceneSdk.LoadAsync(target, Options); await SceneSdk.ReloadAsync(Options); Assert.That(shared.Value.IsLoaded, Is.True);
                Assert.That((await SceneSdk.UnloadAsync(SceneSdk.Current, Options)).Code, Is.EqualTo(SceneCode.NotReady));
                Assert.That((await SceneSdk.UnloadAsync(shared.Value, Options)).Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(shared.Value.IsLoaded, Is.False);
                Assert.That((await SceneSdk.UnloadAsync(shared.Value, Options)).Code, Is.EqualTo(SceneCode.NotReady));
            }
        }
        [UnityTest] public IEnumerator PrepareIsSequentialAndPrecedesNativeActivation() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>(); var order = new List<int>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, progress) => { order.Add(1); progress.Report(.5f); await gate.Task; order.Add(2); } });
                SceneSdk.Register(new SceneHooks { PrepareDestination = (_, _, _) => { order.Add(3); return UniTask.CompletedTask; } });
                var count = SceneManager.sceneCount; var task = SceneSdk.LoadAsync(target, Options).AsTask();
                Assert.That(SceneSdk.Snapshot.ResourceProgress, Is.EqualTo(.25f)); Assert.That(SceneManager.sceneCount, Is.EqualTo(count)); Assert.That(order, Is.EqualTo(new[] { 1 }));
                gate.SetResult(true); Assert.That((await task).Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(order, Is.EqualTo(new[] { 1, 2, 3 }));
            }
        }
        [UnityTest] public IEnumerator InvalidHookFractionFailsWithoutActivatingTarget() { return Run(Test());
            static async Task Test() {
                SceneSdk.Register(new SceneHooks { PrepareDestination = (_, _, progress) => { progress.Report(float.NaN); return UniTask.CompletedTask; } });
                var result = await SceneSdk.LoadAsync(target, Options); Assert.That(result.Code, Is.EqualTo(SceneCode.Failed)); Assert.That(result.Error.Exception, Is.InstanceOf<ArgumentOutOfRangeException>()); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator CancellationBeforeAcquisitionHasNoHooksOrNativeWork() { return Run(Test());
            static async Task Test() {
                var started = false; SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started = true });
                using var token = new CancellationTokenSource(); token.Cancel(); var count = SceneManager.sceneCount;
                await Canceled(SceneSdk.LoadAsync(target, Options, token.Token)); Assert.That(started, Is.False); Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
            }
        }
        [UnityTest] public IEnumerator CancellationAtCoveredDrainsGateAndRestoresSource() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource(); SceneSdk.Register(new SceneHooks { Covered = _ => token.Cancel() });
                await Canceled(SceneSdk.LoadAsync(target, Options, token.Token)); Assert.That(SceneSdk.Snapshot.Result.Code, Is.EqualTo(SceneCode.Canceled)); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False); Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator CancellationAfterCommitSettlesActualTarget() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource(); SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, _) => token.Cancel() });
                var result = await SceneSdk.LoadAsync(target, Options, token.Token); Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(SceneSdk.Snapshot.CancellationTooLate, Is.True); Assert.That(result.Value.IsLoaded, Is.True);
            }
        }
        [UnityTest] public IEnumerator CanceledIndependentUnloadPreservesCurrentAndBothInstances() { return Run(Test());
            static async Task Test() {
                using var token = new CancellationTokenSource();
                SceneSdk.Register(new SceneHooks { Covered = context => { if (context.Operation is SceneOperation.Unload) token.Cancel(); } });
                var shared = await SceneSdk.LoadAdditiveAsync(independent, Options);
                var current = SceneSdk.Current;
                await Canceled(SceneSdk.UnloadAsync(shared.Value, Options, token.Token));
                Assert.That(SceneSdk.Snapshot.Result.Code, Is.EqualTo(SceneCode.Canceled));
                Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(current.IsLoaded && shared.Value.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(current));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(current.Scene));
                Assert.That((await SceneSdk.UnloadAsync(shared.Value, Options)).Code, Is.EqualTo(SceneCode.Succeeded));
            }
        }
        [UnityTest] public IEnumerator IndependentUnloadExitFailurePreservesCurrent() { return Run(Test());
            static async Task Test() {
                var shared = await SceneSdk.LoadAdditiveAsync(independent, Options);
                var current = SceneSdk.Current;
                ProbeEffect.failExit = true;
                var result = await SceneSdk.UnloadAsync(shared.Value, Options);
                Assert.That(result.Code, Is.EqualTo(SceneCode.Failed));
                Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(current.IsLoaded && shared.Value.IsLoaded, Is.True);
                Assert.That(SceneSdk.Current, Is.EqualTo(current));
            }
        }
        [UnityTest] public IEnumerator ExitFailureDrainsNativeWithoutUnloadingSource() { return Run(Test());
            static async Task Test() {
                ProbeEffect.failExit = true; var result = await SceneSdk.LoadAsync(target, Options);
                Assert.That(result.Code, Is.EqualTo(SceneCode.Failed)); Assert.That(result.Error.Exception.Message, Does.Contain("exit failure")); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator EnterFailureRetainsVisualAndBlocksFurtherMutation() { return Run(Test());
            static async Task Test() {
                ProbeEffect.failEnter = true; var ended = false; SceneSdk.Register(new SceneHooks { TransitionEnded = (_, result) => { ended = true; Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.False); } });
                var result = await SceneSdk.LoadAsync(target, Options); Assert.That(result.Code, Is.EqualTo(SceneCode.Failed)); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.False); Assert.That(ended, Is.True);
                Assert.That((await SceneSdk.LoadAsync(independent, Options)).Code, Is.EqualTo(SceneCode.NotReady)); Assert.That(SceneSdk.Snapshot.ActualScenes.Any(handle => handle.Id == target && handle.IsLoaded), Is.True);
            }
        }
        [UnityTest] public IEnumerator ContinuousHoldsSourceThroughEnterAndNeverEmitsCovered() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; var covered = false;
                SceneSdk.Register(new SceneHooks { Covered = _ => covered = true });
                ProbeEffect.entering = context => { Assert.That(context.SourceHandle.IsLoaded, Is.True); Assert.That(context.TargetHandle.IsLoaded, Is.True); };
                var result = await SceneSdk.LoadAsync(target, Options); Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(covered, Is.False);
            }
        }
        [UnityTest] public IEnumerator UnloadFirstUsesCarrierAndRejectsContinuous() { return Run(Test());
            static async Task Test() {
                var options = new SceneOptions { Transition = prefab, MemoryPolicy = SceneMemoryPolicy.UnloadThenLoad };
                var result = await SceneSdk.LoadAsync(target, options); Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(SceneManager.GetSceneByName("Scene carrier").isLoaded, Is.False);
                ProbeEffect.continuous = true; result = await SceneSdk.LoadAsync(source, options); Assert.That(result.Code, Is.EqualTo(SceneCode.Failed));
            }
        }
        [UnityTest] public IEnumerator NotificationsInvokeRemainingObserversAndKeepActualUnloadedState() { return Run(Test());
            static async Task Test() {
                var cleanup = false; var ended = false;
                SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, _) => throw new InvalidOperationException("observer failed"), TransitionEnded = (_, _) => throw new InvalidOperationException("ended failed") });
                SceneSdk.Register(new SceneHooks { SourceUnloaded = (_, handle) => { Assert.That(handle.IsLoaded, Is.False); cleanup = true; }, TransitionEnded = (_, _) => ended = true });
                var result = await SceneSdk.LoadAsync(target, Options); Assert.That(result.Code, Is.EqualTo(SceneCode.Failed)); Assert.That(cleanup && ended, Is.True); Assert.That(result.Error.Exception, Is.InstanceOf<AggregateException>()); Assert.That(SceneSdk.Snapshot.TargetHandle.IsLoaded, Is.True);
            }
        }
        [UnityTest] public IEnumerator StartedFailureStopsNativeButStillEndsEveryObserver() { return Run(Test());
            static async Task Test() {
                var started = false; var ended = false;
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => throw new InvalidOperationException("started failure") });
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => started = true, TransitionEnded = (_, _) => ended = true });
                var count = SceneManager.sceneCount; var result = await SceneSdk.LoadAsync(target, Options);
                Assert.That(result.Code, Is.EqualTo(SceneCode.Failed)); Assert.That(started && ended, Is.True); Assert.That(SceneManager.sceneCount, Is.EqualTo(count)); Assert.That(SceneSdk.IsTransitioning, Is.False);
            }
        }
        [UnityTest] public IEnumerator AcquisitionFailureReturnsTheSettledResultAndObserverErrors() { return Run(Test());
            static async Task Test() {
                var original = new InvalidOperationException("started failed");
                var cleanup = new InvalidOperationException("ended failed");
                SceneSdk.Register(new SceneHooks { TransitionStarted = _ => throw original, TransitionEnded = (_, _) => throw cleanup });
                var result = await SceneSdk.LoadAsync(target, Options);
                Assert.That(SceneSdk.Snapshot.ResultPhase, Is.EqualTo(ScenePhase.Started));
                Assert.That(result, Is.SameAs(SceneSdk.Snapshot.Result));
                Assert.That(result.Error.Exception, Is.InstanceOf<AggregateException>());
                Assert.That(((AggregateException)result.Error.Exception).InnerExceptions, Is.EqualTo(new[] { original, cleanup }));
                Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True);
            }
        }
        [UnityTest] public IEnumerator RegistrationFreezesAndResetAllowsNewApp() { return Run(Test());
            static async Task Test() {
                await SceneSdk.LoadAsync(target, Options); Assert.Throws<InvalidOperationException>(() => SceneSdk.Register(new SceneHooks()));
                SceneRuntime.Reset(); Assert.DoesNotThrow(() => SceneSdk.Register(new SceneHooks()));
            }
        }
        [UnityTest] public IEnumerator DefaultFadeCompletesAtTimeScaleZero() { return Run(Test());
            static async Task Test() { Time.timeScale = 0; var result = await SceneSdk.LoadAsync(target); Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(SceneSdk.Snapshot.ReadyForInput, Is.True); }
        }
        [UnityTest] public IEnumerator PauseResumesFromVisibleValueAndKeepsInputBlocked() { return Run(Test());
            static async Task Test() {
                var task = SceneSdk.LoadAsync(target).AsTask();
                while (SceneSdk.Snapshot.Phase is not ScenePhase.Exiting) await Awaitable.NextFrameAsync();
                var effect = UnityEngine.Object.FindObjectsByType<PresetSceneEffect>(FindObjectsSortMode.None).Single();
                SceneClock.Pause(true); var value = effect.Coverage;
                for (var i = 0; i < 8; i++) await Awaitable.NextFrameAsync();
                Assert.That(effect.Coverage, Is.EqualTo(value)); Assert.That(SceneSdk.IsTransitioning, Is.True);
                SceneClock.Pause(false); Assert.That((await task).Code, Is.EqualTo(SceneCode.Succeeded));
            }
        }
        [UnityTest] public IEnumerator CurrentCannotBeLoadedAsIndependentDuplicate() { return Run(Test());
            static async Task Test() { Assert.That((await SceneSdk.LoadAdditiveAsync(source, Options)).Code, Is.EqualTo(SceneCode.NotReady)); }
        }
        [UnityTest] public IEnumerator SnapshotIsImmutableAndStableWhenNothingChanges() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, progress) => { progress.Report(.25f); progress.Report(.25f); await gate.Task; } });
                var task = SceneSdk.LoadAsync(target, Options).AsTask();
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
                var result = await SceneSdk.LoadAsync(target, Options);
                Assert.That(result.Code, Is.EqualTo(SceneCode.Failed));
                Assert.That(covered, Is.False);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Source.unity").isLoaded, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
            }
        }
        [UnityTest] public IEnumerator DelayedIndicatorDoesNotExtendPrepareOrEnter() { return Run(Test());
            static async Task Test() {
                var gate = new TaskCompletionSource<bool>();
                SceneSdk.Register(new SceneHooks { PrepareDestination = async (_, _, _) => await gate.Task });
                var task = SceneSdk.LoadAsync(target, Options).AsTask();
                var host = UnityEngine.Object.FindFirstObjectByType<SceneHost>();
                Assert.That(host.canvas.sortingOrder, Is.EqualTo(15000));
                var indicator = host.indicator.GetComponent<CanvasGroup>();
                Assert.That(indicator.alpha, Is.EqualTo(0));
                var until = Time.realtimeSinceStartup + .55f;
                while (Time.realtimeSinceStartup < until) await Awaitable.NextFrameAsync();
                Assert.That(indicator.alpha, Is.GreaterThan(.9f));
                gate.SetResult(true);
                Assert.That((await task).Code, Is.EqualTo(SceneCode.Succeeded));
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
                    var result = await SceneSdk.LoadAsync(SceneSdk.Current.Id == target ? source : target, new SceneOptions { Transition = effect });
                    Assert.That(result.Code, Is.EqualTo(SceneCode.Succeeded), name + ": " + result);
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
                    Assert.That(prepared.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(binding.Loading.alpha, Is.EqualTo(1));
                    Assert.That((await SceneRuntime.ActivateBoot(default)).Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(binding == null, Is.True); Assert.That(SceneSdk.Current.Id, Is.EqualTo(target));
                } finally { UnityEngine.Object.Destroy(exit.gameObject); }
            }
        }
        [UnityTest] public IEnumerator BootOwnsGateAcrossStepsAndSkipsDirectPlay() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true;
                var prepared = await SceneRuntime.PrepareBoot(source, target, prefab, default); Assert.That(prepared.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(SceneSdk.IsTransitioning, Is.True);
                Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False); Assert.That((await SceneSdk.LoadAsync(independent, Options)).Code, Is.EqualTo(SceneCode.Busy));
                await Awaitable.NextFrameAsync(); var activated = await SceneRuntime.ActivateBoot(default); Assert.That(activated.Code, Is.EqualTo(SceneCode.Succeeded)); Assert.That(SceneSdk.IsTransitioning, Is.False);
                var skipped = await SceneRuntime.PrepareBoot(loading, source, prefab, default); Assert.That(skipped.Reason, Is.EqualTo("NotStartedFromLoadingScene")); Assert.That(SceneSdk.Current.Id, Is.EqualTo(target));
            }
        }
        [UnityTest] public IEnumerator BootCancellationBetweenStepsDrainsBeforeEnded() { return Run(Test());
            static async Task Test() {
                ProbeEffect.continuous = true; using var token = new CancellationTokenSource(); var ended = new TaskCompletionSource<Result<SceneHandle, SceneCode>>();
                SceneSdk.Register(new SceneHooks { TransitionEnded = (_, result) => ended.SetResult(result) });
                await SceneRuntime.PrepareBoot(source, target, prefab, token.Token); token.Cancel();
                var result = await ended.Task; Assert.That(result.Code, Is.EqualTo(SceneCode.Canceled)); Assert.That(SceneSdk.IsTransitioning, Is.False); Assert.That(SceneManager.GetSceneByPath("Assets/SceneTests/Target.unity").isLoaded, Is.False);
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
            public override UniTask<RiseOn.Bootstrap.BootResult> ExecuteAsync(RiseOn.Bootstrap.BootContext context, CancellationToken token) {
                context.Begin(PendingStage.Decision); return decision.Task.AsUniTask();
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
                while (SceneSdk.Boot.Load.Result == null && Time.realtimeSinceStartup < deadline) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(SceneSdk.Boot.Load.Result, Is.Not.Null);
                for (var i = 0; i < 5; i++) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(SceneSdk.Current.Id, Is.EqualTo(source));
                Assert.That(SceneSdk.Boot.Activate.Result, Is.Null);
                Assert.That(harness.Completed.IsCompleted, Is.False);
                pending.decision.SetResult(RiseOn.Bootstrap.BootResult.Succeeded());
                deadline = Time.realtimeSinceStartup + 10;
                while (!harness.Completed.IsCompleted && Time.realtimeSinceStartup < deadline) { harness.Tick(); await Awaitable.NextFrameAsync(); }
                Assert.That(harness.Completed.IsCompleted, Is.True);
                Assert.That(SceneSdk.Boot.Activate.Result.Outcome, Is.EqualTo(RiseOn.Bootstrap.BootOutcome.Succeeded));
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