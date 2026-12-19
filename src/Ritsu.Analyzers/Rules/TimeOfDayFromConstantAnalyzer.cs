using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME004: finds a time of day built by adding constants to midnight.
/// This builds "today at 18:00" without new DateTime(...), so TIME001 does not see it.
///
/// Reported:
///   DateTime.Today.AddHours(18)
///   now.Date.AddHours(9).AddMinutes(30)       // reported on the AddHours(9) part
///   DateTime.Today + new TimeSpan(18, 0, 0)
///   now.Date.Add(TimeSpan.FromHours(18))
///
/// Not reported:
///   DateTime.Now.AddHours(1)                  // an offset from the current time
///   DateTime.Today.AddDays(1)                 // moving by whole days
///   DateTime.Today.AddHours(master.OpenHour)
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimeOfDayFromConstantAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.TimeOfDayFromConstant, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> AddMethods =
        ImmutableHashSet.Create("AddHours", "AddMinutes", "AddSeconds", "AddMilliseconds", "AddTicks", "Add");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new TimeSymbols(start.Compilation);
            start.RegisterOperationAction(ctx => AnalyzeInvocation(ctx, symbols), OperationKind.Invocation);
            start.RegisterOperationAction(ctx => AnalyzeBinary(ctx, symbols), OperationKind.Binary);
        });
    }

    // DateTime.Today.AddHours(18)
    private static void AnalyzeInvocation(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IInvocationOperation)ctx.Operation;
        var method = op.TargetMethod;
        if (!symbols.IsDateTimeLike(method.ContainingType) || !AddMethods.Contains(method.Name)) return;
        if (op.Instance is null || !symbols.IsStartOfDay(op.Instance)) return;
        if (op.Arguments.Length != 1 || !symbols.IsConstantTimeValue(op.Arguments[0].Value)) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), $"{method.ContainingType.Name}.{method.Name}"));
    }

    // DateTime.Today + new TimeSpan(18, 0, 0)
    private static void AnalyzeBinary(OperationAnalysisContext ctx, TimeSymbols symbols)
    {
        var op = (IBinaryOperation)ctx.Operation;
        if (op.OperatorKind != BinaryOperatorKind.Add) return;

        var matched = symbols.IsStartOfDay(op.LeftOperand) && symbols.IsConstantTimeValue(op.RightOperand)
                   || symbols.IsStartOfDay(op.RightOperand) && symbols.IsConstantTimeValue(op.LeftOperand);
        if (!matched) return;

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), Resources.Localizable("PlusOperator")));
    }
}
