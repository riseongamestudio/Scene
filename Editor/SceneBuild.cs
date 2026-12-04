using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    /// <summary>Custom build scripts generate before compilation, then validate their final scene paths.</summary>
    public static class SceneBuild {
        internal const string Directory = "Assets/Generated/RiseOn/Scene";
        internal const string CodePath = Directory + "/Scenes.g.cs";
        private static readonly HashSet<string> keywords = new(("__arglist __makeref __reftype __refvalue abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while record required file scoped").Split(' '));
        internal readonly struct Entry {
            internal string Guid { get; }
            internal string Path { get; }
            internal string Name { get; }
            internal Entry(string guid, string path, string name) { Guid = guid; Path = path; Name = name; }
        }
        internal static EditorBuildSettingsScene[] Effective {
            get { return ReadScenes(BuildProfile.GetActiveBuildProfile()); }
        }
        internal static EditorBuildSettingsScene[] ReadScenes(BuildProfile profile) { return profile != null && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes; }
        internal static string Identifier(string path) {
            var value = Regex.Replace(System.IO.Path.GetFileNameWithoutExtension(path), "[^A-Za-z0-9_]", "_");
            if (value.Length is 0 || char.IsDigit(value[0])) value = "_" + value;
            return keywords.Contains(value) ? "@" + value : value;
        }
        internal static Entry[] Entries(IEnumerable<string> paths) {
            var result = paths.Select(path => new Entry(AssetDatabase.AssetPathToGUID(path), path, Identifier(path))).ToArray();
            foreach (var entry in result) if (string.IsNullOrEmpty(entry.Guid) || AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.Path) == null) throw new InvalidOperationException("Missing scene asset: " + entry.Path);
            foreach (var entry in result) if (entry.Name is "Scenes") throw new InvalidOperationException("Scene identifier conflicts with the generated class Scenes: " + entry.Path);
            var duplicates = result.GroupBy(entry => entry.Name).Where(group => group.Count() > 1).ToArray();
            if (duplicates.Length > 0) throw new InvalidOperationException("Duplicate generated scene identifier: " + string.Join("; ", duplicates.Select(group => group.Key + " = " + string.Join(", ", group.Select(entry => entry.Path)))));
            return result;
        }
        internal static string Fingerprint(Entry[] entries) {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", entries.Select(entry => entry.Guid + "|" + entry.Path + "|" + entry.Name))))).Replace("-", "").ToLowerInvariant();
        }
        internal static string Render(Entry[] entries) {
            var text = new StringBuilder("// Generated from the enabled scenes in the effective Build Profile.\nusing RiseOn.Scene;\nusing UnityEngine;\n\npublic static class Scenes {\n");
            foreach (var entry in entries) text.Append("    public static readonly SceneId ").Append(entry.Name).Append(" = new SceneId(\"").Append(entry.Guid).Append("\");\n");
            text.Append("}\n\nnamespace RiseOn.Scene.Generated {\ninternal static class CatalogInitializer {\n    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]\n    private static void Install() {\n        SceneCatalog.Install(\"").Append(Fingerprint(entries)).Append("\", new SceneId[] { ");
            foreach (var entry in entries) text.Append("global::Scenes.").Append(entry.Name).Append(", ");
            text.Append("}, new string[] { ");
            foreach (var entry in entries) text.Append('"').Append(entry.Path.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\", ");
            text.Append("});\n    }\n}\n}");
            return text.ToString();
        }
        public static bool Generate() {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Generate the catalog outside Play mode.");
            string code;
            try { code = Render(Entries(Effective.Where(scene => scene.enabled).Select(scene => scene.path))); }
            catch (Exception error) { code = "#error Scene catalog: " + error.Message.Replace('\n', ' ').Replace('\r', ' '); }
            System.IO.Directory.CreateDirectory(Directory);
            var changed = Write(CodePath, code);
            changed |= Write(Directory + "/RiseOn.Scene.Generated.asmdef", "{\n  \"name\": \"RiseOn.Scene.Generated\",\n  \"references\": [\"RiseOn.Scene.Core\"],\n  \"defineConstraints\": [\"ODIN_INSPECTOR\"],\n  \"autoReferenced\": true\n}");
            if (changed) AssetDatabase.Refresh();
            return changed;
        }
        public static void Validate(string[] finalBuildScenes) {
            var entries = Entries(finalBuildScenes);
            var expected = Render(entries).Replace("\n", "\r\n");
            if (!File.Exists(CodePath) || File.ReadAllText(CodePath).TrimStart('\uFEFF') != expected)
                throw new BuildFailedException("Scene catalog is stale for the actual build scenes. Generate from the effective Build Profile and let Unity compile before building. Custom builds must use this same list.");
        }
        internal static bool Write(string path, string content) {
            content = content.TrimEnd('\r', '\n').Replace("\r\n", "\n").Replace("\n", "\r\n");
            var data = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray();
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(data)) return false;
            File.WriteAllBytes(path, data); return true;
        }
    }

    [InitializeOnLoad]
    internal static class SceneCatalogUpdates {
        private static string last;
        private static double check;
        static SceneCatalogUpdates() {
            EditorBuildSettings.sceneListChanged += Queue;
            EditorApplication.projectChanged += Queue;
            Undo.undoRedoPerformed += Queue;
            EditorApplication.update += PollProfile;
            Queue();
        }
        internal static void Queue() { EditorApplication.delayCall -= Generate; EditorApplication.delayCall += Generate; }
        private static void Generate() { if (!EditorApplication.isPlayingOrWillChangePlaymode) SceneBuild.Generate(); }
        private static void PollProfile() {
            if (EditorApplication.timeSinceStartup < check || EditorApplication.isPlayingOrWillChangePlaymode) return;
            check = EditorApplication.timeSinceStartup + .5;
            var profile = BuildProfile.GetActiveBuildProfile();
            var key = (profile != null ? profile.GetInstanceID().ToString() + profile.overrideGlobalScenes : "Global") + string.Join("|", SceneBuild.Effective.Select(scene => scene.path + scene.enabled));
            if (key == last) return;
            last = key; Queue();
        }
    }

    internal sealed class SceneAssetUpdates : AssetPostprocessor {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from) {
            if (imported.Concat(deleted).Concat(moved).Concat(from).Any(path => path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))) SceneCatalogUpdates.Queue();
        }
    }
    internal sealed class SceneBuildProcessor : BuildPlayerProcessor {
        public override void PrepareForBuild(BuildPlayerContext context) { SceneBuild.Validate(context.BuildPlayerOptions.scenes); }
    }
    internal sealed class SceneValidator : IPreprocessBuildWithReport {
        internal readonly struct Issue {
            internal string Message { get; }
            internal string Field { get; }
            internal UnityEngine.Object Owner { get; }
            internal Issue(string message, UnityEngine.Object owner, string field) { Message = message; Owner = owner; Field = field; }
        }
        private static string loadingPath;
        private static Hash128 loadingHash;
        private static Issue? loadingIssue;
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) {
            SceneBuild.Validate(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToArray());
            var errors = Errors().ToArray();
            if (errors.Length > 0) throw new BuildFailedException(string.Join("\n", errors));
        }
        internal static IEnumerable<string> Errors() { return Issues().Select(issue => issue.Message); }
        internal static IEnumerable<Issue> Issues() {
            var settings = SceneSettings.Current;
            var boot = SceneBootSettings.Current;
            if (boot.load.Enabled || boot.activate.Enabled) {
                foreach (var error in SceneSdk.Boot.Load.Validate()) yield return new Issue(error, boot, "load");
                if (RiseOn.Bootstrapper.SceneSdk.Boot.Load.Settings.Enabled || RiseOn.Bootstrapper.SceneSdk.Boot.Activate.Settings.Enabled) yield return new Issue("Disable Bootstrapper common scene steps when enabling the Scene Boot pair.", boot, "load");
                if (SceneBuild.Effective.FirstOrDefault(scene => scene.enabled)?.path != AssetDatabase.GUIDToAssetPath(boot.loading.Guid)) yield return new Issue("The configured loading scene must be first in the effective Build Profile.", boot, "build");
                if (!SceneBuild.Effective.Any(scene => scene.enabled && AssetDatabase.AssetPathToGUID(scene.path) == boot.destination.Guid)) yield return new Issue("The initial Boot destination must be enabled in the effective Build Profile.", boot, "destination");
                if (boot.loadingExit is BootLoadingExit && InspectLoading(boot) is Issue bindingIssue) yield return bindingIssue;
            }
            if (settings.sortingOrder < 10000 || settings.sortingOrder > 19999) yield return new Issue("Scene cover order must be in 10000–19999 (default 15000).", settings, "sortingOrder");
            if (RiseOn.Utils.Editor.AssetFindUtils.Paths("t:SceneSettings").Count(path => path.Contains("/Resources/") && System.IO.Path.GetFileNameWithoutExtension(path) is SceneSettings.ResourcePath) > 1) yield return new Issue("Keep one RiseOnSceneSettings asset in Resources.", settings, "settings");
            var keys = new HashSet<string>();
            foreach (var item in settings.overrides) {
                if (item.target.IsEmpty || !SceneBuild.Effective.Any(scene => scene.enabled && AssetDatabase.AssetPathToGUID(scene.path) == item.target.Guid)) yield return new Issue("An effect override refers to a missing or disabled target scene.", settings, "overrides");
                if (item.useSource && (item.source.IsEmpty || !SceneBuild.Effective.Any(scene => scene.enabled && AssetDatabase.AssetPathToGUID(scene.path) == item.source.Guid))) yield return new Issue("A directed pair has a missing or disabled source.", settings, "overrides");
                if (!keys.Add((item.useSource ? item.source.Guid : "*") + ">" + item.target.Guid)) yield return new Issue("Duplicate directed pair or target override.", settings, "overrides");
                if (item.transition == null) yield return new Issue("Assign an effect prefab for every override.", settings, "overrides");
                if (item.memoryPolicy is SceneMemoryPolicy.UnloadThenLoad && item.transition != null && (item.transition.Kind is not SceneTransitionKind.Cover || !item.transition.SupportsUnloadFirst)) yield return new Issue("UnloadThenLoad requires a source-independent Cover prefab.", settings, "overrides");
            }
            foreach (var effect in settings.overrides.Select(item => item.transition).Append(settings.transition).Append(boot.load.Enabled ? boot.loadingExit : null).Where(effect => effect != null).Distinct()) {
                if (!PrefabUtility.IsPartOfPrefabAsset(effect)) yield return new Issue("Effects must reference prefab assets: " + effect.name, effect, "transition");
                var data = new SerializedObject(effect);
                foreach (var name in new[] { "exitSeconds", "enterSeconds", "seconds", "featherPixels" }) {
                    var property = data.FindProperty(name);
                    if (property != null && (!float.IsFinite(property.floatValue) || property.floatValue < 0)) yield return new Issue(effect.name + ": " + name + " must be finite and nonnegative.", effect, name);
                }
                if (effect is PresetSceneEffect preset && preset.Preset is ScenePreset.Wipe or ScenePreset.Iris or ScenePreset.Dissolve) {
                    if (data.FindProperty("maskShader").objectReferenceValue == null) yield return new Issue(effect.name + ": assign the gradient mask shader.", effect, "maskShader");
                    var mask = data.FindProperty("mask").objectReferenceValue;
                    if (preset.Preset is ScenePreset.Dissolve && mask == null) yield return new Issue(effect.name + ": assign a baked noise mask.", effect, "mask");
                    if (mask != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mask)) is TextureImporter importer && (importer.sRGBTexture || importer.isReadable || importer.mipmapEnabled || importer.wrapMode is not TextureWrapMode.Clamp)) yield return new Issue(effect.name + ": use a linear, clamp mask without CPU Read/Write or mipmaps.", mask, "texture");
                }
                if (effect is PresetSceneEffect colored && colored.Preset is not ScenePreset.Crossfade && data.FindProperty("color").colorValue.a is not 1) yield return new Issue(effect.name + ": choose an opaque cover color.", effect, "color");
                if (effect is TransitionSceneEffect && data.FindProperty("cover").objectReferenceValue == null) yield return new Issue(effect.name + ": assign the full-viewport opaque cover Graphic.", effect, "cover");
                if (effect.Indicator != null && (!PrefabUtility.IsPartOfPrefabAsset(effect.Indicator) || effect.Indicator.GetComponent<CanvasGroup>() == null || effect.Indicator.transform is not RectTransform)) yield return new Issue(effect.name + ": choose an indicator prefab with a RectTransform and CanvasGroup.", effect, "indicator");
            }
            if (settings.indicator != null && (!PrefabUtility.IsPartOfPrefabAsset(settings.indicator) || settings.indicator.GetComponent<CanvasGroup>() == null || settings.indicator.transform is not RectTransform)) yield return new Issue("Choose a loading indicator prefab with a RectTransform and CanvasGroup.", settings, "indicator");

            static Issue? InspectLoading(SceneBootSettings boot) {
                var path = AssetDatabase.GUIDToAssetPath(boot.loading.Guid);
                var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                if (asset == null) return new Issue("Assign an existing loading scene for BootLoadingExit.", boot, "loading");
                var hash = AssetDatabase.GetAssetDependencyHash(path);
                if (path == loadingPath && hash == loadingHash) return loadingIssue;
                var scene = EditorSceneManager.OpenPreviewScene(path);
                Issue? issue = null;
                try {
                    var bindings = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SceneVisualBinding>(true)).ToArray();
                    if (bindings.Length is not 1 || bindings[0] is not LoadingSceneBinding)
                        issue = new Issue(path + ": BootLoadingExit requires exactly one SceneVisualBinding, of type LoadingSceneBinding.", asset, "loadingBinding");
                    else {
                        var binding = (LoadingSceneBinding)bindings[0];
                        if (binding.Loading == null || binding.Loading.gameObject.scene != scene)
                            issue = new Issue(path + " / " + AnimationUtility.CalculateTransformPath(binding.transform, null) + ": assign LoadingSceneBinding.Loading to a CanvasGroup in this loading scene.", asset, "loadingBinding");
                    }
                } finally { EditorSceneManager.ClosePreviewScene(scene); }
                loadingPath = path; loadingHash = hash; loadingIssue = issue;
                return issue;
            }
        }
    }
}