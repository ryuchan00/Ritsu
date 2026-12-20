using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// ASYNC001: cancellation treated as normal completion, so callers cannot tell "done" from "cancelled".
///
/// Reported:
///   if (ct.IsCancellationRequested) return;                  -> ct.ThrowIfCancellationRequested();
///   if (ct.IsCancellationRequested) { Log("stop"); break; }
///   catch (OperationCanceledException) { return; }           -> let it propagate
///   catch (TaskCanceledException) { return null; }
///   var canceled = await task.SuppressCancellationThrow();   // UniTask
///
/// Not reported:
///   if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
///   catch (OperationCanceledException) { Cleanup(); throw; }
///   catch in Main and top-level statements (the end of the chain)
///   catch (OperationCanceledException) when (ct.IsCancellationRequested) { }   // the shutdown idiom
///   if (ct.IsCancellationRequested) return Task.FromCanceled(ct);             // a cancelled task
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CancellationTreatedAsSuccessAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.CancellationTreatedAsSuccess, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> CanceledExceptions = ImmutableHashSet.Create(
        "System.OperationCanceledException", "System.Threading.Tasks.TaskCanceledException");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeIf, OperationKind.Conditional);
        context.RegisterOperationAction(AnalyzeCatch, OperationKind.CatchClause);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeIf(OperationAnalysisContext ctx)
    {
        var op = (IConditionalOperation)ctx.Operation;
        if (op.Syntax is not IfStatementSyntax) return;
        if (op.Condition.WalkDownConversion() is not IPropertyReferenceOperation { Property.Name: "IsCancellationRequested" } check) return;

        var typeName = check.Property.ContainingType.ToDisplayString();
        if (typeName != "System.Threading.CancellationToken" && typeName != "System.Threading.CancellationTokenSource") return;

        var last = op.WhenTrue is IBlockOperation block ? block.Operations.LastOrDefault() : op.WhenTrue;
        if (last is not (IReturnOperation or IBranchOperation)) return;
        if (op.WhenTrue.DescendantsAndSelf().Any(o => o is IThrowOperation)) return;
        if (op.WhenTrue.DescendantsAndSelf().Any(SignalsCancellation)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Condition.Syntax.GetLocation(), check.Syntax.ToString()));
    }

    private static void AnalyzeCatch(OperationAnalysisContext ctx)
    {
        var op = (ICatchClauseOperation)ctx.Operation;
        var typeName = op.ExceptionType.ToDisplayString();
        if (!CanceledExceptions.Contains(typeName)) return;
        if (ctx.ContainingSymbol is IMethodSymbol { Name: "Main" or "<Main>$", IsStatic: true }) return;
        if (op.Handler.Descendants().Any(o => o is IThrowOperation)) return;
        if (op.Filter is not null && op.Filter.DescendantsAndSelf().Any(o => o is IPropertyReferenceOperation { Property.Name: "IsCancellationRequested" })) return;

        var location = op.Syntax is CatchClauseSyntax c ? c.CatchKeyword.GetLocation() : op.Syntax.GetLocation();
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, "catch (" + op.ExceptionType.Name + ")"));
    }

    // return Task.FromCanceled(ct); tcs.TrySetCanceled(); and similar report cancellation correctly.
    private static bool SignalsCancellation(IOperation op) =>
        op is IInvocationOperation { TargetMethod.Name: "FromCanceled" or "TrySetCanceled" or "SetCanceled" };

    private static void AnalyzeInvocation(OperationAnalysisContext ctx)
    {
        var op = (IInvocationOperation)ctx.Operation;
        if (op.TargetMethod.Name != "SuppressCancellationThrow") return;
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), "SuppressCancellationThrow()"));
    }
}
