using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace RiseOn.Scene.Editor {
    // Kept separate from GUI state: the CLI never opens settings or confirms a modal.
    internal sealed class SceneSetupAction : ICoreAction {
        internal const string Settings = "scene.settings.ensure";
        internal const string PreviewCatalog = "scene.catalog.preview";
        internal const string ApplyCatalog = "scene.catalog.apply";
        readonly ISceneSetupBackend backend;
        public ActionDescriptor Descriptor { get; }
        internal SceneSetupAction(string id) : this(id, new SceneSetupBackend()) { }
        internal SceneSetupAction(string id, ISceneSetupBackend backend) {
            if (id is not (Settings or PreviewCatalog or ApplyCatalog)) throw new ArgumentException("Unknown Scene setup action.", nameof(id));
            this.backend = backend;
            Descriptor = new ActionDescriptor {
                id = id, kind = id == PreviewCatalog ? ActionKind.Edit : ActionKind.Mutation,
                description = id == Settings ? "Persist Scene settings if absent" : id == PreviewCatalog ? "Preview the effective scene catalog without writing" : "Generate and apply the effective scene catalog",
                sideEffects = id == Settings ? "Creates the Scene Resources settings asset and its Unity metadata" : id == PreviewCatalog ? "None" : "Writes changed Scenes.g.cs, generated asmdef, GUID/name mapping and the local revert checkpoint; Unity imports metadata",
                requiresRequestId = id == Settings, requiresRecompile = id == ApplyCatalog
            };
        }
        public ActionPlan Preview(string inputJson) {
            ActionInput.Parse<EmptyActionInput>(inputJson);
            var revision = backend.Revision;
            var changes = backend.Preview(Descriptor.id);
            if (revision != backend.Revision) throw new ArgumentException("Scene authoring changed during preview. Preview again.");
            return new ActionPlan { actionId = Descriptor.id, inputJson = inputJson ?? "{}", revision = revision, changes = changes,
                requiresRecompile = Descriptor.requiresRecompile && changes.Count > 0,
                warnings = Descriptor.id == Settings && changes.Count > 0 ? new[] { "Unity serializes the settings asset on Apply; its output hash is not available before creation." } : Array.Empty<string>() };
        }
        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan == null || string.IsNullOrEmpty(expectedRevision) || plan.revision != expectedRevision || expectedRevision != backend.Revision)
                return Error("stalePlan", "Scene authoring changed after preview. Preview again.");
            if (plan.actionId != Descriptor.id) return Error("invalidInput", "The plan belongs to another action.");
            try { ActionInput.Parse<EmptyActionInput>(plan.inputJson); }
            catch (ArgumentException error) { return Error("invalidInput", error.Message); }
            try {
                if (Descriptor.id == PreviewCatalog) return new ActionResult { status = "previewed", changes = backend.Preview(Descriptor.id) };
                if (backend.Playing) return Error("unsupportedMode", "Apply Scene setup outside Play mode.");
                // Revalidate the output allowlist too. A caller cannot swap a displayed file plan.
                var changes = backend.Preview(Descriptor.id);
                if (!SameChanges(plan.changes, changes)) return Error("stalePlan", "Scene outputs changed after preview. Preview again.");
                if (changes.Count == 0) return new ActionResult { status = "noOp" };
                var changed = backend.Apply(Descriptor.id);
                return new ActionResult { status = changed ? "applied" : "noOp", changed = changed, changes = changed ? changes : new List<FileChange>(), requiresRecompile = changed && Descriptor.requiresRecompile };
            } catch (InvalidOperationException error) { return Error("needsInput", error.Message); }
            catch (IOException) { return Error("writeFailed", "Scene setup could not write its project files. Check file access and preview again."); }
            catch (UnauthorizedAccessException) { return Error("writeFailed", "Scene setup files are not writable. Check file access and preview again."); }
        }
        static bool SameChanges(List<FileChange> first, List<FileChange> second) => first != null && first.Count == second.Count && first.Zip(second, (a, b) => a != null && a.path == b.path && a.beforeHash == b.beforeHash && a.afterHash == b.afterHash && a.operation == b.operation).All(equal => equal);
        static ActionResult Error(string code, string message) => new() { status = code, errorCode = code, message = message };
    }

    internal interface ISceneSetupBackend {
        string Revision { get; }
        bool Playing { get; }
        List<FileChange> Preview(string id);
        bool Apply(string id);
    }

    internal sealed class SceneSetupBackend : ISceneSetupBackend {
        internal const string SettingsPath = "Assets/RiseOn/Scene/Resources/" + SceneSettings.ResourcePath + ".asset";
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public bool Playing => EditorApplication.isPlayingOrWillChangePlaymode;
        internal static string AuthoringRevision() {
            var profile = BuildProfile.GetActiveBuildProfile();
            return (profile == null ? "global" : AssetDatabase.GetAssetPath(profile) + ":" + profile.overrideGlobalScenes) + "\n"
                + string.Join("\n", SceneBuild.Effective.Select(scene => scene.path + ":" + scene.enabled)) + "\n"
                + EditorJsonUtility.ToJson(SceneSettings.Current) + "\n" + EditorApplication.isPlayingOrWillChangePlaymode;
        }
        public List<FileChange> Preview(string id) {
            if (id != SceneSetupAction.Settings) return SceneCatalogEditing.PreviewGeneration();
            var settings = SceneSettings.Current;
            if (AssetDatabase.Contains(settings)) return new List<FileChange>();
            if (File.Exists(SettingsPath) || AssetDatabase.LoadMainAssetAtPath(SettingsPath) != null)
                throw new InvalidOperationException("A different asset already exists at " + SettingsPath + ". Resolve the collision before creating Scene settings.");
            return new List<FileChange> { new(SettingsPath, null, null, "create") };
        }
        public bool Apply(string id) {
            if (id != SceneSetupAction.Settings) return SceneBuild.Generate();
            if (AssetDatabase.Contains(SceneSettings.Current)) return false;
            SceneSettingsProvider.SaveSettings(SceneSettings.Current, SceneSettings.ResourcePath);
            return true;
        }
        internal static FileChange Change(string path, byte[] before, byte[] after) => new(path, Hash(before), Hash(after), before == null ? "create" : "update");
        static string Hash(byte[] bytes) {
            if (bytes == null) return null;
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}