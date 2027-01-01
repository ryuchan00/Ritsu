using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// ASYNC005: an async void method that is not an event handler.
///
/// Nobody can await an async void method, and an exception in it is rethrown on the thread pool or
/// synchronization context, where the caller cannot catch it and it crashes the process or is lost.
/// An AI writes this when it wants "fire and forget" or forgets the return type:
///   async void SaveAsync() { await db.SaveChangesAsync(); }
///
/// Fix: return Task and await it:
///   async Task SaveAsync() { await db.SaveChangesAsync(); }
///   await SaveAsync();
///
/// Not reported:
///   async void OnClick(object sender, EventArgs e)   event handlers are the one sanctioned use of async void
///   override, or an interface implementation         the signature is fixed by someone else
///   methods of a UnityEngine.MonoBehaviour subclass  Unity's synchronization context logs the exception
///   local functions                                  a method symbol action does not see them
///   any code in a project that references UniTask, where UNITY003 reports every async void method
/// ASYNC004 reports async lambdas that become async void.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidMethodAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.AsyncVoidMethod, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName("Cysharp.Threading.Tasks.UniTask") is not null) return;
            var eventArgs = compilation.GetTypeByMetadataName("System.EventArgs");
            var monoBehaviour = compilation.GetTypeByMetadataName("UnityEngine.MonoBehaviour");

            start.RegisterSymbolAction(ctx =>
            {
                var method = (IMethodSymbol)ctx.Symbol;
                if (!method.IsAsync || !method.ReturnsVoid) return;
                if (IsAllowed(method, eventArgs, monoBehaviour)) return;
                foreach (var location in method.Locations)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
                }
            }, SymbolKind.Method);
        });
    }

    private static bool IsAllowed(IMethodSymbol method, INamedTypeSymbol? eventArgs, INamedTypeSymbol? monoBehaviour) =>
        IsEventHandler(method, eventArgs)
        || method.IsOverride
        || ImplementsInterfaceMember(method)
        || DerivesFrom(method.ContainingType, monoBehaviour);

    private static bool IsEventHandler(IMethodSymbol method, INamedTypeSymbol? eventArgs) =>
        method.Parameters.Length == 2
        && method.Parameters[0].Type.SpecialType == SpecialType.System_Object
        && DerivesFrom(method.Parameters[1].Type, eventArgs);

    private static bool ImplementsInterfaceMember(IMethodSymbol method) =>
        method.ContainingType.AllInterfaces
            .SelectMany(i => i.GetMembers())
            .Any(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member), method));

    private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol? baseType)
    {
        if (baseType is null) return false;
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType)) return true;
        }
        return false;
    }
}
