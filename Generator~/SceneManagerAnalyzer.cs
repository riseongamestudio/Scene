using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RiseOn.Scene.Analyzers {
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SceneManagerAnalyzer : DiagnosticAnalyzer {
        private static readonly DiagnosticDescriptor nativeMutation = new(
            "RSC001", "Route scene changes through SceneSdk",
            "SceneManager.{0} bypasses Scene ownership; use {1}",
            "RiseOn.Scene", DiagnosticSeverity.Warning, true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(nativeMutation);

        public override void Initialize(AnalysisContext context) {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(Start);

            static void Start(CompilationStartAnalysisContext context) {
                if (context.Compilation.AssemblyName is "RiseOn.Scene" or "RiseOn.Scene.Core" or "RiseOn.Scene.Editor" or
                    "RiseOn.Scene.Requirements" or "RiseOn.Scene.Tests" or "RiseOn.Scene.Editor.Tests" or
                    "RiseOn.Scene.Samples" or "RiseOn.Scene.Samples.Editor") return;
                if (!context.Compilation.SourceModule.ReferencedAssemblySymbols.Any(assembly => assembly.Name is "RiseOn.Scene" or "RiseOn.Scene.Core")) return;
                var manager = context.Compilation.GetTypeByMetadataName("UnityEngine.SceneManagement.SceneManager");
                if (manager == null) return;
                context.RegisterOperationAction(operation => {
                    var method = operation.Operation is IInvocationOperation invocation ? invocation.TargetMethod : ((IMethodReferenceOperation)operation.Operation).Method;
                    if (!SymbolEqualityComparer.Default.Equals(method.ContainingType, manager)) return;
                    var replacement = method.Name switch {
                        "LoadScene" or "LoadSceneAsync" => "SceneSdk.Load/Reload or SceneSdk.LoadAdditive",
                        "UnloadScene" or "UnloadSceneAsync" => "SceneSdk.Unload with the exact additive handle",
                        "SetActiveScene" => "SceneSdk.Load/Reload to replace Current",
                        _ => null
                    };
                    if (replacement != null) operation.ReportDiagnostic(Diagnostic.Create(nativeMutation, operation.Operation.Syntax.GetLocation(), method.Name, replacement));
                }, OperationKind.Invocation, OperationKind.MethodReference);
            }
        }
    }
}