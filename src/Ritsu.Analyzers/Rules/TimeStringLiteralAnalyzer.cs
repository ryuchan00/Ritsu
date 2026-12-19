using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME003: 時刻・日付の形をした文字列リテラルを検出する。
/// 型を問わず文字列リテラルそのものを見るので、const / readonly / ローカル変数 / 引数のどこに書いても拾える。
///
/// 検出する例:
///   const string OpenTime = "18:00";
///   const string Start = "2025/1/1";
///   DateTime.Parse("2025-01-01T10:00:00+09:00")
///   TimeSpan.Parse("18:00")
///   var s = "2025年1月1日";
///
/// 検出しない例:
///   now.ToString("yyyy/MM/dd HH:mm")    // 書式文字列（数字を含まない）
///   "16:9"                               // 分が 1 桁なので時刻とみなさない
///   "25:00"                              // 時・分の範囲外
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeStringLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticIds.TimeStringLiteral,
        title: "時刻・日付の文字列がハードコードされています",
        messageFormat: "文字列 \"{0}\" は時刻・日付として書かれています。マスタデータまたは設定から取得してください",
        category: Categories.Maintainability,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "時刻・日付を文字列で埋め込むと、変更のたびにコード修正とリリースが必要になります。");

    // 時刻部分（18:00 / 18:00:00 / 18:00:00.123 / タイムゾーン付き）
    private const string TimePart =
        @"(?:[01]?\d|2[0-3]):[0-5]\d(?::[0-5]\d(?:\.\d{1,7})?)?(?:Z|[+-](?:[01]\d|2[0-3]):?[0-5]\d)?";

    // 日付部分（2025/1/1 / 2025-01-01 / 2025.01.01 / 20250101 は誤検知が多いので対象外）
    private const string DatePart =
        @"\d{4}([/\-.])(?:0?[1-9]|1[0-2])\1(?:0?[1-9]|[12]\d|3[01])";

    private static readonly Regex[] Patterns =
    {
        // 18:00
        new(@"^" + TimePart + @"$", RegexOptions.CultureInvariant),
        // 2025/1/1, 2025-01-01T10:00:00+09:00, 2025/1/1 18:00
        new(@"^" + DatePart + @"(?:[ T]" + TimePart + @")?$", RegexOptions.CultureInvariant),
        // 2025年1月1日, 2025年1月1日 18時, 2025年1月1日 18:00
        new(@"^\d{4}年\d{1,2}月\d{1,2}日(?:\s*(?:\d{1,2}時(?:\d{1,2}分)?|" + TimePart + @"))?$", RegexOptions.CultureInvariant),
        // 18時, 18時30分
        new(@"^(?:[01]?\d|2[0-3])時(?:[0-5]?\d分)?$", RegexOptions.CultureInvariant),
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Literal);
    }

    private static void Analyze(OperationAnalysisContext ctx)
    {
        var op = (ILiteralOperation)ctx.Operation;
        if (op.ConstantValue is not { HasValue: true, Value: string text }) return;
        if (!LooksLikeTime(text.Trim())) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), text));
    }

    internal static bool LooksLikeTime(string text)
    {
        if (text.Length < 4 || text.Length > 40) return false;
        foreach (var pattern in Patterns)
        {
            if (pattern.IsMatch(text)) return true;
        }
        return false;
    }
}
