using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME001: finds date/time values built from constants.
///
/// Reported:
///   new DateTime(2022, 2, 2)
///   static readonly DateTime Start = new(2025, 1, 1, 10, 0, 0);   // target-typed new as well
///   new TimeOnly(OpenHour, 0)                                      // const int OpenHour = 18;
///   DateTimeOffset.FromUnixTimeSeconds(1735657200)
///
/// Not reported:
///   new DateTime(year, month, day)       // built from variables
///   TimeSpan.FromSeconds(30)             // durations (timeouts and so on) are out of scope
///
/// Values parsed from strings (DateTime.Parse("2025/1/1")) are reported by TIME003 on the string itself.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HardcodedTimeAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.HardcodedTime, Categories.Maintainability, DiagnosticSeverity.Warning);

    /// <summary>Static methods that build a point in time from numbers.</summary>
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

    // new DateTime(...), new(...), new TimeOnly(...) and so on
    private static void AnalyzeObjectCreation(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IObjectCreationOperation)ctx.Operation;
        if (!symbols.IsPointInTime(op.Type)) return;
        if (!symbols.AllArgumentsConstantLike(op.Arguments)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), op.Type!.Name));
    }

    // DateTimeOffset.FromUnixTimeSeconds(1735657200) and so on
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
