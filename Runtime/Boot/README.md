# Bootstrapper integration

[Back to overview](../../README.md)

Developers open Bootstrapper, click Create Scene Boot settings to create `Assets/RiseOn/Scene/Resources/RiseOnSceneBootSettings.asset`, and enable both Scene: prepare Home and Scene: present Home. Use only `RiseOn.Scene.SceneSdk` and this step pair; Bootstrapper coordinates steps without a separate scene pipeline/settings. Assign loading, initial destination (usually Home), and a BootLoadingExit prefab; put loading first in the effective build list for the loading-scene startup flow. The loading scene has exactly one SceneVisualBinding: a LoadingSceneBinding referencing the CanvasGroup containing art in that scene, with a background matching Home. Validation checks the saved scene asset and offers to open it for missing bindings/references. Do not add a black cover between loading and Home.

Load holds Started/input, awaits Prepare, exits to a waiting visual, and loads additively to 0.9 with activation held. The app owner retains context/handle/host. Developers mark SDK work needed before gameplay as Enabled and not Background in Bootstrapper. Activate uses RequiresBlockingSteps to create real dependencies on Load and all enabled non-background steps; After may remain empty. Inspect Activate's Required rows. If a blocking step depends back on Activate, validation reports Dependency cycle: remove that reverse predecessor or mark work intended after gameplay as Background. Scene does not reference SDK internals.

Activate requires Load and blocking steps: open the gate, activate + frame/layout, play the 200 ms Enter outro, adopt Home, unload exact loading, emit SourceUnloaded, then final frame/cleanup/Ended.

Ads.Launch can run between the steps; Ads/Boot wait for actual closure. Load Unity assets for intervening steps before the gate. Scene does not choose pacing/eligibility or interpret focus as ad dismissal. A typed routing step before Load calls SceneSdk.Boot.SetInitialDestination(Scenes.Tutorial) exactly once; it cannot change an already prepared target. Do not await BootSdk.Completed within a step.

Playing gameplay directly makes both steps return Skipped(NotStartedFromLoadingScene), adopts active as Current, and does not reload Home. Retry Load only after the previous owner settles; do not simulate a retry after irreversible handoff. Cancellation between steps drains native work and emits Ended after cleanup.

Core assembly RiseOn.Scene.Core has no Boot reference. Integration assembly RiseOn.Scene contains the SceneSdk facade + nested Boot and references Core and RiseOn.Bootstrapper. C# cannot split a nested partial type across assemblies; the integration facade preserves SceneSdk.Boot and avoids circular references. Consumers reference both RiseOn.Scene and RiseOn.Scene.Core.

Developers configure Load/Activate schedules in each Bootstrapper profile; SceneBootSettings holds only Loading, Home, and Loading exit. Profile validation requires both steps to be enabled and blocking together. Loading does not have to be first for all startup modes: Auto uses the actual first scene; direct gameplay preserves that scene and both steps return Skipped(NotStartedFromLoadingScene, postcondition: true).
