using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME008: a date/time format string written inline where it is used.
///
/// Reported:
///   now.ToString("yyyy-MM-dd")
///   DateTime.ParseExact(text, "yyyy/MM/dd HH:mm", null)
///   $"{now:yyyy-MM-dd}"
///   string.Format("{0:yyyy/MM/dd}", now)
///
/// Not reported:
///   const string DateFormat = "yyyy-MM-dd";      // one place that defines the format
///   static readonly string DateFormat = "yyyy-MM-dd";
///   now.ToString("o")                            // standard formats
///   now.ToString(Formats.Date)
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InlineDateFormatAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.InlineDateFormat, Categories.Maintainability, DiagnosticSeverity.Warning);

    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.Compiled;

    /// <summary>Only format characters and separators.</summary>
    private static readonly Regex Shape = new(@"^[yMdHhmsfFtzKg\-/:. T,'年月日時分秒()（）]+$", Options);

    /// <summary>Tokens that make it a date/time format. At least two are needed.</summary>
    private static readonly Regex Token = new(@"y{2,4}|M{2,4}|d{2,4}|HH|hh|mm|ss|f{2,7}|tt|zzz", Options);

    /// <summary>The format part of a composite format item: {0:yyyy-MM-dd}.</summary>
    private static readonly Regex CompositeItem = new(@"\{\d+(?:,-?\d+)?:([^}]+)\}", Options);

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
        if (op.ConstantValue.Value is not string text) return;
        if (IsDefinition(op)) return;

        var format = IsDateFormat(text) ? text : FindCompositeFormat(text);
        if (format is null) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), format));
    }

    public static bool IsDateFormat(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length < 4 || trimmed.Length > 40) return false;
        if (!Shape.IsMatch(trimmed)) return false;
        return Token.Matches(trimmed).Count >= 2;
    }

    private static string? FindCompositeFormat(string text)
    {
        foreach (Match m in CompositeItem.Matches(text))
        {
            if (IsDateFormat(m.Groups[1].Value)) return m.Groups[1].Value;
        }
        return null;
    }

    // The initializer of a const or readonly field: that is where the format is defined once.
    private static bool IsDefinition(IOperation op)
    {
        for (var p = op.Parent; p is not null; p = p.Parent)
        {
            if (p is IFieldInitializerOperation init)
            {
                foreach (var field in init.InitializedFields)
                {
                    if (field.IsConst || field.IsReadOnly) return true;
                }
                return false;
            }
            if (p is IPropertyInitializerOperation) return false;
            if (p is IBlockOperation || p is IMethodBodyBaseOperation) return false;
        }
        return false;
    }
}
