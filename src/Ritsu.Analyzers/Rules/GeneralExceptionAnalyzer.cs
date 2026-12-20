using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI008 / AI009: general exception types.
///
/// AI008 - a general exception is thrown, so callers cannot catch it selectively:
///   throw new Exception("not found");          -> throw new KeyNotFoundException(...) or a custom exception
///   throw new ApplicationException(...);
///   throw new SystemException(...);
///
/// AI009 - every exception is caught, including bugs (NullReferenceException) and cancellation:
///   catch (Exception ex) { logger.LogError(ex, "..."); }
///   catch { ... }
///
/// AI009 is not reported when the block rethrows (throw; or throw new X(..., ex)), when the catch has a
/// "when" filter, or in Main and top-level statements, where a last-resort handler belongs.
/// An empty catch is also reported by AI007.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GeneralExceptionAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ThrowRule =
        Resources.Descriptor(DiagnosticIds.GeneralExceptionThrown, Categories.Reliability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor CatchRule =
        Resources.Descriptor(DiagnosticIds.GeneralExceptionCaught, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> GeneralTypes = ImmutableHashSet.Create(
        "System.Exception", "System.ApplicationException", "System.SystemException");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(ThrowRule, CatchRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeThrow, OperationKind.Throw);
        context.RegisterOperationAction(AnalyzeCatch, OperationKind.CatchClause);
    }

    private static void AnalyzeThrow(OperationAnalysisContext ctx)
    {
        var op = (IThrowOperation)ctx.Operation;
        if (op.Exception?.WalkDownConversion() is not IObjectCreationOperation creation) return;
        if (creation.Type is null || !GeneralTypes.Contains(creation.Type.ToDisplayString())) return;

        ctx.ReportDiagnostic(Diagnostic.Create(ThrowRule, creation.Syntax.GetLocation(), creation.Type.Name));
    }

    private static void AnalyzeCatch(OperationAnalysisContext ctx)
    {
        var op = (ICatchClauseOperation)ctx.Operation;
        if (op.Filter is not null) return;

        // A bare catch has ExceptionType System.Object.
        var type = op.ExceptionType.ToDisplayString();
        if (type != "System.Exception" && op.ExceptionType.SpecialType != SpecialType.System_Object) return;

        if (IsEntryPoint(ctx.ContainingSymbol)) return;
        if (Rethrows(op.Handler)) return;

        var location = op.Syntax is Microsoft.CodeAnalysis.CSharp.Syntax.CatchClauseSyntax c
            ? c.CatchKeyword.GetLocation()
            : op.Syntax.GetLocation();
        ctx.ReportDiagnostic(Diagnostic.Create(CatchRule, location, type == "System.Exception" ? "Exception" : "catch"));
    }

    private static bool IsEntryPoint(ISymbol symbol) =>
        symbol is IMethodSymbol { Name: "Main" or "<Main>$", IsStatic: true };

    private static bool Rethrows(IOperation handler)
    {
        foreach (var op in handler.Descendants())
        {
            if (op is IThrowOperation) return true;
        }
        return false;
    }
}
