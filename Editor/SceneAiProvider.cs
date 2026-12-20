using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Scene.Editor {
    [InitializeOnLoad]
    internal static class SceneIssueProviderRegistration {
        static SceneIssueProviderRegistration() {
            Revision.RegisterContext("scene.authoring", SceneSetupBackend.AuthoringRevision);
            var actions = new List<ICoreAction>();
            foreach (var id in new[] { SceneSetupAction.Settings, SceneSetupAction.PreviewCatalog, SceneSetupAction.ApplyCatalog })
                ProviderRegistry.Register<EmptyActionInput>(new SceneSetupAction(id), actions);
            ProviderRegistry.Register(new SceneIssueProvider(), actions.ToArray());
        }
    }
    /// <summary>Read-only projection of existing validation; repeated subjects are aggregated by rule.</summary>
    internal sealed class SceneIssueProvider : IIssueProvider {
        public string Id => "scene";
        public string DisplayName => "RiseOn Scene";
        private readonly Func<SettingsIssue[]> scan;
        private readonly Func<BuildTarget> activeTarget;
        internal SceneIssueProvider() : this(Scan, () => EditorUserBuildSettings.activeBuildTarget) { }
        internal SceneIssueProvider(Func<SettingsIssue[]> scan, Func<BuildTarget> activeTarget) { this.scan = scan; this.activeTarget = activeTarget; }
        private static SettingsIssue[] Scan() {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var catalog = ValidateCatalog(() => SceneBuild.Validate(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()), target);
            // Explicit requests bypass the UI's loading-scene cache without updating it.
            return catalog.Concat(SceneValidator.Issues(fresh: true).Select(issue => DescribeValidation(issue, target))).ToArray();
        }
        internal static SettingsIssue DescribeValidation(SceneValidator.Issue issue, BuildTarget target) {
            return new SettingsIssue(target, true, issue.Message).WithIdentity("settings." + issue.Field.ToLowerInvariant(), issue.Field,
                "Scene " + issue.Field + " configuration is invalid. Review Scene settings.");
        }
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try {
                RequireSupportedTarget(context.Target, activeTarget());
                // Validate on every request. Do not retain SettingsIssue callbacks or cache success.
                return SettingsIssueProjection.Merge(scan().Select(issue => SettingsIssueProjection.Describe(Id, issue)))
                    .Where(issue => context.Target == BuildTarget.NoTarget || issue.Concerns(context.Target)).ToArray();
            } catch (Exception) {
                // Core reports provider failures: never let it serialize private exception data.
                throw new InvalidOperationException("Scene setup diagnostics are unavailable.");
            }
        }

        internal static void RequireSupportedTarget(BuildTarget requested, BuildTarget active) {
            if (requested != BuildTarget.NoTarget && requested != active)
                throw new InvalidOperationException("Scene diagnostics require the active build target.");
        }

        // Run the existing catalog validator without generating or changing build settings.
        internal static SettingsIssue[] ValidateCatalog(Action validate, BuildTarget target) {
            try { validate(); return Array.Empty<SettingsIssue>(); }
            catch (UnityEditor.Build.BuildFailedException) {
                return new[] { new SettingsIssue(target, true, "Scene catalog is stale for the effective enabled scene list. Generate and compile it through Scene settings.")
                    .WithIdentity("catalog.stale", "effective-scenes", "Scene catalog is stale for the effective enabled scene list. Generate and compile it through Scene settings.") };
            } catch (InvalidOperationException) {
                return new[] { new SettingsIssue(target, true, "The effective enabled scene list contains a missing asset or conflicting generated identifier. Review Scene settings.")
                    .WithIdentity("catalog.invalid", "effective-scenes", "The effective enabled scene list contains a missing asset or conflicting generated identifier. Review Scene settings.") };
            }
        }
    }
}