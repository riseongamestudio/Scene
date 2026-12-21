using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RiseOn.Scene {
    internal static class SceneRuntime {
        private sealed class Work {
            internal SceneContext context;
            internal SceneHost host;
            internal SceneNativeLoad load;
            internal SceneMemoryPolicy policy;
            internal CancellationToken token;
            internal CancellationTokenRegistration cancellation;
            internal bool committed, entered, bootContinuing;
            internal Exception observerError;
            internal Action<ScenePhase, float> bootProgress;
        }
        private static int thread;
        private static long sequence, version;
        private static SceneHookRegistry hooks = new();
        private static readonly Dictionary<SceneId, SceneHandle> additives = new();
        private static Work work;
        private static bool faulted, adoptedInitial;
        internal static SceneHandle Current { get; private set; }
        internal static bool IsTransitioning => work != null;
        internal static SceneSnapshot Snapshot { get; private set; } = new(0, null, null);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AdoptInitial() {
            if (work != null || adoptedInitial) return;
            var active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.isLoaded) {
                Current = new SceneHandle(active, SceneCatalog.Identify(active.path));
                adoptedInitial = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            thread = Thread.CurrentThread.ManagedThreadId;
            work?.cancellation.Dispose(); work = null;
            Current = default; additives.Clear(); hooks = new(); faulted = adoptedInitial = false;
            sequence = version = 0; Snapshot = new(0, null, null); SceneSettings.Clear(); SceneClock.Pause(false);
            SceneNative.ResetFrameBarrier();
        }
        internal static void CheckThread() {
            if (Thread.CurrentThread.ManagedThreadId != thread) throw new InvalidOperationException("Scene mutation and progress must run on the Unity thread.");
        }
        internal static IDisposable Register(SceneHooks registration) { CheckThread(); return hooks.Register(registration); }
        internal static void Publish(SceneContext context, SceneResult result = null) {
            var previous = Snapshot;
            if (previous.OperationId == context.OperationId && previous.Phase == context.Phase &&
                previous.SourceHandle == context.SourceHandle && previous.TargetHandle == context.TargetHandle &&
                previous.ResourceProgress == context.ResourceProgress && previous.NativePrepareProgress == context.NativePrepareProgress && previous.Result == result) return;
            Snapshot = new(++version, context, result);
            if (work?.context == context && context.Phase is ScenePhase.PreparingResources or ScenePhase.PreparingScene)
                work.bootProgress?.Invoke(context.Phase, context.Phase is ScenePhase.PreparingResources ? context.ResourceProgress : context.NativePrepareProgress);
        }
        private static void Phase(Work owner, ScenePhase phase) { owner.context.Phase = phase; Publish(owner.context); }
        private static SceneResult Result(SceneOutcome outcome, SceneHandle handle, string reason = null, Exception error = null, bool ready = true, bool late = false) {
            return new SceneResult(outcome, handle, work?.context.Phase ?? ScenePhase.Idle, reason, error, ready, late, SceneNative.Actual());
        }
        private static SceneResult Reject(CancellationToken token) {
            CheckThread();
            if (token.IsCancellationRequested) return Result(SceneOutcome.Canceled, Current, "Canceled before acquisition");
            if (work != null) {
                if (Debug.isDebugBuild) Debug.LogWarning("Scene request is Busy. Keep the first operation and fix the calling flow.\n" + Environment.StackTrace);
                return Result(SceneOutcome.Busy, Current, "Another scene operation owns the app");
            }
            AdoptInitial();
            var ownership = CheckOwnership();
            if (ownership != null) return ownership;
            if (faulted) return Result(SceneOutcome.NotReady, Current, "A previous operation has no valid input-ready visual", ready: false);
            return null;
        }
        private static SceneResult CheckOwnership() {
            if (!adoptedInitial) return Result(SceneOutcome.NotReady, default, "No active application scene", ready: false);
            if (!Current.IsLoaded) return Missing(Current, "Current");
            foreach (var pair in additives) {
                if (!pair.Value.IsLoaded) return Missing(pair.Value, "Independent additive");
            }
            return null;

            static SceneResult Missing(SceneHandle handle, string role) {
                return Result(SceneOutcome.NotReady, handle,
                    $"{role} scene {handle.Id} (exact handle {handle.Value}) was unloaded or invalidated outside SceneSdk. Use SceneSdk.Load/Reload/LoadAdditive/Unload for all scene changes.", ready: false);
            }
        }
        internal static Task<SceneResult> Request(SceneOperation operation, SceneId target, SceneHandle handle, SceneOptions options, CancellationToken token) {
            var rejected = Reject(token);
            if (rejected != null) return Task.FromResult(rejected);
            if (operation is SceneOperation.Reload) target = Current.Id;
            if (operation is SceneOperation.Load && target == Current.Id) return Task.FromResult(Result(SceneOutcome.AlreadyCurrent, Current));
            if (operation is SceneOperation.LoadAdditive && additives.TryGetValue(target, out var existing))
                return Task.FromResult(Result(SceneOutcome.AlreadyLoaded, existing));
            if (operation is SceneOperation.LoadAdditive && target == Current.Id)
                return Task.FromResult(Result(SceneOutcome.NotReady, Current, "Current is not an independent additive scene. Multi-instance loads are not exposed."));
            if (operation is SceneOperation.Load or SceneOperation.Reload && additives.ContainsKey(target))
                return Task.FromResult(Result(SceneOutcome.NotReady, Current, "The destination belongs to an independent additive handle. Unload it explicitly first."));
            if (operation is SceneOperation.Unload && (!handle.IsLoaded || !additives.TryGetValue(handle.Id, out var owned) || owned != handle))
                return Task.FromResult(Result(SceneOutcome.NotReady, handle, "Unload requires an exact independent additive handle"));
            try {
                if (operation is not SceneOperation.Unload) SceneCatalog.Path(target);
                var owner = Begin(operation, target, operation is SceneOperation.Unload ? handle : Current, options, token, out var failure);
                return failure != null ? Task.FromResult(failure) : Run(owner);
            } catch (Exception error) { return Task.FromResult(Result(SceneOutcome.Failed, Current, error.Message, error)); }
        }
        private static Work Begin(SceneOperation operation, SceneId target, SceneHandle source, SceneOptions options, CancellationToken token, out SceneResult failure) {
            failure = null;
            hooks.Freeze();
            var context = new SceneContext { OperationId = ++sequence, Operation = operation, Target = target, Source = source.Id, SourceHandle = source, Phase = ScenePhase.Started };
            if (operation is SceneOperation.Unload) { context.Target = Current.Id; context.TargetHandle = Current; }
            var (prefab, policy) = SceneSettings.Current.Resolve(context, options);
            var owner = new Work { context = context, policy = policy, token = token };
            work = owner;
            try {
                context.SourceBinding = SceneNative.Binding(source);
                owner.host = SceneHost.Create(context, prefab);
                if (policy is SceneMemoryPolicy.UnloadThenLoad && (owner.host.effect.Kind is not SceneTransitionKind.Cover || !owner.host.effect.SupportsUnloadFirst))
                    throw new InvalidOperationException("UnloadThenLoad requires a source-independent Cover transition.");
                Publish(context);
                var error = hooks.NotifyStarted(context);
                if (error != null) throw error;
                return owner;
            } catch (Exception error) {
                // Started observers may already own input; settle them even if a later observer fails.
                var result = Result(SceneOutcome.Failed, Current, error.Message, error);
                failure = Finish(owner, result, true);
                return null;
            }
        }
        private static async Task<SceneResult> Run(Work owner) {
            try {
                if (owner.context.Operation is SceneOperation.Unload) {
                    await Exit(owner, owner.token);
                    if (owner.host.effect.Kind is SceneTransitionKind.Continuous) {
                        await SceneNative.frameBarrier();
                        owner.context.TargetBinding = SceneNative.Binding(Current);
                        owner.token.ThrowIfCancellationRequested(); owner.committed = true;
                        await Enter(owner, CancellationToken.None);
                        await Unload(owner, owner.context.SourceHandle);
                        await SceneNative.frameBarrier();
                    } else {
                        owner.token.ThrowIfCancellationRequested(); owner.committed = true;
                        await Unload(owner, owner.context.SourceHandle); await SceneNative.frameBarrier();
                        await Enter(owner, CancellationToken.None);
                    }
                    additives.Remove(owner.context.Source);
                } else {
                    // Enter the loading presentation while the current scene is still intact.
                    // Cover effects own the entire viewport before any destination work begins.
                    var cover = owner.host.effect.Kind is SceneTransitionKind.Cover;
                    if (cover) await Exit(owner, owner.token);
                    owner.token.ThrowIfCancellationRequested();
                    await Prepare(owner);
                    if (owner.policy is SceneMemoryPolicy.UnloadThenLoad && owner.context.Operation is not SceneOperation.LoadAdditive) {
                        owner.token.ThrowIfCancellationRequested(); owner.committed = true;
                        // The persistent host is in DontDestroyOnLoad; a carrier prevents unloading Unity's last ordinary scene.
                        var carrier = SceneManager.CreateScene("Scene carrier");
                        try {
                            await Unload(owner, owner.context.SourceHandle);
                            StartNative(owner); await Prepared(owner); await Activate(owner);
                        } finally {
                            if (carrier.IsValid() && carrier.isLoaded && SceneManager.sceneCount > 1)
                                await SceneNative.Unload(new SceneHandle(carrier, default));
                        }
                    } else {
                        StartNative(owner);
                        // Continuous effects can overlap native loading. Activation stays gated
                        // even when Unity reaches 0.9 before the effect reaches its endpoint.
                        if (!cover) await Exit(owner, owner.token);
                        await Prepared(owner);
                        owner.token.ThrowIfCancellationRequested();
                        await Activate(owner);
                    }
                    await Complete(owner);
                }
                var result = Result(owner.observerError == null ? SceneOutcome.Succeeded : SceneOutcome.Failed,
                    owner.context.Operation is SceneOperation.Unload ? owner.context.SourceHandle : owner.context.TargetHandle,
                    error: owner.observerError, late: owner.committed && owner.token.IsCancellationRequested);
                return Finish(owner, result, true);
            } catch (Exception error) { return await Fail(owner, error); }
        }
        private static async Task Prepare(Work owner) {
            Phase(owner, ScenePhase.PreparingResources);
            await hooks.Prepare(owner.context, owner.token);
            owner.token.ThrowIfCancellationRequested();
        }
        private static void StartNative(Work owner) {
            owner.load = new SceneNativeLoad(owner.context.Target); Phase(owner, ScenePhase.PreparingScene);
        }
        private static async Task Prepared(Work owner) {
            Phase(owner, ScenePhase.PreparingScene);
            while (owner.load.operation.progress < .9f) {
                if (!owner.committed) owner.token.ThrowIfCancellationRequested();
                owner.context.NativePrepareProgress = owner.load.operation.progress / .9f; Publish(owner.context);
                await Awaitable.NextFrameAsync();
            }
            owner.context.NativePrepareProgress = 1; Publish(owner.context);
        }
        private static async Task Exit(Work owner, CancellationToken token) {
            Phase(owner, ScenePhase.Exiting);
            await owner.host.effect.ExitAsync(owner.context, token);
            EnsureEffect(owner);
            if (owner.host.effect.Kind is SceneTransitionKind.Cover) {
                if (!owner.host.effect.IsCovered) throw new InvalidOperationException("Cover Exit completed without a sealed visual endpoint.");
                // Submit the opaque endpoint before hooks, unloading or native work can stall rendering.
                await SceneNative.frameBarrier();
                token.ThrowIfCancellationRequested();
                EnsureEffect(owner);
                if (!owner.host.effect.IsCovered) throw new InvalidOperationException("The transition lost coverage before presentation.");
                Phase(owner, ScenePhase.Covered);
                var error = hooks.NotifyCovered(owner.context);
                if (error != null) throw error;
            }
        }
        private static void EnsureEffect(Work owner) {
            if (owner.host == null || owner.host.effect == null || !owner.host.effect.isActiveAndEnabled) throw new InvalidOperationException("The transition host or effect was lost.");
        }
        private static async Task Activate(Work owner) {
            Phase(owner, ScenePhase.Activating); await owner.load.Activate();
            owner.context.TargetHandle = owner.load.Handle;
            if (owner.context.Operation is not SceneOperation.LoadAdditive && !SceneManager.SetActiveScene(owner.context.TargetHandle.Scene))
                throw new InvalidOperationException("Unity rejected SetActiveScene for the destination instance.");
            Publish(owner.context);
        }
        private static async Task Complete(Work owner) {
            var additive = owner.context.Operation is SceneOperation.LoadAdditive;
            var cover = owner.host.effect.Kind is SceneTransitionKind.Cover;
            if (cover && !additive && !owner.committed) {
                owner.token.ThrowIfCancellationRequested(); owner.committed = true;
                await Unload(owner, owner.context.SourceHandle);
            }
            if (cover && !additive) Current = owner.context.TargetHandle;
            Phase(owner, ScenePhase.Rendering); await SceneNative.frameBarrier();
            owner.context.TargetBinding = SceneNative.Binding(owner.context.TargetHandle); Publish(owner.context);
            if (!cover) {
                owner.token.ThrowIfCancellationRequested();
                // A continuous handoff may irreversibly alter source visibility before native unload.
                owner.committed = true;
            }
            await Enter(owner, owner.committed ? CancellationToken.None : owner.token);
            if (!additive) {
                Current = owner.context.TargetHandle;
                if (!cover) {
                    if (owner.context.SourceHandle.IsLoaded) await Unload(owner, owner.context.SourceHandle);
                    await SceneNative.frameBarrier();
                }
            } else { owner.committed = true; additives[owner.context.Target] = owner.context.TargetHandle; }
        }
        private static async Task Enter(Work owner, CancellationToken token) {
            Phase(owner, ScenePhase.Entering);
            await owner.host.effect.EnterAsync(owner.context, token); EnsureEffect(owner); owner.entered = true;
            await SceneNative.frameBarrier();
        }
        private static async Task Unload(Work owner, SceneHandle source) {
            Phase(owner, ScenePhase.Unloading); await SceneNative.Unload(source);
            var error = hooks.NotifyUnloaded(owner.context, source);
            if (error != null) owner.observerError = Combine(owner.observerError, error);
        }
        private static async Task<SceneResult> Fail(Work owner, Exception error) {
            var failurePhase = owner.context.Phase;
            var restored = false;
            try {
                Phase(owner, ScenePhase.Settling);
                if (owner.load != null) {
                    // Never wait on an unload while the native activation gate is closed.
                    if (owner.host != null && owner.host.effect != null && !owner.host.effect.IsCovered) owner.host.SealFailureCover();
                    await owner.load.Activate(); owner.context.TargetHandle = owner.load.Handle;
                }
                if (!owner.committed && owner.context.SourceHandle.IsLoaded && owner.host != null && owner.host.effect != null && owner.host.effect.CanRestoreSource) {
                    if (owner.load != null && owner.context.TargetHandle.IsLoaded) await SceneNative.Unload(owner.context.TargetHandle);
                    if (owner.context.Operation is not SceneOperation.Unload) SceneManager.SetActiveScene(Current.Scene);
                    await SceneNative.frameBarrier();
                    await owner.host.effect.RestoreAsync(owner.context);
                    EnsureEffect(owner); await SceneNative.frameBarrier(); await owner.host.RevealRestoredSource(); restored = true;
                } else if (owner.committed && owner.context.TargetHandle.IsLoaded && owner.entered) {
                    Current = owner.context.TargetHandle; restored = true;
                }
            } catch (Exception cleanupError) { error = Combine(error, cleanupError); }
            if (!restored && owner.host != null) owner.host.SealFailureCover();
            if (owner.committed && owner.context.TargetHandle.IsLoaded && owner.context.Operation is not SceneOperation.LoadAdditive) Current = owner.context.TargetHandle;
            error = Combine(error, owner.observerError);
            var canceled = error is OperationCanceledException && !owner.committed && restored;
            var result = new SceneResult(canceled ? SceneOutcome.Canceled : SceneOutcome.Failed,
                owner.context.TargetHandle.IsLoaded ? owner.context.TargetHandle : Current, failurePhase, error.Message, error,
                restored, owner.committed && owner.token.IsCancellationRequested, SceneNative.Actual());
            return Finish(owner, result, restored);
        }
        private static SceneResult Finish(Work owner, SceneResult result, bool release) {
            owner.cancellation.Dispose(); owner.load?.Dispose();
            if (release && owner.host != null) {
                try { owner.host.Release(); }
                catch (Exception error) { result = new SceneResult(SceneOutcome.Failed, result.Handle, result.Phase, error.Message, Combine(result.Exception, error), false, result.CancellationTooLate, SceneNative.Actual()); release = false; }
            }
            faulted = !result.ReadyForInput;
            work = null;
            Phase(owner, ScenePhase.Finished); Publish(owner.context, result);
            var endedError = hooks.NotifyEnded(owner.context, result);
            if (endedError != null) {
                result = new SceneResult(SceneOutcome.Failed, result.Handle, result.Phase, endedError.Message, Combine(result.Exception, endedError), result.ReadyForInput, result.CancellationTooLate, SceneNative.Actual());
                if (work == null) Publish(owner.context, result);
            }
            return result;
        }
        private static Exception Combine(Exception first, Exception second) {
            return first == null ? second : second == null ? first : new AggregateException(first, second);
        }

        internal static async Task<SceneResult> PrepareBoot(SceneId loading, SceneId target, SceneTransition effect, CancellationToken token, Action<ScenePhase, float> progress = null) {
            var rejected = Reject(token); if (rejected != null) return rejected;
            if (Current.Id != loading) return Result(SceneOutcome.AlreadyCurrent, Current, "NotStartedFromLoadingScene");
            Work owner;
            try {
                SceneCatalog.Path(target); owner = Begin(SceneOperation.Boot, target, Current, new SceneOptions { Transition = effect }, token, out var failure);
                if (failure != null) return failure;
            }
            catch (Exception error) { return Result(SceneOutcome.Failed, Current, error.Message, error); }
            try {
                owner.bootProgress = progress;
                if (owner.host.effect.Kind is not SceneTransitionKind.Continuous) throw new InvalidOperationException("Boot requires BootLoadingExit or a Continuous effect; it must not add a new cover.");
                await Prepare(owner); await Exit(owner, token); StartNative(owner); await Prepared(owner);
                var unity = SynchronizationContext.Current;
                owner.cancellation = token.Register(() => unity.Post(_ => {
                    if (work != owner || owner.bootContinuing) return;
                    owner.bootContinuing = true;
                    _ = Fail(owner, new OperationCanceledException(token));
                }, null));
                return Result(SceneOutcome.Succeeded, default, "Prepared; activation gate remains owned");
            } catch (Exception error) { return await Fail(owner, error); }
        }
        internal static Task<SceneResult> ActivateBoot(CancellationToken token) {
            CheckThread();
            if (work == null || work.context.Operation is not SceneOperation.Boot || work.bootContinuing)
                return Task.FromResult(Result(SceneOutcome.NotReady, Current, "No prepared Boot operation"));
            var owner = work; owner.bootContinuing = true; owner.cancellation.Dispose();
            return Continue(owner, token);

            static async Task<SceneResult> Continue(Work owner, CancellationToken token) {
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(owner.token, token);
                owner.token = cancellation.Token;
                try {
                    owner.token.ThrowIfCancellationRequested();
                    var ownership = CheckOwnership();
                    if (ownership != null) throw new InvalidOperationException(ownership.Reason);
                    await Activate(owner); await Complete(owner);
                    return Finish(owner, Result(owner.observerError == null ? SceneOutcome.Succeeded : SceneOutcome.Failed, Current, error: owner.observerError, late: owner.token.IsCancellationRequested || token.IsCancellationRequested), true);
                } catch (Exception error) { return await Fail(owner, error); }
            }
        }
    }
}