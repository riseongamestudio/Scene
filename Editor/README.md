# Settings and build validation

[Back to overview](../README.md)

Developers configure Project Settings > RiseOn > Scene. Opening the page is read-only; Create saves project assets in Resources. Edits support Undo/DeferredSave. Choose the active Build Profile directly on the page; None edits global EditorBuildSettings. A profile uses BuildProfile.scenes only with an explicit override. The folded Build scenes header has a + SceneAsset picker and accepts Scene asset drops even while folded or empty, without an extra drop-hint row. Expanded rows support dragging, toggling, insertion drops and confirmed removal; First enables a scene and moves it to the front. Picker and drop insertion share duplicate filtering and the same Undo path.

Click **Apply scene catalog** to write the catalog from the effective list; asset/list/profile/Undo changes do not write generated code automatically. Duplicate/invalid input reports errors before writing. Keep `ProjectSettings/RiseOnSceneNames.json` in version control with generated code: the GUID → applied name mapping survives domain reloads. Upgraded projects without a mapping read names from the existing catalog and save the mapping on Apply.

Rename scenes while keeping `.meta`, then click **Preview renames** to inspect old/new names and all caller files. **Refactor callers and apply catalog** uses Core CodeRename by symbol and generates the catalog in the same transaction. Apply alone blocks renames. Strings/comments and unrelated same-name symbols remain unchanged. Deleting/disabling a referenced scene lists files and blocks Apply. Stale previews block writes. **Revert last catalog and callers** restores caller/generated/mapping bytes before the most recent Apply; the checkpoint lives in this machine's Library and never overwrites files edited after Apply. Revert leaves assets/build lists unchanged; undo those separately before building. Validation rejects stale catalogs; the applied API is preserved until an explicit action. The ChoiceFieldUtility/ChoiceSearchWindow drawer marks missing values red and accepts only enabled SceneAsset drops.

Custom build authors use the same effective list, call SceneBuild.Generate before compilation, and wait for Unity compilation. SceneBuild.Validate(finalScenePaths) checks output; BuildPlayerProcessor checks BuildPlayerOptions.scenes. Do not generate a different API late in prebuild and then run an old assembly.

Core setup diagnostics and its AI/CLI consumers collect Scene catalog and settings issues through the `scene` provider. Collection validates afresh without generating the catalog, changing the build list, or retaining settings callbacks. Requests for a different build target are rejected; switch the active target before requesting its diagnostics. Provider failures return a fixed public error without exception details.

Read-only validation checks the catalog, Scene order, overrides, durations, prefabs, and mask import/memory policy. It does not scan other packages' Canvases/layers. Boot fields are drawn only through IBootStepEditor in Bootstrap; Scene links to that page.

Preview uses a separate preview scene; Dispose restores the rest pose. Batch mode may not create a SettingsWindow: without captures, report pixel/theme/DPI/narrow-layout verification as unverified.
