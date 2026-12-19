using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers;

/// <summary>
/// Date/time type symbols and the checks shared by the TIME rules.
/// Built once per compilation, inside RegisterCompilationStartAction.
/// </summary>
internal sealed class TimeSymbols
{
    private static readonly string[] PointInTimeTypeNames =
    {
        "System.DateTime",
        "System.DateTimeOffset",
        "System.DateOnly",
        "System.TimeOnly",
    };

    private static readonly ImmutableHashSet<string> TimePartProperties =
        ImmutableHashSet.Create("Hour", "Minute", "Second", "TimeOfDay", "DayOfWeek");

    public INamedTypeSymbol? DateTime { get; }
    public INamedTypeSymbol? DateTimeOffset { get; }
    public INamedTypeSymbol? TimeSpan { get; }

    /// <summary>Types that represent a point in time. TimeSpan is a duration, so it is not included.</summary>
    public ImmutableHashSet<ISymbol> PointInTimeTypes { get; }

    public TimeSymbols(Compilation compilation)
    {
        DateTime = compilation.GetTypeByMetadataName("System.DateTime");
        DateTimeOffset = compilation.GetTypeByMetadataName("System.DateTimeOffset");
        TimeSpan = compilation.GetTypeByMetadataName("System.TimeSpan");

        PointInTimeTypes = ImmutableHashSet.CreateRange<ISymbol>(
            SymbolEqualityComparer.Default,
            PointInTimeTypeNames
                .Select(compilation.GetTypeByMetadataName)
                .Where(t => t is not null)
                .Cast<ISymbol>());
    }

    public bool IsPointInTime(ITypeSymbol? type) => type is not null && PointInTimeTypes.Contains(type);

    public bool IsDateTimeLike(ITypeSymbol? type) =>
        SymbolEqualityComparer.Default.Equals(type, DateTime) ||
        SymbolEqualityComparer.Default.Equals(type, DateTimeOffset);

    public bool IsTimeSpan(ITypeSymbol? type) => SymbolEqualityComparer.Default.Equals(type, TimeSpan);

    /// <summary>
    /// Whether every argument is a compile-time constant. Both a literal (10) and a const field (OpenHour)
    /// have ConstantValue.HasValue set, so magic numbers and named constants are caught by the same check.
    /// </summary>
    public static bool AllArgumentsConstant(ImmutableArray<IArgumentOperation> args) =>
        args.Length > 0 && args.All(a => a.Value.ConstantValue.HasValue);

    /// <summary>
    /// Whether every argument passed to a date/time constructor can be treated as a constant.
    /// Besides true constants, this includes static readonly fields such as TimeSpan.Zero
    /// and values built from constants such as new TimeSpan(9, 0, 0).
    /// Example: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)
    /// </summary>
    public bool AllArgumentsConstantLike(ImmutableArray<IArgumentOperation> args) =>
        args.Length > 0 && args.All(a =>
            IsConstantTimeValue(a.Value)
            || a.Value.WalkDownConversion() is IFieldReferenceOperation { Field: { IsStatic: true, IsReadOnly: true } f }
               && IsTimeSpan(f.ContainingType));

    /// <summary>
    /// Whether the operand is a time or duration made of constants. Used for the other side of a comparison or addition.
    /// Examples: 10, new TimeSpan(18, 0, 0), new TimeOnly(9, 30), TimeSpan.FromHours(18)
    /// </summary>
    public bool IsConstantTimeValue(IOperation operation)
    {
        var op = operation.WalkDownConversion();
        if (op.ConstantValue.HasValue) return true;

        switch (op)
        {
            case IObjectCreationOperation creation when IsPointInTime(creation.Type) || IsTimeSpan(creation.Type):
                return AllArgumentsConstant(creation.Arguments);

            case IInvocationOperation invocation
                when IsTimeSpan(invocation.TargetMethod.ContainingType)
                     && invocation.TargetMethod.IsStatic
                     && invocation.TargetMethod.Name.StartsWith("From"):
                return AllArgumentsConstant(invocation.Arguments);

            default:
                return false;
        }
    }

    /// <summary>
    /// For a reference to Hour, Minute, TimeOfDay, DayOfWeek and so on of DateTime / DateTimeOffset,
    /// returns a name such as "DateTime.Hour". Otherwise returns null.
    /// </summary>
    public string? GetTimePart(IOperation operation)
    {
        if (operation.WalkDownConversion() is IPropertyReferenceOperation prop
            && IsDateTimeLike(prop.Property.ContainingType)
            && TimePartProperties.Contains(prop.Property.Name))
        {
            return $"{prop.Property.ContainingType.Name}.{prop.Property.Name}";
        }
        return null;
    }

    /// <summary>
    /// Whether the expression means midnight of a day: DateTime.Today or x.Date.
    /// </summary>
    public bool IsStartOfDay(IOperation operation) =>
        operation.WalkDownConversion() is IPropertyReferenceOperation prop
        && IsDateTimeLike(prop.Property.ContainingType)
        && prop.Property.Name is "Today" or "Date";
}

internal static class OperationExtensions
{
    /// <summary>Strips implicit conversions (int to long and so on) and returns the operand inside.</summary>
    public static IOperation WalkDownConversion(this IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }
        return operation;
    }
}
