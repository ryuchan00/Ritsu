using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME003: finds string literals shaped like a date or time.
/// It looks at the literal itself, whatever its type, so it reports the value wherever it is written:
/// a const, a readonly field, a local or an argument.
///
/// Reported:
///   const string OpenTime = "18:00";
///   const string Start = "2025/1/1";
///   DateTime.Parse("2025-01-01T10:00:00+09:00")
///   TimeSpan.Parse("18:00")
///   var s = "2025年1月1日";   // Japanese date notation
///
/// Not reported:
///   now.ToString("yyyy/MM/dd HH:mm")    // format strings contain no digits
///   "16:9"                               // a one-digit minute is not taken as a time
///   "25:00"                              // hour or minute out of range
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeStringLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.TimeStringLiteral, Categories.Maintainability, DiagnosticSeverity.Warning);

    // Time part: 18:00 / 18:00:00 / 18:00:00.123, with an optional time zone
    private const string TimePart =
        @"(?:[01]?\d|2[0-3]):[0-5]\d(?::[0-5]\d(?:\.\d{1,7})?)?(?:Z|[+-](?:[01]\d|2[0-3]):?[0-5]\d)?";

    // Date part: 2025/1/1 / 2025-01-01 / 2025.01.01 (20250101 is left out because it is too noisy)
    private const string DatePart =
        @"\d{4}([/\-.])(?:0?[1-9]|1[0-2])\1(?:0?[1-9]|[12]\d|3[01])";

    private static readonly Regex[] Patterns =
    {
        // 18:00
        new(@"^" + TimePart + @"$", RegexOptions.CultureInvariant),
        // 2025/1/1, 2025-01-01T10:00:00+09:00, 2025/1/1 18:00
        new(@"^" + DatePart + @"(?:[ T]" + TimePart + @")?$", RegexOptions.CultureInvariant),
        // Japanese notation: 2025年1月1日, 2025年1月1日 18時, 2025年1月1日 18:00
        new(@"^\d{4}年\d{1,2}月\d{1,2}日(?:\s*(?:\d{1,2}時(?:\d{1,2}分)?|" + TimePart + @"))?$", RegexOptions.CultureInvariant),
        // Japanese notation: 18時, 18時30分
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
