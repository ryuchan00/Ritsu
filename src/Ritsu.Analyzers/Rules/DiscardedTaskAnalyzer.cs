using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI010: a Task thrown away with "_ =".
///
/// "_ = SendAsync();" is the shortest way to silence CS4014 (call not awaited), so an AI writes it.
/// The work runs unobserved: an exception in it is lost and nothing waits for it to finish.
///
/// Reported, for any awaitable result (Task, ValueTask, UniTask ...):
///   _ = SendAsync();
///   _ = Task.Run(() => Work());
///
/// Fix: await it, or hand it to the project's fire-and-forget helper that logs failures
/// (for UniTask, .Forget()).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedTaskAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.DiscardedTask, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(ctx =>
        {
            var assignment = (ISimpleAssignmentOperation)ctx.Operation;
            if (assignment.Target is not IDiscardOperation) return;
            if (!IsAwaitable(assignment.Value.Type)) return;
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, assignment.Syntax.GetLocation(), assignment.Value.Syntax.ToString()));
        }, OperationKind.SimpleAssignment);
    }

    /// <summary>A type with an instance GetAwaiter() method, the shape await looks for.</summary>
    private static bool IsAwaitable(ITypeSymbol? type) =>
        type is not null
        && type.GetMembers("GetAwaiter").OfType<IMethodSymbol>().Any(m => !m.IsStatic && m.Parameters.Length == 0);
}
