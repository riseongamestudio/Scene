using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Scene.Tests {
    public class ProbeEffect : SceneTransition {
        internal static bool continuous, failExit, failEnter, interrupted;
        internal static Action<SceneContext> exiting, entering;
        internal static TaskCompletionSource<bool> exitGate;
        private bool covered;
        public override SceneTransitionKind Kind => continuous ? SceneTransitionKind.Continuous : SceneTransitionKind.Cover;
        public override bool SupportsUnloadFirst => !continuous;
        public override bool IsCovered => covered;
        public override bool CanRestoreSource => true;
        public override async UniTask CoverAsync(SceneContext context, CancellationToken token) {
            exiting?.Invoke(context);
            if (exitGate != null) await exitGate.Task;
            token.ThrowIfCancellationRequested();
            if (interrupted) { enabled = false; return; }
            if (failExit) throw new InvalidOperationException("exit failure");
            covered = !continuous;
        }
        public override UniTask RevealAsync(SceneContext context, CancellationToken token) {
            entering?.Invoke(context);
            if (failEnter) throw new InvalidOperationException("enter failure");
            covered = false; return UniTask.CompletedTask;
        }
        public override UniTask RestoreAsync(SceneContext context) { covered = false; return UniTask.CompletedTask; }
        internal static void ResetState() { continuous = failExit = failEnter = interrupted = false; exiting = entering = null; exitGate = null; }
    }
}