using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME011: a well-known duration written as a plain number.
///
/// Reported:
///   if (elapsed > 86400)                  // 1 day in seconds
///   cache.Set(key, value, 3600);          // 1 hour in seconds
///   var limit = 36000;                    // 10 hours in seconds
///   var ms = 60 * 60 * 1000;              // 1 hour in milliseconds (reported once, on the whole expression)
///
/// Numbers that count: whole hours in seconds (3600, 7200, ... up to 1 day), whole days in seconds
/// (86400, 604800, 2592000, 31536000 ...), the same in milliseconds, and 1440 / 10080 (a day / a week in minutes).
/// 60, 24 and 1000 alone are too common to report.
///
/// Not reported:
///   const int SecondsPerDay = 86400;      // a named definition (const or readonly field)
///   minutes * 3600                        // TIME007 reports conversions of values named with a unit
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DurationNumberAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.DurationNumber, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly ImmutableDictionary<long, string> Durations = BuildDurations();

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Literal, OperationKind.Binary);
    }

    private static void Analyze(OperationAnalysisContext ctx)
    {
        var op = ctx.Operation;
        if (!op.ConstantValue.HasValue || op.ConstantValue.Value is null) return;
        if (op.Type is null || !IsNumber(op.Type)) return;

        // Report a folded expression (60 * 60 * 24) once, at its top.
        if (op.Parent is IBinaryOperation parent && parent.ConstantValue.HasValue) return;
        if (op.Parent is IConversionOperation conv && conv.Parent is IBinaryOperation p2 && p2.ConstantValue.HasValue) return;

        long value;
        try
        {
            var d = System.Convert.ToDouble(op.ConstantValue.Value, System.Globalization.CultureInfo.InvariantCulture);
            if (d != System.Math.Floor(d)) return;
            value = (long)d;
        }
        catch (System.Exception e) when (e is System.FormatException or System.InvalidCastException or System.OverflowException)
        {
            return;
        }

        if (!Durations.TryGetValue(value, out var meaning)) return;
        if (IsDefinition(op) || IsConversionOfNamedValue(op)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), op.Syntax.ToString(), meaning));
    }

    // TIME007 reports "minutes * 60"-style conversions; do not report the factor twice.
    private static bool IsConversionOfNamedValue(IOperation op)
    {
        var current = op.Parent is IConversionOperation c ? c : op;
        if (current.Parent is not IBinaryOperation { OperatorKind: BinaryOperatorKind.Multiply or BinaryOperatorKind.Divide } binary) return false;
        var other = ReferenceEquals(binary.LeftOperand, current) ? binary.RightOperand : binary.LeftOperand;
        if (other.ConstantValue.HasValue) return false;
        var name = other.WalkDownConversion() switch
        {
            ILocalReferenceOperation l => l.Local.Name,
            IParameterReferenceOperation p => p.Parameter.Name,
            IFieldReferenceOperation f => f.Field.Name,
            IPropertyReferenceOperation p => p.Property.Name,
            IInvocationOperation i => i.TargetMethod.Name,
            _ => null,
        };
        return name is not null && ManualTimeUnitConversionAnalyzer.HasUnitWord(name);
    }

    private static bool IsDefinition(IOperation op)
    {
        for (var p = op.Parent; p is not null; p = p.Parent)
        {
            if (p is IFieldInitializerOperation init)
            {
                foreach (var f in init.InitializedFields) if (f.IsConst || f.IsReadOnly) return true;
                return false;
            }
            if (p is IVariableDeclarationOperation decl)
            {
                foreach (var d in decl.Declarators) if (d.Symbol.IsConst) return true;
                return false;
            }
            if (p is IBlockOperation or IMethodBodyBaseOperation or IArgumentOperation) return false;
        }
        return false;
    }

    private static bool IsNumber(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_UInt32 or SpecialType.System_UInt64 or
        SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Decimal;

    private static ImmutableDictionary<long, string> BuildDurations()
    {
        var d = new Dictionary<long, string>();
        for (var h = 1; h <= 23; h++)
        {
            d[h * 3600L] = $"TimeSpan.FromHours({h}).TotalSeconds";
            d[h * 3600000L] = $"TimeSpan.FromHours({h}).TotalMilliseconds";
        }
        foreach (var days in new[] { 1, 2, 3, 7, 14, 28, 30, 31, 90, 365 })
        {
            d[days * 86400L] = $"TimeSpan.FromDays({days}).TotalSeconds";
            d[days * 86400000L] = $"TimeSpan.FromDays({days}).TotalMilliseconds";
        }
        d[1440] = "TimeSpan.FromDays(1).TotalMinutes";
        d[10080] = "TimeSpan.FromDays(7).TotalMinutes";
        return d.ToImmutableDictionary();
    }
}
