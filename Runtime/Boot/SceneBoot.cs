using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Bootstrap;
using UnityEngine;

namespace RiseOn.Scene {
    public static partial class SceneSdk {
        public static class Boot {
            public static LoadStep Load { get; } = new();
            public static ActivateStep Activate { get; } = new();
            private static SceneId initial;
            private static bool routed, acquired, skipped;
            private static long session;
            public static void SetInitialDestination(SceneId destination) {
                SceneRuntime.CheckThread();
                if (routed || acquired || IsTransitioning) throw new InvalidOperationException("Choose the initial destination once, before Scene Boot Load acquires its operation.");
                if (destination.IsEmpty) throw new ArgumentException("Choose an enabled scene.", nameof(destination));
                initial = destination; routed = true;
            }
            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            private static void Reset() { initial = default; routed = acquired = skipped = false; session = 0; SceneBootSettings.Clear(); }

            public enum LoadStage { Resources, Load }
            public enum ActivateStage { Present }
            public class LoadStep : BootStep {
                public override BootStepSettings CreateDefaults() {
                    var value = new BootStepSettings { Enabled = false, Options = FailurePopup() };
                    value.Stages.Add(new("Resources", "Preparing resources")); value.Stages.Add(new("Load", "Preparing Home")); return value;
                }
                public override IEnumerable<string> ValidateProfile(BootStepSettings settings, Func<BootStep, BootStepSettings> find) {
                    var other = find(Activate);
                    if (other == null || settings.Enabled != other.Enabled) yield return "Enable both Scene Load and Activate, or disable both in this profile.";
                    if (settings.Enabled && (settings.Background || other?.Background is true)) yield return "Scene Boot steps must be blocking.";
                }
                public override string Name => "Scene: prepare Home";
                public override string Lane => "SceneQueue";
                public override bool CanRetry => true;
                public override void Declare(BootDeclaration declaration) { declaration.Stages<LoadStage>(); }
                public override IEnumerable<string> Validate() {
                    var settings = SceneBootSettings.Current;
                    if (settings.loading.IsEmpty || settings.destination.IsEmpty || settings.loading == settings.destination) yield return "Choose different enabled loading and Home scenes.";
                    if (settings.loadingExit == null || settings.loadingExit.Kind is not SceneTransitionKind.Continuous) yield return "Choose BootLoadingExit or a Continuous loading exit prefab.";
                }
                public override async UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
                    context.Begin(LoadStage.Resources);
                    if (IsTransitioning) return Failure("Prepare", new InvalidOperationException("An earlier Scene operation has not settled. Retry after cleanup."));
                    session = context.Session; acquired = true;
                    var settings = SceneBootSettings.Current;
                    var stage = LoadStage.Resources;
                    var result = await SceneRuntime.PrepareBoot(settings.loading, routed ? initial : settings.destination, settings.loadingExit, token, (phase, fraction) => {
                        var next = phase is ScenePhase.PreparingResources ? LoadStage.Resources : LoadStage.Load;
                        if (next != stage) { stage = next; context.Begin(stage); }
                        context.Progress(fraction);
                    });
                    skipped = result.Reason is "NotStartedFromLoadingScene";
                    if (skipped) return BootResult.Skipped("NotStartedFromLoadingScene", true);
                    if (result.Code is SceneCode.Succeeded) { context.Progress(1); return BootResult.Succeeded(); }
                    return Convert(result, result.ReadyForInput && !IsTransitioning);
                }
            }
            public class ActivateStep : BootStep {
                public override BootStepSettings CreateDefaults() { var value = new BootStepSettings { Enabled = false, Options = FailurePopup() }; value.Stages.Add(new("Present", "Opening Home")); return value; }
                public override string Name => "Scene: present Home";
                public override void Declare(BootDeclaration declaration) { declaration.Requires(Load); declaration.RequiresBlockingSteps(); declaration.Stages<ActivateStage>(); }
                public override async UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
                    context.Begin(ActivateStage.Present);
                    if (context.Session != session) return Failure("Present", new InvalidOperationException("Scene preparation belongs to another Boot session."));
                    if (skipped) return BootResult.Skipped("NotStartedFromLoadingScene", true);
                    var result = await SceneRuntime.ActivateBoot(token);
                    return Convert(result);
                }
            }
            // There is no game behind a Home that did not open, so the popup only offers what can still help.
            private static BootFailureOptions FailurePopup() => new() {
                OnFailure = BootFailureAction.AskPlayer, Title = "The game could not open", Message = "If trying again does not help, close the game and open it again.", ContinueText = "OK"
            };
            private static BootResult Convert(SceneReport result, bool retry = false) {
                return result.Code switch {
                    SceneCode.Succeeded => BootResult.Succeeded(),
                    SceneCode.Canceled => BootResult.Canceled(result.Reason ?? "Scene operation canceled"),
                    _ => Failure(result.Phase.ToString(), result.Exception ?? new InvalidOperationException(result.Reason ?? result.Code.ToString()), retry)
                };
            }
            private static BootResult Failure(string phase, Exception error, bool retry = false) {
                return BootResult.Failed(new BootFailure("RiseOn.Scene", "SceneOperationFailed", phase, "Scene could not open", error.Message, retry, exception: error));
            }
        }
    }
}