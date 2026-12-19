using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME002: finds a part of a time (hour, minute, second, day of week, TimeOfDay) compared with a constant.
/// This is the usual shape of business hours or campaign periods that belong in master data.
///
/// Reported:
///   if (DateTime.Now.Hour >= 10) ...
///   if (now.TimeOfDay &lt; new TimeSpan(18, 0, 0)) ...
///   if (now.DayOfWeek == DayOfWeek.Sunday) ...
///   if (now.Hour is >= 10 and &lt; 18) ...
///   switch (now.Hour) { case 12: ... }
///   now.Hour switch { &lt; 12 => "AM", _ => "PM" }
///
/// Not reported:
///   if (now.Hour >= master.OpenHour) ...
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeCompareWithLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.TimeCompareWithLiteral, Categories.Maintainability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new TimeSymbols(start.Compilation);
            start.RegisterOperationAction(ctx => AnalyzeBinary(ctx, symbols), OperationKind.Binary);
            start.RegisterOperationAction(ctx => AnalyzeIsPattern(ctx, symbols), OperationKind.IsPattern);
            start.RegisterOperationAction(ctx => AnalyzeSwitch(ctx, symbols), OperationKind.Switch);
            start.RegisterOperationAction(ctx => AnalyzeSwitchExpression(ctx, symbols), OperationKind.SwitchExpression);
        });
    }

    // now.Hour >= 10
    private static void AnalyzeBinary(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IBinaryOperation)ctx.Operation;
        if (!IsComparison(op.OperatorKind)) return;

        var timePart = symbols.GetTimePart(op.LeftOperand) is { } left && symbols.IsConstantTimeValue(op.RightOperand) ? left
                     : symbols.GetTimePart(op.RightOperand) is { } right && symbols.IsConstantTimeValue(op.LeftOperand) ? right
                     : null;
        if (timePart is null) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), timePart));
    }

    // now.Hour is >= 10 and < 18
    private static void AnalyzeIsPattern(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IIsPatternOperation)ctx.Operation;
        if (symbols.GetTimePart(op.Value) is { } timePart && HasConstantPattern(op.Pattern))
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), timePart));
    }

    // switch (now.Hour) { case 12: ... }
    private static void AnalyzeSwitch(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (ISwitchOperation)ctx.Operation;
        var hasConstantCase = op.Cases.SelectMany(c => c.Clauses).Any(clause => clause switch
        {
            ISingleValueCaseClauseOperation or IRelationalCaseClauseOperation => true,
            IPatternCaseClauseOperation p => HasConstantPattern(p.Pattern),
            _ => false,
        });
        if (symbols.GetTimePart(op.Value) is { } timePart && hasConstantCase)
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Value.Syntax.GetLocation(), timePart));
    }

    // now.Hour switch { < 12 => ..., _ => ... }
    private static void AnalyzeSwitchExpression(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (ISwitchExpressionOperation)ctx.Operation;
        if (symbols.GetTimePart(op.Value) is { } timePart && op.Arms.Any(arm => HasConstantPattern(arm.Pattern)))
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Value.Syntax.GetLocation(), timePart));
    }

    /// <summary>
    /// Whether the pattern contains a constant (12) or a relational pattern (>= 10).
    /// False for a pure declaration pattern such as `now.Hour is int h`.
    /// </summary>
    private static bool HasConstantPattern(IPatternOperation pattern) =>
        pattern.DescendantsAndSelf().Any(o => o is IConstantPatternOperation or IRelationalPatternOperation);

    private static bool IsComparison(BinaryOperatorKind kind) => kind is
        BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals or
        BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual or
        BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual;
}
