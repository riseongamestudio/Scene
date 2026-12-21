using System;
using System.Threading;
using System.Threading.Tasks;
using LitMotion;
using UnityEngine;

namespace RiseOn.Scene {
    internal static class SceneClock {
        internal static bool Paused { get; private set; }
        private static int epoch;
        // LitMotion retains each dispatcher's storage in its global registry; reuse one bounded storage across transitions.
        private static readonly ManualMotionDispatcher dispatcher = new();
        private static int running, frame = -1;
        internal static void Pause(bool paused) { if (Paused != paused) epoch++; Paused = paused; }
        internal static async Task Animate(MonoBehaviour owner, float from, float to, float seconds, Action<float> apply, CancellationToken token) {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            var completed = false;
            var observed = epoch;
            Exception visualError = null;
            var motion = LMotion.Create(from, to, seconds).WithScheduler(dispatcher.Scheduler)
                .WithOnComplete(() => completed = true).Bind(value => { try { apply(value); } catch (Exception error) { visualError = error; } });
            running++;
            try {
                dispatcher.Update(0);
                while (motion.IsActive()) {
                    token.ThrowIfCancellationRequested();
                    if (owner == null || !owner.isActiveAndEnabled) throw new InvalidOperationException("Scene animation was interrupted.");
                    await Awaitable.NextFrameAsync(token);
                    if (frame != Time.frameCount) {
                        frame = Time.frameCount;
                        // A load hitch must not consume an entire fade in the first rendered frame.
                        if (!Paused && epoch == observed) dispatcher.Update(Mathf.Min(Time.unscaledDeltaTime, 1f / 30f));
                    }
                    observed = epoch;
                    if (visualError != null) throw visualError;
                }
                if (!completed) throw new InvalidOperationException("Scene animation was canceled before its endpoint.");
                token.ThrowIfCancellationRequested();
                apply(to);
            } finally { if (motion.IsActive()) motion.Cancel(); if (--running is 0) dispatcher.Reset(); }
        }
    }
}