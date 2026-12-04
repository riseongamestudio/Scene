using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Scene {
    public enum SceneTransitionKind { Cover, Continuous }

    public abstract class SceneTransition : MonoBehaviour {
        [SerializeField] protected SceneIndicator indicator;
        public abstract SceneTransitionKind Kind { get; }
        public virtual bool SupportsUnloadFirst => false;
        public virtual bool IsCovered => false;
        public virtual bool CanRestoreSource => Kind is SceneTransitionKind.Cover;
        internal SceneIndicator Indicator => indicator;
        public virtual void Initialize(SceneContext context) { }
        public abstract Task ExitAsync(SceneContext context, CancellationToken token);
        public abstract Task EnterAsync(SceneContext context, CancellationToken token);
        public virtual Task RestoreAsync(SceneContext context) { return EnterAsync(context, CancellationToken.None); }
        public virtual void Release() { }
        protected void CheckAlive() {
            if (this == null || !isActiveAndEnabled) throw new InvalidOperationException("The scene transition was interrupted or disabled.");
        }
    }

    public abstract class SceneVisualBinding : MonoBehaviour { }

    public sealed class SceneContext {
        public long OperationId { get; internal set; }
        public SceneOperation Operation { get; internal set; }
        public SceneId Source { get; internal set; }
        public SceneId Target { get; internal set; }
        public SceneHandle SourceHandle { get; internal set; }
        public SceneHandle TargetHandle { get; internal set; }
        public Canvas Host { get; internal set; }
        public SceneVisualBinding SourceBinding { get; internal set; }
        public SceneVisualBinding TargetBinding { get; internal set; }
        public ScenePhase Phase { get; internal set; }
        public float ResourceProgress { get; internal set; }
        public float NativePrepareProgress { get; internal set; }
        public bool IsPaused => SceneClock.Paused;
    }
}