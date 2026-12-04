using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RiseOn.Scene.Analyzers;

internal static class Program {
    private static int checks;
    private static async Task Main() {
        var system = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var unity = Compile("UnityEngine.CoreModule", @"namespace UnityEngine.SceneManagement {
            public struct Scene { }
            public enum LoadSceneMode { Single, Additive }
            public static class SceneManager {
                public static void LoadScene(string name) { }
                public static void LoadScene(int index, LoadSceneMode mode = LoadSceneMode.Single) { }
                public static object LoadSceneAsync(string name, LoadSceneMode mode = LoadSceneMode.Single) => null;
                public static object LoadSceneAsync(int index) => null;
                public static bool UnloadScene(string name) => true;
                public static object UnloadSceneAsync(string name) => null;
                public static object UnloadSceneAsync(int index) => null;
                public static object UnloadSceneAsync(Scene scene) => null;
                public static bool SetActiveScene(Scene scene) => true;
                public static Scene GetActiveScene() => default;
            }
        }", system);
        checks = 0;
        var calls = new[] {
            "SceneManager.LoadScene(\"Target\");", "SceneManager.LoadScene(1, LoadSceneMode.Additive);",
            "SceneManager.LoadSceneAsync(\"Target\", LoadSceneMode.Additive);", "SceneManager.LoadSceneAsync(1);",
            "SceneManager.UnloadScene(\"Target\");", "SceneManager.UnloadSceneAsync(\"Target\");",
            "SceneManager.UnloadSceneAsync(1);", "SceneManager.UnloadSceneAsync(default(Scene));", "SceneManager.SetActiveScene(default);",
            "Native.LoadScene(\"Target\");", "LoadScene(\"Target\");",
            "global::UnityEngine.SceneManagement.SceneManager.LoadScene(\"Target\");",
            "System.Action<string> load = SceneManager.LoadScene; load(\"Target\");"
        };
        foreach (var reference in new[] { "RiseOn.Scene", "RiseOn.Scene.Core" }) {
            var runtime = Compile(reference, "public class RuntimeMarker { }", system);
            var references = system.Concat(new[] { unity, runtime }).ToArray();
            foreach (var call in calls) await Check("Game", Source(call), references, 1);
            await Check("Game", Source("SceneManager.GetActiveScene();"), references, 0);
            await Check("Game", Source("System.Action<string> load = SceneManager.LoadScene;"), references, 1);
            await Check("Game", Source("SceneManager.LoadScene(\"Target\");", true), references, 0);
            await Check("Game", Source("Native.LoadScene(\"Target\");", true), references, 0);
            await Check("Game", "class SceneManager { public static void LoadScene(string name) { } } class Game { void Test() { SceneManager.LoadScene(\"Target\"); } }", references, 0);
            foreach (var assembly in new[] { "RiseOn.Scene", "RiseOn.Scene.Core", "RiseOn.Scene.Editor", "RiseOn.Scene.Requirements", "RiseOn.Scene.Tests", "RiseOn.Scene.Editor.Tests", "RiseOn.Scene.Samples", "RiseOn.Scene.Samples.Editor" })
                await Check(assembly, Source(calls[0]), references, 0);
            await Check("RiseOn.Scene.Game", Source(calls[0]), references, 1);
        }
        await Check("Game", Source(calls[0]), system.Concat(new[] { unity }).ToArray(), 0);
        Console.WriteLine($"Analyzer checks: {checks} passed");

        static MetadataReference Compile(string name, string source, MetadataReference[] references) {
            using var output = new MemoryStream();
            var result = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(source) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(output);
            if (!result.Success) throw new Exception(string.Join("\n", result.Diagnostics));
            return MetadataReference.CreateFromImage(output.ToArray());
        }
        static string Source(string body, bool suppress = false) {
            return "using UnityEngine.SceneManagement; using Native = UnityEngine.SceneManagement.SceneManager; using static UnityEngine.SceneManagement.SceneManager;\n" +
                (suppress ? "#pragma warning disable RSC001\n" : "") + "class Game { void Test() { " + body + " } }";
        }
        static async Task Check(string assembly, string source, MetadataReference[] references, int expected) {
            var compilation = CSharpCompilation.Create(assembly, new[] { CSharpSyntaxTree.ParseText(source) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error).ToArray();
            if (errors.Length > 0) throw new Exception(string.Join("\n", errors.Select(error => error.ToString())));
            var diagnostics = await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new SceneManagerAnalyzer())).GetAnalyzerDiagnosticsAsync();
            var visible = diagnostics.Where(diagnostic => !diagnostic.IsSuppressed).ToArray();
            if (visible.Length != expected || visible.Any(diagnostic => diagnostic.Id is not "RSC001" || diagnostic.Severity is not DiagnosticSeverity.Warning || !diagnostic.GetMessage().Contains("SceneSdk.")))
                throw new Exception($"{assembly}: expected {expected}, got {string.Join("; ", visible.Select(diagnostic => diagnostic.ToString()))}\n{source}");
            checks++;
        }
    }
}