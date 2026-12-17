using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Scene.Editor;
using UnityEditor;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneCatalogTests {
        [TestCase("CatalogRenamed", "CatalogRenamed")] [TestCase("class", "@class")]
        public void RenameRequiresExplicitSymbolRefactorAndRevertRestoresCallersAndMapping(string assetName, string member) {
            const string original = "Assets/SceneTests/Target.unity";
            var renamed = "Assets/SceneTests/" + assetName + ".unity";
            const string caller = "Assets/SceneRenameRegression.cs";
            System.Collections.Generic.Dictionary<string, byte[]> callerBytes = null;
            var scenes = EditorBuildSettings.scenes;
            SceneBuild.Generate();
            var code = File.ReadAllBytes(SceneBuild.CodePath);
            var mapping = File.ReadAllBytes(SceneCatalogEditing.MappingPath);
            var guid = AssetDatabase.AssetPathToGUID(original);
            const string source = "using RiseOn.Scene; using static Scenes; using Catalog = Scenes; public static class SceneRenameRegression { public static SceneId A => Scenes.Target; public static SceneId B => Catalog.Target; public static string C => nameof(Target); public static string Literal => \"Scenes.Target\"; } public static class Homonym { public static int Target; public static int Read() => Homonym.Target; }";
            try {
                SceneBuild.Write(caller, source);
                AssetDatabase.ImportAsset(caller, ImportAssetOptions.ForceSynchronousImport);
                var before = File.ReadAllBytes(caller);
                Compile(caller);
                Assert.That(AssetDatabase.MoveAsset(original, renamed), Is.Empty);
                EditorBuildSettings.scenes = scenes.Select(scene => new EditorBuildSettingsScene(scene.path == original ? renamed : scene.path, scene.enabled)).ToArray();
                Assert.That(AssetDatabase.AssetPathToGUID(renamed), Is.EqualTo(guid));
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
                Assert.Throws<InvalidOperationException>(() => SceneBuild.Generate());
                var preview = SceneCatalogEditing.PreviewRenames();
                Assert.That(preview.callers.Paths.Any(path => path.EndsWith("SceneRenameRegression.cs")), Is.True);
                Assert.That(File.ReadAllBytes(caller), Is.EqualTo(before), "Preview must not write callers.");
                File.AppendAllText(caller, " // edited after preview");
                var edited = File.ReadAllBytes(caller);
                Assert.Throws<InvalidOperationException>(() => SceneCatalogEditing.Apply(preview));
                Assert.That(File.ReadAllBytes(caller), Is.EqualTo(edited));
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
                Assert.That(File.ReadAllBytes(SceneCatalogEditing.MappingPath), Is.EqualTo(mapping));
                File.WriteAllBytes(caller, before);
                callerBytes = preview.callers.Paths.ToDictionary(path => path, File.ReadAllBytes);
                SceneCatalogEditing.Apply(preview);
                var after = File.ReadAllText(caller);
                Assert.That(after, Does.Contain("Scenes." + member).And.Contain("Catalog." + member).And.Contain("nameof(" + member + ")"));
                Assert.That(after, Does.Contain("\"Scenes.Target\"").And.Contain("Homonym.Target"));
                Assert.That(File.ReadAllText(SceneBuild.CodePath), Does.Not.Contain("SceneId Target ="));
                Assert.DoesNotThrow(() => SceneBuild.Validate(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()));
                Compile(caller);
                File.AppendAllText(caller, " // edit");
                Assert.That(SceneCatalogEditing.RevertProblem().Replace('\\', '/'), Does.Contain(caller));
                Assert.Throws<InvalidOperationException>(() => SceneCatalogEditing.Revert());
                SceneBuild.Write(caller, after);
                SceneCatalogEditing.Revert();
                Assert.That(File.ReadAllBytes(caller), Is.EqualTo(before));
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
                Assert.That(File.ReadAllBytes(SceneCatalogEditing.MappingPath), Is.EqualTo(mapping));
                Compile(caller);
            } finally {
                if (callerBytes != null) foreach (var file in callerBytes) File.WriteAllBytes(file.Key, file.Value);
                AssetDatabase.DeleteAsset(caller);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(renamed) != null) AssetDatabase.MoveAsset(renamed, original);
                EditorBuildSettings.scenes = scenes;
                SceneBuild.Write(SceneBuild.CodePath, System.Text.Encoding.UTF8.GetString(code).TrimStart('\uFEFF'));
                File.WriteAllBytes(SceneCatalogEditing.MappingPath, mapping);
                AssetDatabase.Refresh();
            }
            static void Compile(string caller) {
                var data = EditorApplication.applicationContentsPath;
                var scripting = RiseOn.Core.Editor.UnityScriptingTools.Resolve();
                var folder = Path.GetFullPath("Library/RiseOn/Scene/CompileProbe");
                Directory.CreateDirectory(folder);
                var references = Directory.GetFiles(Path.Combine(data, "NetStandard/ref/2.1.0"), "*.dll")
                    .Concat(new[] { typeof(SceneId).Assembly.Location, typeof(UnityEngine.Object).Assembly.Location, typeof(UnityEngine.RuntimeInitializeOnLoadMethodAttribute).Assembly.Location, typeof(UnityEngine.RuntimeInitializeLoadType).Assembly.Location });
                var response = Path.Combine(folder, "compile.rsp");
                File.WriteAllLines(response, new[] { "-nologo", "-nostdlib", "-target:library", "-out:\"" + Path.Combine(folder, "Caller.dll") + "\"", "\"" + Path.GetFullPath(caller) + "\"", "\"" + Path.GetFullPath(SceneBuild.CodePath) + "\"" }
                    .Concat(references.Select(path => "-reference:\"" + path + "\"")));
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(scripting.Dotnet, "exec \"" + Path.Combine(scripting.Compiler, "csc.dll") + "\" @\"" + response + "\"") {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                });
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(60000)) { process.Kill(); Assert.Fail("Caller compile timed out."); }
                Assert.That(process.ExitCode, Is.Zero, output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
            }
        }
        [Test] public void RemovingAUsedSceneListsCallerWithoutWriting() {
            const string caller = "Assets/SceneRemovalRegression.cs";
            var scenes = EditorBuildSettings.scenes;
            SceneBuild.Generate();
            var code = File.ReadAllBytes(SceneBuild.CodePath);
            try {
                SceneBuild.Write(caller, "using RiseOn.Scene; public static class SceneRemovalRegression { public static SceneId Destination => Scenes.Target; }");
                AssetDatabase.ImportAsset(caller, ImportAssetOptions.ForceSynchronousImport);
                EditorBuildSettings.scenes = scenes.Where(scene => !scene.path.EndsWith("/Target.unity")).ToArray();
                var preview = SceneCatalogEditing.PreviewRenames();
                Assert.That(preview.removed.Any(path => path.EndsWith("SceneRemovalRegression.cs")), Is.True);
                var error = Assert.Throws<InvalidOperationException>(() => SceneCatalogEditing.Apply(preview));
                Assert.That(error.Message, Does.Contain("SceneRemovalRegression.cs"));
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
            } finally { AssetDatabase.DeleteAsset(caller); EditorBuildSettings.scenes = scenes; }
        }
        [Test] public void ExistingCatalogSuppliesGuidNamesBeforeFirstMappingApply() {
            const string original = "Assets/SceneTests/Target.unity", renamed = "Assets/SceneTests/UpgradeRenamed.unity";
            SceneBuild.Generate();
            var scenes = EditorBuildSettings.scenes;
            var mapping = File.ReadAllBytes(SceneCatalogEditing.MappingPath);
            var code = File.ReadAllBytes(SceneBuild.CodePath);
            try {
                File.Delete(SceneCatalogEditing.MappingPath);
                Assert.That(AssetDatabase.MoveAsset(original, renamed), Is.Empty);
                EditorBuildSettings.scenes = scenes.Select(scene => new EditorBuildSettingsScene(scene.path == original ? renamed : scene.path, scene.enabled)).ToArray();
                Assert.That(SceneCatalogEditing.Renames(SceneCatalogEditing.Current()), Is.EqualTo(new[] { ("Target", "UpgradeRenamed") }));
                Assert.Throws<InvalidOperationException>(() => SceneBuild.Generate());
                Assert.That(File.Exists(SceneCatalogEditing.MappingPath), Is.False);
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
            } finally {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(renamed) != null) AssetDatabase.MoveAsset(renamed, original);
                EditorBuildSettings.scenes = scenes;
                File.WriteAllBytes(SceneCatalogEditing.MappingPath, mapping);
            }
        }
        [Test] public void StalePreviewLeavesCatalogAndMappingUntouched() {
            SceneBuild.Generate();
            var preview = SceneCatalogEditing.PreviewRenames();
            var code = File.ReadAllBytes(SceneBuild.CodePath);
            var mapping = File.ReadAllBytes(SceneCatalogEditing.MappingPath);
            var scenes = EditorBuildSettings.scenes;
            try {
                EditorBuildSettings.scenes = scenes.Reverse().ToArray();
                Assert.Throws<InvalidOperationException>(() => SceneCatalogEditing.Apply(preview));
                Assert.That(File.ReadAllBytes(SceneBuild.CodePath), Is.EqualTo(code));
                Assert.That(File.ReadAllBytes(SceneCatalogEditing.MappingPath), Is.EqualTo(mapping));
            } finally { EditorBuildSettings.scenes = scenes; }
        }
    }
}