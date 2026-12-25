# Changelog

This file follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Developers read it before upgrading the package.

## [6.0.2] - 2026-12-25

- A checkout that changes line endings, which Git does on Windows, no longer makes the generated catalog look edited or out of date. It stopped the build.

## [6.0.1] - 2026-12-23

- Every message that stops a build names the settings page and the button that fixes it.

## [6.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 9. What happens when the step fails is now chosen in the step's own settings on the Bootstrap page. By default the player is asked to try again.

## [5.0.0] - 2026-12-23

- **Breaking:** the settings fields "Effect View Custom" and "Status View Custom" are now "Custom Effect View" (`customEffectView`) and "Custom Status View" (`customStatusView`); assign them again.
- **Breaking:** needs RiseOn.Bootstrap 7, whose boot steps return `UniTask`.
- **Breaking:** `SceneTransition.ExitAsync` is `CoverAsync` and `EnterAsync` is `RevealAsync`, named for what the loading screen does.
- **Breaking:** `SceneSdk.Load/Reload/LoadAdditive/Unload` -> `LoadAsync/ReloadAsync/LoadAdditiveAsync/UnloadAsync`, returning `UniTask<Result<SceneHandle, SceneCode>>`; canceling before the change is committed throws `OperationCanceledException`.
- **Breaking:** `SceneResult` -> `Result<SceneHandle, SceneCode>` and `SceneOutcome` -> `SceneCode`; `Handle` -> `Value`, `Exception`/`Reason` -> `Error`. `Phase`, `ReadyForInput`, `CancellationTooLate` and `ActualScenes` are on `SceneSdk.Snapshot` (`ResultPhase` for the phase).
- **Breaking:** `SceneTransition.CoverAsync/RevealAsync/RestoreAsync` and the `PrepareDestination` hook return `UniTask`; `TransitionEnded` receives the result type above.
- The link to Bootstrap is the shared one, in the same place on every settings page.

## [4.0.8] - 2026-12-21

### Fixed

- Give the default black fade 300 ms in each direction, including the editor preview and the Fade preset. Keep custom prefab durations unchanged.
- Keep LoadThenUnload and additive preloading concurrent with visual entry. Unity activation stays locked until both entry and native preparation finish. Restore PrepareDestination before Covered and keep the destination render barrier before reveal.
- Measure fade time from the start of each animation. Count elapsed foreground time even on slow frames, without a frame-rate cap or a minimum hold.
- Verify activation at the native 0.9 preparation gate, source lifetime, delayed first render, and the first frame after an artificial stall.

## [4.0.7] - 2026-12-21

### Fixed

- Present the fully opaque cover before destination preparation, native loading or source unload. A fast load cannot shorten either animation. Only the hold depends on readiness.
- For Cover effects, the Covered notification now precedes PrepareDestination. Continuous effects can still load in parallel with activation held until the entry animation finishes.
- Add PlayMode coverage for a delayed entry, a blocked preparation step, parallel loading and a rendered destination before reveal.

## [4.0.6] - 2026-12-21

### Changed

- Replace the default scene status panel and stage text with a rounded progress bar containing a spinner and percentage. Keep the existing fade, delay, safe area and custom indicator overrides.
- Limit the transition clock to 1/30 second per frame so a loading stall cannot skip the default fade.
- Remove platform appearance queries and the native theme plug-in formerly used by the status panel.

## [4.0.5] - 2026-12-20

### Added

- Typed headless Scene settings creation and catalog preview/apply actions, using the official settings persistence and SceneBuild.Generate APIs without dialogs.
- Exact changed catalog/checkpoint file previews, no-op detection and expected-revision/output checks that include unsaved Build Profile and Scene authoring changes.
- Managed contract regression tests and a Unity-required official output/hash regression.

## [4.0.4] - 2026-12-19

### Changed

- Align the package manifest with the released Unity 6000.7 dependency closure and retain Core setup diagnostics.

## [4.0.0] - 2026-12-18

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.
- **Breaking:** Scene now requires Core 8.0.0, Transition 2.0.0 and Bootstrap 6.0.1. No compatibility aliases are provided.

### Changed

- Migration for `com.riseon.scene@4.0.0`: the package ID remains `com.riseon.scene`. Use namespace `RiseOn.Scene` and `SceneSdk`. Update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.


## [3.0.1] - 2026-12-12

### Fixed

- Scene operations complete in Unity batch mode, including `-nographics`, by waiting for two player-loop frames instead of an end-of-frame callback. Rendered sessions retain the next-frame/end-of-frame barrier.
- Crossfade reports an explicit error before scene work when no graphics device is available; it requires GPU capture.
- Runtime tests use the production frame barrier and cover default Cover Load and LoadAdditive completion.

## [3.0.0] - 2026-12-08

### Changed

- Developers configure boot schedules through Bootstrapper 4.0.0 profiles; the package declares defaults through `CreateDefaults()` and retains its own business settings.
- Consumers receive explicit errors when waiting before startup or when a profile disables a step; RiseOn dependencies match the versions verified in the local sandbox.

## [2.0.1] - 2026-12-07

### Changed

- Integrators install `com.riseon.utils` 5.1.3 or newer so settings renames (Preview/Refactor/Undo through CodeRename) run analysis with workstation GC and stay within the 60-second limit on the first run.
- Developers install Bootstrapper 3.1.0 or newer. Scene Activate automatically depends on every enabled, non-background step before handing over Home, including the default Consent step. Developers mark data needed before gameplay as blocking in Bootstrapper; validation reports a dependency cycle when a blocking step waits on Activate. The loading prefab retains a valid import format.

## [2.0.0] - 2026-12-06

### Changed

- Developers use `RiseOn.Scene.SceneSdk` and its single Scene Boot Load/Activate pair without disabling Bootstrapper's common steps. The BootStep contract is unchanged.
- Developers create Scene settings and Scene Boot settings with one button under `Assets/RiseOn/Scene/Resources`; project presets are created under `Assets/RiseOn/Scene/Presets`, and the catalog is generated under `Assets/RiseOn/Scene/Generated`.
- Developers remove build scenes with the shared IconButton/SdfIconType.X control and its Remove build scene tooltip; confirmation still describes the effect on callers.
- Developers can read the exact scope of Apply scene catalog, Refactor callers and apply catalog, and Revert last catalog and callers. Revert requests confirmation and preserves asset names and the build list. When leaving the page with build-list edits or a preview, choose Apply catalog and callers or Discard build list edits; Discard preserves scene assets and already applied files.
- Discard restores the global build list through `globalScenes` and every edited profile with its Override mode, including after switching profiles. Switching profiles alone is not an edit. Discard does not change the active profile or write the catalog.
- Developers install Utils 5.1.1 and Bootstrapper 3.0.0 or newer; Bootstrapper 3.0.0 is installed from the registry. Desktop/WebGL builds use configuration validation without a target restriction.

### Upgrade

- Developers move the old generated folder `Assets/Generated/RiseOn/Scene` to `Assets/RiseOn/Scene/Generated`, preserving `.meta` files, before applying the scene catalog to avoid duplicate assemblies/generated types.
- Developers move `RiseOnSceneSettings.asset` and `RiseOnSceneBootSettings.asset` from the old Resources folder to `Assets/RiseOn/Scene/Resources`, preserving `.meta` files. Tools do not move old files automatically.
- Developers upgrade Bootstrapper to 3.0.0, replace predecessors using its old facade with `RiseOn.Scene.SceneSdk.Boot.Load` / `.Activate`, and configure loading/destination scenes under the Scene owner.

## [1.1.1] - 2026-12-05

### Changed

- Editor maintainers use lowerCamelCase fields in catalog previews and their callers; Apply, refactor, and Revert retain the same workflow.
- Developers install Bootstrapper 2.0.0, released to the registry in the same round; Scene retains its two Boot steps.

## [1.1.0] - 2026-12-05

### Changed

- Developers apply the catalog explicitly. GUID-preserving renames support Preview renames / Refactor and Apply through Utils CodeRename / Revert for callers, generated code, and mapping. Apply blocks deletion/disabling of referenced scenes and stale previews.
- Developers using the default status view on an unsupported platform receive an explicit appearance error before view creation; they use a custom Status View Prefab on those platforms.
- Developers configure Effect View Prefab and Status View Prefab under Project Settings > RiseOn > Scene for passive views shown in real builds; presets/custom effects and the indicator retain uGUI.
- Players see light/dark surfaces and text in the default status view according to Android uiMode, iOS appearance, Windows app theme, or Editor skin. Status updates even when progress does not change. Artistic Fade and the failure safety cover retain the effect color and protective black, respectively.
- Developers can set Cover order outside the recommended 10000-19999 range; the default remains 15000. Validation rejects only values outside Canvas limits of -32768-32767.

### Upgrade

- Developers upgrade Utils to 5.0.0 or newer for CodeRename.Preview/Apply. Click Apply after build-list/profile edits and commit `ProjectSettings/RiseOnSceneNames.json` with generated code. Projects with an existing catalog recover mappings from its current GUID/member pairs before applying renames. SceneBuild.Generate retains its signature and now blocks renames that need a preview instead of breaking callers automatically.
- Developers retain existing prefabs, SceneIndicator.Render, and serialized configuration; the runtime API is unchanged. Artists assign a custom Status View Prefab to preserve their own art; the package does not theme that prefab.

## [1.0.0] - 2026-12-04

### Added

- GUID-based SceneId, exact handles, and generated Scenes from the effective Build Profile.
- Load, Reload, LoadAdditive, Unload, Busy, snapshots, and app hooks.
- Cover/Continuous, six presets, a gradient-mask shader, and a delayed indicator.
- BootLoadingExit, Transitions graph authoring, prefab presets, and custom effect samples.
- Two real Bootstrapper steps, a Scene settings owner, Project Settings, and validation.
- EditMode/native PlayMode tests, Odin gates, and template tooling.
- Analyzer RSC001 warns about native scene switching in assemblies using Scene and supports pragma suppression.

### Changed

- Pinned Transitions 1.0.0 and verified graph/Slide adapters against the released artifact.

### Fixed

- Operation acquisition failures preserve the correct phase, settled result, and all observer errors for callers.
- Wipe accepts a custom texture mask assigned by the artist.
- Mask previews release materials according to the EditMode lifecycle.
- Multicast Prepare awaits each subscriber in order with its own fraction/lifetime; notifications call every subscriber and aggregate errors.
- The indicator requires RectTransform/CanvasGroup; validation rejects prefabs missing required components.
- Continuous replacement retains input/blocker ownership through the frame barrier after SourceUnloaded, including Reload and Boot.
- BootLoadingExit validates LoadingSceneBinding/CanvasGroup in the saved loading scene; diagnostics open that exact scene.
- Boot Activate's separate token is linked with Load's token through commit/settlement.
- Current adopts the initial scene once. Requests reject Current/additive scenes removed outside the SDK before hooks/native work, preserving ownership.
- Restricted three preset getters to internal, indented Source beneath Directed pair, and moved the Settings helper into OnGUI.
