using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers;

/// <summary>
/// 時刻関連の型シンボルと、複数ルールで共通の判定をまとめたもの。
/// コンパイルごとに 1 回だけ作る（RegisterCompilationStartAction 内で生成）。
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

    /// <summary>「ある時点」を表す型（TimeSpan は期間なので含めない）。</summary>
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
    /// 引数がすべてコンパイル時定数か。リテラル（10）も const フィールド（OpenHour）も
    /// ConstantValue.HasValue が true になるので、マジックナンバーと名前付き定数を同じ判定で拾える。
    /// </summary>
    public static bool AllArgumentsConstant(ImmutableArray<IArgumentOperation> args) =>
        args.Length > 0 && args.All(a => a.Value.ConstantValue.HasValue);

    /// <summary>
    /// 時刻型の生成に渡す引数として「定数とみなせる」か。
    /// 純粋な定数に加え、TimeSpan.Zero のような static readonly フィールドや
    /// new TimeSpan(9, 0, 0) のような定数でできた値も含める。
    /// 例: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)
    /// </summary>
    public bool AllArgumentsConstantLike(ImmutableArray<IArgumentOperation> args) =>
        args.Length > 0 && args.All(a =>
            IsConstantTimeValue(a.Value)
            || a.Value.WalkDownConversion() is IFieldReferenceOperation { Field: { IsStatic: true, IsReadOnly: true } f }
               && IsTimeSpan(f.ContainingType));

    /// <summary>
    /// 「定数でできた時刻・期間」か。比較や加算の相手側の判定に使う。
    /// 例: 10, new TimeSpan(18, 0, 0), new TimeOnly(9, 30), TimeSpan.FromHours(18)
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
    /// DateTime / DateTimeOffset の Hour・Minute・TimeOfDay・DayOfWeek などの参照なら
    /// "DateTime.Hour" の形で返す。それ以外は null。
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
    /// 「その日の 0 時」を表す式か。DateTime.Today、xxx.Date が該当する。
    /// </summary>
    public bool IsStartOfDay(IOperation operation) =>
        operation.WalkDownConversion() is IPropertyReferenceOperation prop
        && IsDateTimeLike(prop.Property.ContainingType)
        && prop.Property.Name is "Today" or "Date";
}

internal static class OperationExtensions
{
    /// <summary>暗黙の型変換（int → long など）を剥がして中身を返す。</summary>
    public static IOperation WalkDownConversion(this IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }
        return operation;
    }
}
