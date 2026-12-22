using System;
using System.Threading;
using RiseOn.Transition;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    public class TransitionSceneEffect : SceneTransition {
        [SerializeField] protected global::RiseOn.Transition.Transition shown = new();
        [SerializeField] protected Graphic cover;
        [SerializeField] protected float exitSeconds = .15f;
        [SerializeField] protected float enterSeconds = .2f;
        private float progress;
        public override SceneTransitionKind Kind => SceneTransitionKind.Cover;
        public override bool SupportsUnloadFirst => true;
        public override bool IsCovered => progress is 1 && cover != null && cover.isActiveAndEnabled;
        public override void Initialize(SceneContext context) {
            if (cover == null) throw new InvalidOperationException("Assign a full-viewport opaque Graphic in its shown rest pose. The graph must seal that viewport at Apply(1).");
            shown.Link(this); shown.Apply(1); shown.Apply(0); progress = 0;
        }
        public override UniTask CoverAsync(SceneContext context, CancellationToken token) {
            return SceneClock.Animate(this, progress, 1, exitSeconds, Apply, token);
        }
        public override UniTask RevealAsync(SceneContext context, CancellationToken token) {
            return SceneClock.Animate(this, progress, 0, enterSeconds, Apply, token);
        }
        private void Apply(float value) { CheckAlive(); shown.Apply(value); progress = value; }
        internal void Preview(float value) { shown.Apply(value); progress = value; }
        internal void ConfigureEditor(Graphic graphic, CanvasGroup group) {
            cover = graphic;
            shown = new global::RiseOn.Transition.Transition();
            shown.Add(group).Add(value => value.alpha, new MultiplicationModifier<CanvasGroup, float>(new ConstantSource<float>(0)));
        }
    }
}