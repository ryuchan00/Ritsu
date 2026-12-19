using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME004: 「その日の 0 時」に定数を足して時刻を組み立てている箇所を検出する。
/// new DateTime(...) を使わずに「今日の 18 時」を作る書き方で、TIME001 では拾えない。
///
/// 検出する例:
///   DateTime.Today.AddHours(18)
///   now.Date.AddHours(9).AddMinutes(30)       // AddHours(9) の部分で検出
///   DateTime.Today + new TimeSpan(18, 0, 0)
///   now.Date.Add(TimeSpan.FromHours(18))
///
/// 検出しない例:
///   DateTime.Now.AddHours(1)                  // 現在時刻からの相対（1 時間後）は対象外
///   DateTime.Today.AddDays(1)                 // 日単位のずらしは対象外
///   DateTime.Today.AddHours(master.OpenHour)
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeOfDayFromConstantAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.TimeOfDayFromConstant,
        title: "その日の時刻を定数で組み立てています",
        messageFormat: "{0} で時刻を定数から組み立てています。時刻はマスタデータまたは設定から取得してください",
        category: Categories.Maintainability,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "DateTime.Today.AddHours(18) のような書き方は、時刻のハードコードと同じです。");

    private static readonly ImmutableHashSet<string> AddMethods =
        ImmutableHashSet.Create("AddHours", "AddMinutes", "AddSeconds", "AddMilliseconds", "AddTicks", "Add");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new TimeSymbols(start.Compilation);
            start.RegisterOperationAction(ctx => AnalyzeInvocation(ctx, symbols), OperationKind.Invocation);
            start.RegisterOperationAction(ctx => AnalyzeBinary(ctx, symbols), OperationKind.Binary);
        });
    }

    // DateTime.Today.AddHours(18)
    private static void AnalyzeInvocation(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IInvocationOperation)ctx.Operation;
        var method = op.TargetMethod;
        if (!symbols.IsDateTimeLike(method.ContainingType) || !AddMethods.Contains(method.Name)) return;
        if (op.Instance is null || !symbols.IsStartOfDay(op.Instance)) return;
        if (op.Arguments.Length != 1 || !symbols.IsConstantTimeValue(op.Arguments[0].Value)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), $"{method.ContainingType.Name}.{method.Name}"));
    }

    // DateTime.Today + new TimeSpan(18, 0, 0)
    private static void AnalyzeBinary(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IBinaryOperation)ctx.Operation;
        if (op.OperatorKind != BinaryOperatorKind.Add) return;

        var matched = symbols.IsStartOfDay(op.LeftOperand) && symbols.IsConstantTimeValue(op.RightOperand)
                   || symbols.IsStartOfDay(op.RightOperand) && symbols.IsConstantTimeValue(op.LeftOperand);
        if (!matched) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), "+ 演算子"));
    }
}
