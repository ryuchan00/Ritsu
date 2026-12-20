using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME010: a time zone or UTC offset written in the code.
///
/// Reported:
///   TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time")   // also fails on Linux, which uses "Asia/Tokyo"
///   new DateTimeOffset(dateTime, TimeSpan.FromHours(9))
///   value.ToOffset(new TimeSpan(9, 0, 0))
///   DateTime.UtcNow.AddHours(9)                                   // converting UTC to JST by hand (offsets: ritsu.time010.utc_offsets, default 9 and -9)
///
/// Not reported:
///   TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)      // from configuration
///   new DateTimeOffset(dateTime, TimeSpan.Zero)                   // UTC
///   TimeZoneInfo.ConvertTimeFromUtc(utc, zone)
///   DateTime.UtcNow.AddHours(1)                                   // an expiry, not a time zone
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedTimeZoneAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.HardcodedTimeZone, Categories.Maintainability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new TimeSymbols(start.Compilation);
            var timeZoneInfo = start.Compilation.GetTypeByMetadataName("System.TimeZoneInfo");
            var dateTimeOffset = start.Compilation.GetTypeByMetadataName("System.DateTimeOffset");

            start.RegisterOperationAction(ctx =>
            {
                var op = (IInvocationOperation)ctx.Operation;
                var method = op.TargetMethod;

                // TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time")
                if (SymbolEqualityComparer.Default.Equals(method.ContainingType, timeZoneInfo) &&
                    method.Name is "FindSystemTimeZoneById" or "TryFindSystemTimeZoneById" &&
                    op.Arguments.Length > 0 &&
                    op.Arguments[0].Value.ConstantValue is { HasValue: true, Value: string id })
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Arguments[0].Syntax.GetLocation(), $"\"{id}\""));
                    return;
                }

                // value.ToOffset(TimeSpan.FromHours(9))
                if (method.Name == "ToOffset" && SymbolEqualityComparer.Default.Equals(method.ContainingType, dateTimeOffset) &&
                    op.Arguments.Length == 1 && IsFixedOffset(op.Arguments[0].Value, symbols))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Arguments[0].Syntax.GetLocation(), op.Arguments[0].Syntax.ToString()));
                    return;
                }

                // DateTime.UtcNow.AddHours(9)
                if (method.Name == "AddHours" && op.Instance is { } instance && IsUtc(instance) &&
                    op.Arguments.Length == 1 && op.Arguments[0].Value.ConstantValue.HasValue &&
                    IsUtcOffset(ctx, op.Arguments[0].Value.ConstantValue.Value))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), op.Syntax.ToString()));
                }
            }, OperationKind.Invocation);

            // new DateTimeOffset(..., TimeSpan.FromHours(9))
            start.RegisterOperationAction(ctx =>
            {
                var op = (IObjectCreationOperation)ctx.Operation;
                if (!SymbolEqualityComparer.Default.Equals(op.Type, dateTimeOffset)) return;
                foreach (var arg in op.Arguments)
                {
                    if (arg.Parameter?.Name == "offset" && IsFixedOffset(arg.Value, symbols))
                    {
                        ctx.ReportDiagnostic(Diagnostic.Create(Rule, arg.Syntax.GetLocation(), arg.Syntax.ToString()));
                    }
                }
            }, OperationKind.ObjectCreation);
        });
    }

    // A constant TimeSpan other than TimeSpan.Zero.
    private static bool IsFixedOffset(IOperation value, TimeSymbols symbols)
    {
        var op = value.WalkDownConversion();
        if (op is IFieldReferenceOperation) return false;
        return symbols.IsConstantTimeValue(op) && !op.ConstantValue.HasValue;
    }

    /// <summary>
    /// Hours that mean "a time zone" rather than "an hour later". Default 9 (JST) and -9;
    /// set others with ritsu.time010.utc_offsets = 9, 8, -5
    /// </summary>
    private static bool IsUtcOffset(OperationAnalysisContext ctx, object? value)
    {
        if (value is null) return false;
        var hours = System.Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
        var offsets = new[] { 9.0, -9.0 };
        var options = ctx.Options.AnalyzerConfigOptionsProvider.GetOptions(ctx.Operation.Syntax.SyntaxTree);
        if (options.TryGetValue("ritsu.time010.utc_offsets", out var configured))
        {
            offsets = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(
                System.Linq.Enumerable.Where(configured.Split(','), x => double.TryParse(x.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)),
                x => double.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)));
        }
        return System.Array.IndexOf(offsets, hours) >= 0;
    }

    private static bool IsUtc(IOperation instance) => instance.WalkDownConversion() switch
    {
        IPropertyReferenceOperation { Property.Name: "UtcNow" } => true,
        IInvocationOperation { TargetMethod.Name: "ToUniversalTime" or "GetUtcNow" } => true,
        _ => false,
    };
}
