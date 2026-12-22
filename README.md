# RiseOn Scene

Load Unity scenes by SceneId, retain exact instances, and coordinate Cover and Continuous transitions. Developers configure the build list, effects, and overrides in **Project Settings > RiseOn > Scene**.

Package `com.riseon.scene`, namespace `RiseOn.Scene`. The package owns one Current scene and independent additive scenes; the game owns routing, saves, cameras, audio, and its input gateway.

Scene operations complete in batch mode, with graphics or `-nographics`; effects that require GPU capture need a graphics device.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [Startup profiles](#startup-profiles)
- [License](#license)

## Requirements

| Dependency | Version | Installation | Purpose |
|---|---|---|---|
| Unity | 6000.7.0f1 | Unity Hub | Build Profile, additive scene API, and frame barrier |
| Odin Inspector | Licensed SDK | Install manually from the Asset Store | Required by every RiseOn assembly; only Requirements diagnostics compile without it |
| `com.riseon.core` | 8.0.0 | Automatic, `package.json`, RiseOn registry | Settings controls, Undo, deferred save, and CodeRename |
| `com.riseon.transition` | 2.0.2 | Automatic, `package.json`, RiseOn registry | Graph authoring, rest pose, mixer, and Slide Offset |
| `com.riseon.bootstrap` | 6.0.2 | Automatic, `package.json`, RiseOn registry | Assembly facade and two Boot steps |
| `com.annulusgames.lit-motion` | 2.0.2 | Automatic, `package.json`, OpenUPM | Unscaled scalar clock, paused while the app is in the background |
| `com.unity.ugui` | 2.7.0 | Automatic, `package.json`, Unity Registry | Canvas, Graphic, and indicator |
| `com.unity.modules.screencapture` | 1.0.0 | Unity module, `package.json` | One GPU snapshot for Crossfade |
| `com.unity.modules.imgui` | 1.0.0 | Unity module, `package.json` | Project Settings |

Automatic installation means Package Manager resolves dependency versions from the project's registries, including when installing by Git URL. Developers install Bootstrap 6.0.2 or newer from the RiseOn registry; developers working on dependencies together can explicitly use file: references in a test project's manifest.

## Installation

Developers add these registries and dependency to `Packages/manifest.json`:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames", "com.cysharp"] }
  ],
  "dependencies": { "com.riseon.scene": "4.0.8" }
}
```
<!-- /riseon:self-install -->

Install from the registry using the configuration above. Git URL: `https://github.com/riseongamestudio/Scene.git`; local: `"com.riseon.scene": "file:<checkout folder>/Scene"`. Git installations still resolve versioned dependencies from the registry; indirect RiseOn dependencies include Serialization and Core.LitMotion. Release maintainers read [CONTRIBUTING](https://github.com/riseongamestudio/Scene/blob/main/CONTRIBUTING.md).

## Overview

`Scenes` is generated in `Assets/RiseOn/Scene/Generated` from enabled scenes in the effective Build Profile. GUIDs preserve identity when moving or renaming assets with their `.meta` files. Developers click **Apply scene catalog** to generate the catalog. For scene renames, use **Preview renames → Refactor callers and apply catalog** to update the exact caller symbols and generated API together. The package stores applied names by GUID in `ProjectSettings/RiseOnSceneNames.json`; asset, list, or profile changes do not trigger generation. **Revert last catalog and callers** restores callers, catalog, and mapping from the most recent Apply on this machine; asset names and the build list stay as they are and must be undone separately. Revert rejects files edited after Apply. Duplicate identifiers report both assets as an error; no aliases or numbered names are created. The SceneId Inspector provides a dropdown and accepts enabled SceneAsset drag-and-drop.

Developers leaving the page with build-list edits or a rename preview must choose **Apply catalog and callers** or **Discard build list edits**. Discard restores the global list captured when the page opened and each profile captured on its first edit, including Override mode. Merely switching profiles is not an edit. Discard preserves the active profile and does not undo scene asset names, files already applied, or transition settings; undo those separately.

A request acquires ownership before its first await; overlapping requests return **Busy immediately**. Prepare is awaited before native loading holds activation. Cover emits Covered only when fully opaque, then unloads the source underneath it. Continuous retains the source until RevealAsync hands over and does not emit Covered. Developers check `IsSuccess` and `Code` of the awaited result; `SceneSdk.Snapshot` keeps what else is known about the last operation: `ResultPhase`, `ReadyForInput`, `CancellationTooLate` and `ActualScenes`.

Scene's Screen Space Overlay Canvas defaults to sortingOrder **15000**, in the **10000–19999** range, configurable on the Scene page. The [shared convention](https://github.com/riseongamestudio/PackageTemplate/blob/main/CONTRIBUTING.md#sorting-order) belongs to PackageTemplate. The pointer blocker does not replace the input gateway: the app/UI uses Started/Ended to gate polling, Input Actions, and Back. For failures with ReadyForInput=false, acquire an error lock before releasing the transition lock.

The default loading screen fades in over **300 ms** and fades out over **300 ms** with linear easing. The clock measures elapsed foreground time from the start of the animation, independently of the load and game time scale. The minimum hold and indicator display are both **0**. After **350 ms** of waiting, a compact progress bar with an inline spinner and percentage fades in over **100 ms**; the destination render barrier precedes reveal. Durations are design choices informed by [Material motion tokens](https://m3.material.io/styles/motion/easing-and-duration/tokens-specs); the indicator delay is a UX choice without a benchmark. There is no ETA or timeout-based success.

### Loading screen phases

1. **Enter** keeps the current scene intact while the loading screen animates in. LoadThenUnload and additive loads prepare the destination in parallel with the animation, with activation held. UnloadThenLoad retains the source through entry and unloads it under the opaque cover.
2. **Stay** waits for the remaining work. Activation waits for both visual entry and native readiness. There is no extra hold timer.
3. **Exit** reveals the destination after activation and its first render barrier. Both animations use their configured durations regardless of load speed.

An effect implements two callbacks: `CoverAsync` runs the Enter phase and `RevealAsync` the Exit phase.

## Quick start

1. Drag scenes into the build list, enable/disable them, choose First, or reorder in **Order and enable scenes**. The page identifies the global list/profile override. Click **Apply scene catalog** after list/profile edits; use **Preview renames → Refactor callers and apply catalog** for renames. Preview lists callers before writing; deleting/disabling a referenced scene lists the caller files and blocks Apply until they are fixed.
2. Games using the package call SceneSdk on the Unity thread for scene changes. Warning **RSC001** suggests replacements for `LoadScene` / `LoadSceneAsync` / `SetActiveScene` / `UnloadScene` / `UnloadSceneAsync` (all overloads, aliases, and method groups) in assemblies referencing `RiseOn.Scene` or `RiseOn.Scene.Core`; the package's own assemblies are exempt. Disable locally with `#pragma warning disable RSC001`, then restore with `#pragma warning restore RSC001`.

If Current or an additive handle is removed outside the SDK, requests fail with `SceneCode.NotReady`, and a message naming the GUID and exact handle, before Started/native work. Developers fix the scene call flow; the package retains ownership to expose the error and does not adopt another active scene or load a replacement.

```csharp
using RiseOn.Scene;

var result = await SceneSdk.LoadAsync(Scenes.Gameplay);
if (!result.IsSuccess) { Debug.LogWarning(result); return; }
await SceneSdk.ReloadAsync();
var shared = await SceneSdk.LoadAdditiveAsync(Scenes.SharedWorld);
if (shared.IsSuccess) await SceneSdk.UnloadAsync(shared.Value);
```

3. Select Effect View Custom/Status View Custom and Cover order in Project Settings > RiseOn > Scene (default 15000, recommended cover range 10000–19999; editable within Canvas limits). Drawing-only views use uGUI; custom status prefabs replace the built-in progress bar. Scene creates no EventSystem; the pointer blocker needs the game's EventSystem/module, and the game gates raw input. Default Fade works immediately. Click Create Scene settings to save `Assets/RiseOn/Scene/Resources/RiseOnSceneSettings.asset`. Click Create Scene Boot settings under the Scene owner on the Bootstrap page to save `RiseOnSceneBootSettings.asset` in the same Resources folder. Choose a [preset](Runtime/Transitions/Assets/Presets); **Create effect presets** creates editable project copies in `Assets/RiseOn/Scene/Presets`. Priority is request → directed pair → target → default; pure Unload uses source → default.
4. Artists and effect authors read [authoring](Runtime/Transitions/README.md), duplicate a prefab, or import [Custom Effects](Samples~/CustomEffects/README.md) in Package Manager.
5. Enable the single pair `RiseOn.Scene.SceneSdk.Boot.Load` / `.Activate` in Bootstrap and assign LoadingSceneBinding and BootLoadingExit. Scene owns the scene API, loading, and destination; Bootstrap only coordinates steps and has no separate scene facade/step pair. Home loads under the loading scene, which leaves after readiness. See [Boot](Runtime/Boot/README.md).

The game authors Continuous targets so they are not initially visible and manages cameras/listeners/EventSystems and asynchronous readiness. Scene does not hide roots or wait for asynchronous Start. In rendered sessions the engine barrier uses next-frame plus end-of-frame; batch mode uses two next-frame waits. Batch tests do not prove GPU/display behavior or absence of flashes.

## Components

| Component | Reader and responsibility |
|---|---|
| [Identity](Runtime/Identity/README.md) | Developers using SceneId and generated Scenes |
| [Operations](Runtime/Operations/README.md) | Developers handling results, cancellation, and lifetime |
| [Hooks](Runtime/Hooks/README.md) | Authors of app-lifetime packages |
| [Transition](Runtime/Transitions/README.md) | Artists and effect authors |
| [Boot](Runtime/Boot/README.md) | Developers coordinating startup/native ads |
| [Editor](Editor/README.md) | Developers configuring settings/custom builds |
| [Tests](Tests/README.md) | Testers running batch mode and interpreting its limits |

## Change log

Developers upgrading the package read [CHANGELOG.md](CHANGELOG.md).

## Startup profiles

Developers configure enabled/disabled, blocking/background, predecessors, weight, text, error action, and slow thresholds per profile in **Project Settings > RiseOn > Bootstrap**. The package declares `CreateDefaults()` and required dependencies; business settings remain in this package.

Auto starts boot once from the first scene by default (unassigned scenes use Default). To start explicitly, disable Auto and call `BootstrapSdk.Start(BootProfiles.Gameplay)` after applying profile keys; repeated calls with the same profile immediately return the same `BootRun`. Await `BootstrapSdk.WhenReady()` for blocking steps, or call `WhenReady()` on the package's BootStep to inspect its result. Waiting before startup or on a disabled step reports an explicit error; a different profile is rejected after startup. Snapshot/Report also show background steps.

## License

[MIT](LICENSE.md), RiseOn Game Studio.
