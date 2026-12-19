using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME002: 時刻の一部（時・分・秒・曜日・TimeOfDay）を定数と比較している箇所を検出する。
/// 営業時間・キャンペーン時間など、マスタデータで持つべき値がコードに埋まっている典型パターン。
///
/// 検出する例:
///   if (DateTime.Now.Hour >= 10) ...
///   if (now.TimeOfDay &lt; new TimeSpan(18, 0, 0)) ...
///   if (now.DayOfWeek == DayOfWeek.Sunday) ...
///   if (now.Hour is >= 10 and &lt; 18) ...
///   switch (now.Hour) { case 12: ... }
///   now.Hour switch { &lt; 12 => "午前", _ => "午後" }
///
/// 検出しない例:
///   if (now.Hour >= master.OpenHour) ...
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeCompareWithLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.TimeCompareWithLiteral,
        title: "時刻を定数と比較しています",
        messageFormat: "{0} を定数と比較しています。比較対象の時刻はマスタデータから取得してください",
        category: Categories.Maintainability,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "営業時間や受付期間などの判定に使う時刻は、マスタデータで管理してください。");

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
    /// パターンに定数（12）や比較（>= 10）が含まれるか。
    /// `now.Hour is int h` のような宣言パターンだけなら false。
    /// </summary>
    private static bool HasConstantPattern(IPatternOperation pattern) =>
        pattern.DescendantsAndSelf().Any(o => o is IConstantPatternOperation or IRelationalPatternOperation);

    private static bool IsComparison(BinaryOperatorKind kind) => kind is
        BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals or
        BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual or
        BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual;
}
