using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI010: the result of a Try* method is ignored, so the out value is used even when it was not found.
///
/// Reported:
///   dict.TryGetValue(key, out var value);
///   int.TryParse(text, out var n);
///   _ = queue.TryDequeue(out var item);
///
/// Not reported:
///   if (dict.TryGetValue(key, out var value)) { ... }
///   var found = dict.TryGetValue(key, out var value);
///   dict.TryAdd(key, value);       // TryAdd and TryRemove are often called for their effect
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IgnoredTryResultAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.IgnoredTryResult, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> EffectMethods = ImmutableHashSet.Create(
        "TryAdd", "TryRemove", "TrySetResult", "TrySetCanceled", "TrySetException", "TryComplete", "TryWrite");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Invocation);
    }

    private static void Analyze(OperationAnalysisContext ctx)
    {
        var op = (IInvocationOperation)ctx.Operation;
        var method = op.TargetMethod;
        if (!method.Name.StartsWith("Try", System.StringComparison.Ordinal) || method.Name.Length <= 3) return;
        if (!char.IsUpper(method.Name[3])) return;
        if (method.ReturnType.SpecialType != SpecialType.System_Boolean) return;
        if (EffectMethods.Contains(method.Name)) return;

        var ignored = op.Parent switch
        {
            IExpressionStatementOperation => true,
            ISimpleAssignmentOperation { Target: IDiscardOperation } => true,
            _ => false,
        };
        if (!ignored) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), method.Name));
    }
}
