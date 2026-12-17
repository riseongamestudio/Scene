# Identity

[Back to overview](../../README.md)

Developers serialize SceneId, a 32-character GUID struct for a `.unity` asset, rather than a build index or scene name. `Scenes.Gameplay` is static readonly and cannot be a constant case label; use == or when. Preserve .meta files when moving/renaming.

The global generated Scenes class and GUID→full path table share a file/fingerprint in a separate assembly. Members include enabled scenes only. Switching profiles can change the API. Click Apply to generate code; invalid/duplicate input reports errors and blocks Apply/build. Rename by GUID with Preview renames → Refactor callers and apply catalog on the Scene page; Revert restores callers/catalog/mapping without changing assets or the build list. Commit ProjectSettings/RiseOnSceneNames.json with generated code. Build validation checks both the effective list and actual BuildPlayerOptions.scenes; a different custom list is rejected.

SceneHandle contains the exact Unity Scene instance and SceneId. Value exposes the native handle as ulong for logging/comparison; do not persist it in saves. Reloading the same SceneId produces a different handle. Do not replace exact unload handles with GUID/name lookup.
