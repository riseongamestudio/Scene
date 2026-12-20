# Settings and build validation

[Back to overview](../README.md)

Developers configure Project Settings > RiseOn > Scene. Opening the page is read-only; Create saves project assets in Resources. Edits support Undo/DeferredSave. Choose the active Build Profile directly on the page; None edits global EditorBuildSettings. A profile uses BuildProfile.scenes only with an explicit override. The folded Build scenes header has a + SceneAsset picker and accepts Scene asset drops even while folded or empty, without an extra drop-hint row. Expanded rows support dragging, toggling, insertion drops and confirmed removal; First enables a scene and moves it to the front. Picker and drop insertion share duplicate filtering and the same Undo path.

Click **Apply scene catalog** to write the catalog from the effective list; asset/list/profile/Undo changes do not write generated code automatically. Duplicate/invalid input reports errors before writing. Keep `ProjectSettings/RiseOnSceneNames.json` in version control with generated code: the GUID → applied name mapping survives domain reloads. Upgraded projects without a mapping read names from the existing catalog and save the mapping on Apply.

Rename scenes while keeping `.meta`, then click **Preview renames** to inspect old/new names and all caller files. **Refactor callers and apply catalog** uses Core CodeRename by symbol and generates the catalog in the same transaction. Apply alone blocks renames. Strings/comments and unrelated same-name symbols remain unchanged. Deleting/disabling a referenced scene lists files and blocks Apply. Stale previews block writes. **Revert last catalog and callers** restores caller/generated/mapping bytes before the most recent Apply; the checkpoint lives in this machine's Library and never overwrites files edited after Apply. Revert leaves assets/build lists unchanged; undo those separately before building. Validation rejects stale catalogs; the applied API is preserved until an explicit action. The ChoiceFieldUtility/ChoiceSearchWindow drawer marks missing values red and accepts only enabled SceneAsset drops.

Custom build authors use the same effective list, call SceneBuild.Generate before compilation, and wait for Unity compilation. SceneBuild.Validate(finalScenePaths) checks output; BuildPlayerProcessor checks BuildPlayerOptions.scenes. Do not generate a different API late in prebuild and then run an old assembly.

Read-only validation checks the catalog, Scene order, overrides, durations, prefabs, and mask import/memory policy. It does not scan other packages' Canvases/layers. Boot fields are drawn only through IBootStepEditor in Bootstrap; Scene links to that page.

Preview uses a separate preview scene; Dispose restores the rest pose. Batch mode may not create a SettingsWindow: without captures, report pixel/theme/DPI/narrow-layout verification as unverified.

## Headless setup actions

On Unity 6000.7.0f1 with `ODIN_INSPECTOR_4_1`, discover the typed contracts with `unity command riseon actions --pack scene`. These actions accept only `{}`; unknown fields are rejected. They use the same official Scene APIs as the settings page, without opening UI or displaying dialogs.

| Action | Behavior |
|---|---|
| `scene.settings.ensure` | Save current Scene defaults/authoring at `Assets/RiseOn/Scene/Resources/RiseOnSceneSettings.asset` if no persisted settings exist. Existing settings are a no-op; an unrelated asset at the destination blocks creation. Requires a stable request ID. |
| `scene.catalog.preview` | Read the effective enabled scene list and report files/byte hashes that Generate would change, without generating. |
| `scene.catalog.apply` | Call `SceneBuild.Generate()` for the current effective enabled scenes. Writes only changed catalog artifacts and returns `noOp` when current. Wait for compilation before building. |

Run `unity command riseon run --action scene.catalog.apply --input '{}' --mode preview --json --result-only`. Preserve the complete returned plan, then submit that serialized plan as `--input` with `--mode apply --expected-revision <revision>`; use `--request-id <stable-id>` for settings creation. Repeat with a new preview whenever the project, active Build Profile, effective scene order/enabled flags, unsaved Scene settings or Play state changes. Apply also checks the displayed file plan, including the Library checkpoint, before writing.

Catalog previews enumerate only actual changed paths: `Scenes.g.cs`, `RiseOn.Scene.Generated.asmdef`, `ProjectSettings/RiseOnSceneNames.json`, and `Library/RiseOn/Scene/Revert.json`. Catalog hashes cover exact output bytes; Unity creates/imports its own `.meta` files. A newly created settings asset is serialized by Unity, so its after hash is unavailable during preview. Catalog generation does not require settings creation, change the build list or activate another profile. Scene renames require explicit symbol refactoring before this action; referenced removals and invalid/duplicate scene identifiers block writes through the existing official validation. Apply reports `stalePlan`, `invalidInput`, `unsupportedMode`, `needsInput` or `writeFailed` when it cannot proceed. Preview validation errors must be resolved before obtaining a plan. Revert remains the existing guarded catalog/caller workflow.
