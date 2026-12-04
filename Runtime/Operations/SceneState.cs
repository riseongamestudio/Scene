using System;
using System.Collections.Generic;

namespace RiseOn.Scene {
    public enum SceneOutcome { Succeeded, AlreadyCurrent, AlreadyLoaded, Busy, NotReady, Canceled, Failed }
    public enum SceneOperation { Load, Reload, LoadAdditive, Unload, Boot }
    public enum ScenePhase { Idle, Started, PreparingResources, Exiting, PreparingScene, Covered, Activating, Rendering, Entering, Unloading, Settling, Finished }
    public enum SceneMemoryPolicy { LoadThenUnload, UnloadThenLoad }

    public sealed class SceneResult {
        public SceneOutcome Outcome { get; }
        public SceneHandle Handle { get; }
        public ScenePhase Phase { get; }
        public Exception Exception { get; }
        public string Reason { get; }
        public bool ReadyForInput { get; }
        public bool CancellationTooLate { get; }
        public IReadOnlyList<SceneHandle> ActualScenes { get; }
        internal SceneResult(SceneOutcome outcome, SceneHandle handle, ScenePhase phase, string reason, Exception exception, bool ready, bool late, SceneHandle[] actual) {
            Outcome = outcome; Handle = handle; Phase = phase; Reason = reason; Exception = exception;
            ReadyForInput = ready; CancellationTooLate = late; ActualScenes = Array.AsReadOnly(actual);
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
        public SceneResult Result { get; }
        internal SceneSnapshot(long version, SceneContext context, SceneResult result) {
            Version = version; OperationId = context?.OperationId ?? 0; Operation = context?.Operation ?? default;
            Phase = context?.Phase ?? ScenePhase.Idle; Source = context?.Source ?? default; Target = context?.Target ?? default;
            SourceHandle = context?.SourceHandle ?? default; TargetHandle = context?.TargetHandle ?? default;
            ResourceProgress = context?.ResourceProgress ?? 0; NativePrepareProgress = context?.NativePrepareProgress ?? 0; Result = result;
        }
    }

    public sealed class SceneOptions {
        public SceneTransition Transition { get; set; }
        public SceneMemoryPolicy? MemoryPolicy { get; set; }
    }
}