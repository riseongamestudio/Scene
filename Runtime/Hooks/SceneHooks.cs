using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using RiseOn.Core;

namespace RiseOn.Scene {
    public delegate UniTask ScenePrepare(SceneContext context, CancellationToken token, IProgress<float> progress);

    public sealed class SceneHooks {
        public ScenePrepare PrepareDestination { get; set; }
        public Action<SceneContext> TransitionStarted { get; set; }
        public Action<SceneContext> Covered { get; set; }
        public Action<SceneContext, SceneHandle> SourceUnloaded { get; set; }
        public Action<SceneContext, Result<SceneHandle, SceneCode>> TransitionEnded { get; set; }
    }

    internal sealed class SceneHookRegistry {
        private readonly List<Entry> entries = new();
        private bool frozen;
        internal IDisposable Register(SceneHooks hooks) {
            if (frozen) throw new InvalidOperationException("Register scene hooks once at AfterAssembliesLoaded, before the first request.");
            if (hooks == null) throw new ArgumentNullException(nameof(hooks));
            var entry = new Entry {
                prepare = Split(hooks.PrepareDestination), started = Split(hooks.TransitionStarted),
                covered = Split(hooks.Covered), unloaded = Split(hooks.SourceUnloaded), ended = Split(hooks.TransitionEnded)
            };
            entries.Add(entry);
            return entry;

            static T[] Split<T>(T value) where T : Delegate {
                if (value == null) return Array.Empty<T>();
                var list = value.GetInvocationList();
                var result = new T[list.Length];
                for (var i = 0; i < list.Length; i++) result[i] = (T)list[i];
                return result;
            }
        }
        internal void Freeze() { frozen = true; }
        internal async Task Prepare(SceneContext context, CancellationToken token) {
            var count = 0;
            foreach (var entry in entries) if (!entry.disposed) count += entry.prepare.Length;
            var fractions = new float[count];
            var index = 0;
            foreach (var entry in entries) {
                if (entry.disposed) continue;
                foreach (var prepare in entry.prepare) {
                    var slot = index++;
                    if (entry.disposed) continue;
                    var progress = new Fraction(value => {
                        SceneRuntime.CheckThread();
                        if (float.IsNaN(value) || float.IsInfinity(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value), "Hook fraction must be finite and in [0, 1].");
                        fractions[slot] = value;
                        var sum = 0f;
                        foreach (var fraction in fractions) sum += fraction;
                        context.ResourceProgress = sum / count; SceneRuntime.Publish(context);
                    });
                    try {
                        token.ThrowIfCancellationRequested();
                        await prepare(context, token, progress);
                        token.ThrowIfCancellationRequested();
                        progress.Report(1);
                    } finally { progress.Close(); }
                }
            }
            context.ResourceProgress = 1; SceneRuntime.Publish(context);
        }
        internal Exception NotifyStarted(SceneContext context) { return Notify(entry => entry.started, call => call(context)); }
        internal Exception NotifyCovered(SceneContext context) { return Notify(entry => entry.covered, call => call(context)); }
        internal Exception NotifyUnloaded(SceneContext context, SceneHandle source) { return Notify(entry => entry.unloaded, call => call(context, source)); }
        internal Exception NotifyEnded(SceneContext context, Result<SceneHandle, SceneCode> result) { return Notify(entry => entry.ended, call => call(context, result)); }
        private Exception Notify<T>(Func<Entry, T[]> select, Action<T> call) where T : Delegate {
            List<Exception> errors = null;
            foreach (var entry in entries) {
                foreach (var subscriber in select(entry)) {
                    if (entry.disposed) break;
                    try { call(subscriber); }
                    catch (Exception error) { (errors ??= new()).Add(error); }
                }
            }
            return errors == null ? null : errors.Count is 1 ? errors[0] : new AggregateException(errors);
        }
        private sealed class Entry : IDisposable {
            internal ScenePrepare[] prepare;
            internal Action<SceneContext>[] started, covered;
            internal Action<SceneContext, SceneHandle>[] unloaded;
            internal Action<SceneContext, Result<SceneHandle, SceneCode>>[] ended;
            internal bool disposed;
            public void Dispose() { SceneRuntime.CheckThread(); disposed = true; }
        }
        private sealed class Fraction : IProgress<float> {
            private Action<float> report;
            internal Fraction(Action<float> report) { this.report = report; }
            public void Report(float value) {
                if (report == null) throw new InvalidOperationException("The prepare hook has already settled.");
                report(value);
            }
            internal void Close() { report = null; }
        }
    }
}