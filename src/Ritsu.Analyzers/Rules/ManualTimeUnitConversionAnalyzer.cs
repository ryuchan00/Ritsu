using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME007: a time unit converted by hand.
///
/// Reported (a name with a time unit, multiplied or divided by a unit factor):
///   AutoRecoveryMinutes * 60            -> TimeSpan.FromMinutes(AutoRecoveryMinutes).TotalSeconds
///   timeoutSec * 1000                   -> TimeSpan.FromSeconds(timeoutSec).TotalMilliseconds
///   elapsedMs / 1000
///   RetentionDays * 24 * 60 * 60        (reported once, on the innermost multiplication)
///
/// Not reported:
///   count * 60                          // the name has no time unit
///   seconds.Length * 60                 // the unit word is not on the operand itself (Length)
///
/// Known false positive: "Min" meaning minimum (MinSize * 1000). Rename it (MinimumSize) or suppress.
///
/// A name counts when one of its words (camelCase, PascalCase or snake_case) is a time unit:
/// second(s), sec(s), minute(s), min(s), hour(s), hr(s), day(s), millisecond(s), millis, msec, ms.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ManualTimeUnitConversionAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.ManualTimeUnitConversion, Categories.Maintainability, DiagnosticSeverity.Warning);

    /// <summary>Factors between seconds, minutes, hours, days, milliseconds and ticks.</summary>
    private static readonly ImmutableHashSet<long> Factors = ImmutableHashSet.Create<long>(
        60, 24, 1000, 1440, 3600, 60000, 86400, 3600000, 86400000, 10000, 10000000);

    private static readonly ImmutableHashSet<string> UnitWords = ImmutableHashSet.Create(
        System.StringComparer.OrdinalIgnoreCase,
        "second", "seconds", "sec", "secs", "minute", "minutes", "min", "mins", "hour", "hours", "hr", "hrs",
        "day", "days", "millisecond", "milliseconds", "millis", "msec", "ms");

    private static readonly Regex Words = new(@"[A-Z]?[a-z]+|[A-Z]+(?![a-z])|\d+", RegexOptions.Compiled);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Binary);
    }

    private static void Analyze(OperationAnalysisContext ctx)
    {
        var op = (IBinaryOperation)ctx.Operation;
        if (op.OperatorKind is not (BinaryOperatorKind.Multiply or BinaryOperatorKind.Divide)) return;

        if (Match(op.LeftOperand, op.RightOperand, out var name, out var factor) ||
            (op.OperatorKind == BinaryOperatorKind.Multiply && Match(op.RightOperand, op.LeftOperand, out name, out factor)))
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), name, factor));
        }
    }

    private static bool Match(IOperation value, IOperation constant, out string name, out long factor)
    {
        name = "";
        factor = 0;
        if (!IsFactor(constant, out factor)) return false;

        var symbolName = value.WalkDownConversion() switch
        {
            ILocalReferenceOperation l => l.Local.Name,
            IParameterReferenceOperation p => p.Parameter.Name,
            IFieldReferenceOperation f => f.Field.Name,
            IPropertyReferenceOperation p => p.Property.Name,
            IInvocationOperation i => i.TargetMethod.Name,
            _ => null,
        };
        if (symbolName is null || !HasUnitWord(symbolName)) return false;

        name = symbolName;
        return true;
    }

    private static bool IsFactor(IOperation operation, out long factor)
    {
        factor = 0;
        var value = operation.WalkDownConversion().ConstantValue;
        if (!value.HasValue || value.Value is null) return false;
        try
        {
            var d = System.Convert.ToDouble(value.Value, System.Globalization.CultureInfo.InvariantCulture);
            if (d != System.Math.Floor(d)) return false;
            factor = (long)d;
            return Factors.Contains(factor);
        }
        catch (System.Exception e) when (e is System.FormatException or System.InvalidCastException or System.OverflowException)
        {
            return false;
        }
    }

    internal static bool HasUnitWord(string name)
    {
        foreach (Match m in Words.Matches(name))
        {
            if (UnitWords.Contains(m.Value)) return true;
        }
        return false;
    }
}
