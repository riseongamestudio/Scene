using System;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Scene.Editor {
    // Uses existing owner APIs and serialized fields. No Runtime API, asset format or GUID is modified.
    [InitializeOnLoad]
    internal static class SceneRootOverview {
        const string Page = "Project/RiseOn/Scene";
        static readonly IDisposable registration;
        static SceneRootOverview() {
            registration = RootOverviewRegistry.Register(new RootOverviewContribution("com.riseon.scene", "Scene", Page, true, Snapshot));
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }
        static void Dispose() {
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            registration.Dispose();
        }
        static RootOverviewContributionSnapshot Snapshot() {
            var owner = SettingsAssetUtility.Find<SceneSettings>(SceneSettings.ResourcePath);
            var open = new RootOverviewAction("open-settings", "Open settings", () => SettingsService.OpenProjectSettings(Page));
            if (owner == null || !AssetDatabase.Contains(owner)) return new RootOverviewContributionSnapshot(
                issues: new[] { new RootOverviewIssue("settings-not-saved", "Using defaults. Create the owner's settings asset from its page before editing saved UI sorting.", RootOverviewSeverity.Info) },
                actions: new[] { open });
            if (!ReferenceEquals(SceneSettings.Current, owner)) return new RootOverviewContributionSnapshot(
                issues: new[] { new RootOverviewIssue("owner-not-current", "The saved settings asset is not the owner's active Resources asset. Resolve its location or duplicate assets on the owner page before editing sorting here.", RootOverviewSeverity.Warning, fieldAsset: owner) },
                actions: new[] { open });
            var assetPath = AssetDatabase.GetAssetPath(owner);
            var checks = SceneValidator.Issues().ToArray();
            return new RootOverviewContributionSnapshot(
                issues: checks.Select((x, i) => new RootOverviewIssue("configuration-" + i, x.Message, RootOverviewSeverity.Warning, fieldAsset: x.Owner, fieldPath: x.Field)),
                actions: new[] { open },
                sorting: new[] {
                    new RootOverviewSortingDescriptor("cover", "Cover order", owner, "sortingOrder", 15000, -32768, 32767, "Scene cover: recommended 10000..19999",
                    () => owner.sortingOrder,
                    (expected, next) => {
                        RequireOwner(owner, assetPath);
                        if (owner.sortingOrder != expected) throw new InvalidOperationException("Sorting value changed. Refresh before editing.");
                        if (next < -32768 || next > 32767) throw new ArgumentOutOfRangeException(nameof(next));
                        Undo.RecordObject(owner, "Edit Scene Cover order");
                        owner.sortingOrder = next;
                        EditorUtility.SetDirty(owner); DeferredSave.Request(owner);
                        var problem = string.Join("\n", SceneValidator.Issues().Where(issue => issue.Field == nameof(SceneSettings.sortingOrder)).Select(issue => issue.Message));
                        if (!string.IsNullOrEmpty(problem)) throw new InvalidOperationException(problem);
                        RootOverviewRegistry.Invalidate();
                    },
                    validate: () => string.Join("\n", SceneValidator.Issues().Where(issue => issue.Field == nameof(SceneSettings.sortingOrder)).Select(issue => issue.Message)), scopeKey: "screen-space-overlay/default-layer", scopeNote: "Default sorting-layer Canvas. A shared number is only a potential overlap; lifetimes remain owner-defined.")
                });
        }
        static void RequireOwner(SceneSettings owner, string path) {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Edit sorting outside Play and compilation.");
            if (owner == null || !AssetDatabase.Contains(owner) || !ReferenceEquals(AssetDatabase.LoadAssetAtPath<SceneSettings>(path), owner) || !ReferenceEquals(SettingsAssetUtility.Find<SceneSettings>(SceneSettings.ResourcePath), owner) || !ReferenceEquals(SceneSettings.Current, owner))
                throw new InvalidOperationException("Owner asset changed. Refresh and review the new owner before editing.");
        }
    }
}