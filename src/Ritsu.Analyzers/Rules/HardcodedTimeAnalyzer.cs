using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME001: 時刻型を定数で生成している箇所を検出する。
///
/// 検出する例:
///   new DateTime(2022, 2, 2)
///   static readonly DateTime Start = new(2025, 1, 1, 10, 0, 0);   // target-typed new も同じ
///   new TimeOnly(OpenHour, 0)                                      // const int OpenHour = 18;
///   DateTimeOffset.FromUnixTimeSeconds(1735657200)
///
/// 検出しない例:
///   new DateTime(year, month, day)       // 変数から組み立てている
///   TimeSpan.FromSeconds(30)             // 期間（タイムアウト等）は対象外
///
/// 文字列から作るケース（DateTime.Parse("2025/1/1")）は TIME003 が文字列側で検出する。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedTimeAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.HardcodedTime,
        title: "時刻がハードコードされています",
        messageFormat: "{0} に定数の時刻が渡されています。マスタデータまたは設定から取得してください",
        category: Categories.Maintainability,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "時刻を定数で埋め込むと、変更のたびにコード修正とリリースが必要になります。");

    /// <summary>数値から時刻を作る静的メソッド。</summary>
    private static readonly ImmutableHashSet<string> FactoryMethods = ImmutableHashSet.Create(
        "FromUnixTimeSeconds", "FromUnixTimeMilliseconds", "FromBinary", "FromFileTime",
        "FromFileTimeUtc", "FromOADate", "FromDateTime", "FromTimeSpan", "FromDayNumber", "SpecifyKind");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new TimeSymbols(start.Compilation);

            start.RegisterOperationAction(ctx => AnalyzeObjectCreation(ctx, symbols), OperationKind.ObjectCreation);
            start.RegisterOperationAction(ctx => AnalyzeInvocation(ctx, symbols), OperationKind.Invocation);
        });
    }

    // new DateTime(...) / new(...) / new TimeOnly(...) など
    private static void AnalyzeObjectCreation(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IObjectCreationOperation)ctx.Operation;
        if (!symbols.IsPointInTime(op.Type)) return;
        if (!symbols.AllArgumentsConstantLike(op.Arguments)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), op.Type!.Name));
    }

    // DateTimeOffset.FromUnixTimeSeconds(1735657200) など
    private static void AnalyzeInvocation(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IInvocationOperation)ctx.Operation;
        var method = op.TargetMethod;
        if (!method.IsStatic || !symbols.IsPointInTime(method.ContainingType)) return;
        if (!FactoryMethods.Contains(method.Name)) return;
        if (!TimeSymbols.AllArgumentsConstant(op.Arguments)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(
            Rule, op.Syntax.GetLocation(), $"{method.ContainingType.Name}.{method.Name}"));
    }
}
