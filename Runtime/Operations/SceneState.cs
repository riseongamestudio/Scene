using System;
using System.Collections.Generic;
using RiseOn.Core;

namespace RiseOn.Scene {
    /// <summary>Succeeded, AlreadyCurrent and AlreadyLoaded are successes; the rest are failures.</summary>
    public enum SceneCode { Succeeded, AlreadyCurrent, AlreadyLoaded, Busy, NotReady, Canceled, Failed }
    public enum SceneOperation { Load, Reload, LoadAdditive, Unload, Boot }
    public enum ScenePhase { Idle, Started, PreparingResources, Exiting, PreparingScene, Covered, Activating, Rendering, Entering, Unloading, Settling, Finished }
    public enum SceneMemoryPolicy { LoadThenUnload, UnloadThenLoad }

    // Everything the runtime knows about one request; callers get Result, the rest is read from the snapshot.
    internal sealed class SceneReport {
        internal SceneCode Code { get; }
        internal SceneHandle Handle { get; }
        internal ScenePhase Phase { get; }
        internal Exception Exception { get; }
        internal string Reason { get; }
        internal bool ReadyForInput { get; }
        internal bool CancellationTooLate { get; }
        internal IReadOnlyList<SceneHandle> ActualScenes { get; }
        private Result<SceneHandle, SceneCode> result;
        internal SceneReport(SceneCode code, SceneHandle handle, ScenePhase phase, string reason, Exception exception, bool ready, bool late, SceneHandle[] actual) {
            Code = code; Handle = handle; Phase = phase; Reason = reason; Exception = exception;
            ReadyForInput = ready; CancellationTooLate = late; ActualScenes = Array.AsReadOnly(actual);
        }
        internal Result<SceneHandle, SceneCode> ToResult(SceneOperation operation) {
            return result ??= Code is SceneCode.Succeeded or SceneCode.AlreadyCurrent or SceneCode.AlreadyLoaded
                ? Result<SceneHandle, SceneCode>.Success(Handle, Code)
                : Result<SceneHandle, SceneCode>.Failure(Code, new ResultError(operation is SceneOperation.Boot ? "Boot" : operation + "Async", Message(this), exception: Exception));

            static string Message(SceneReport report) {
                if (!string.IsNullOrWhiteSpace(report.Reason)) return report.Reason;
                return string.IsNullOrWhiteSpace(report.Exception?.Message) ? "The scene operation failed." : report.Exception.Message;
            }
        }
    }

    public sealed class SceneSnapshot {
        public long Version { get; }
        public long OperationId { get; }
        public SceneOperation Operation { get; }
        public ScenePhase Phase { get; }
        public SceneId Source { get; }
        public SceneId Target { get; }
        public SceneHandle SourceHandle { get; }
        public SceneHandle TargetHandle { get; }
        public float ResourceProgress { get; }
        public float NativePrepareProgress { get; }
        private readonly SceneReport report;
        /// <summary>Null while the operation runs.</summary>
        public Result<SceneHandle, SceneCode> Result => report?.ToResult(Operation);
        /// <summary>The phase the operation ended or failed in.</summary>
        public ScenePhase ResultPhase => report?.Phase ?? ScenePhase.Idle;
        /// <summary>False while an operation runs, and after a failure that left no usable visual (later requests return NotReady).</summary>
        public bool ReadyForInput => report?.ReadyForInput ?? false;
        /// <summary>Cancellation arrived after the change was committed, so the operation finished.</summary>
        public bool CancellationTooLate => report?.CancellationTooLate ?? false;
        public IReadOnlyList<SceneHandle> ActualScenes => report?.ActualScenes ?? Array.Empty<SceneHandle>();
        internal bool Holds(SceneReport other) { return report == other; }
        internal SceneSnapshot(long version, SceneContext context, SceneReport report) {
            Version = version; OperationId = context?.OperationId ?? 0; Operation = context?.Operation ?? default;
            Phase = context?.Phase ?? ScenePhase.Idle; Source = context?.Source ?? default; Target = context?.Target ?? default;
            SourceHandle = context?.SourceHandle ?? default; TargetHandle = context?.TargetHandle ?? default;
            ResourceProgress = context?.ResourceProgress ?? 0; NativePrepareProgress = context?.NativePrepareProgress ?? 0; this.report = report;
        }
    }

    public sealed class SceneOptions {
        public SceneTransition Transition { get; set; }
        public SceneMemoryPolicy? MemoryPolicy { get; set; }
    }
}