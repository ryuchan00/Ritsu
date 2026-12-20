using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TEST003: a test that waits for a fixed time.
///
/// An AI fixes a race in a test by sleeping "long enough". The test gets slow, and fails on a busy CI machine.
///
/// Reported in test code (see <see cref="TestCode"/>):
///   Thread.Sleep(500);
///   await Task.Delay(1000);
///
/// Not reported:
///   Task.Delay(0) and Task.Delay(1), used to make a stub asynchronous
///   Task.Delay(delay, timeProvider), driven by a FakeTimeProvider
///
/// Fix: wait for the condition itself (TaskCompletionSource, a signal, polling with a timeout),
/// or control time with TimeProvider and FakeTimeProvider.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SleepInTestAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.SleepInTest, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var thread = start.Compilation.GetTypeByMetadataName("System.Threading.Thread");
            var task = start.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            var timeProvider = start.Compilation.GetTypeByMetadataName("System.TimeProvider");
            var testProject = TestCode.IsTestProject(start.Compilation);

            start.RegisterOperationAction(ctx =>
            {
                var call = (IInvocationOperation)ctx.Operation;
                var target = call.TargetMethod;
                var isSleep = target.Name == "Sleep" && SymbolEqualityComparer.Default.Equals(target.ContainingType, thread);
                var isDelay = target.Name == "Delay" && SymbolEqualityComparer.Default.Equals(target.ContainingType, task);
                if (!isSleep && !isDelay) return;
                if (!testProject && !TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;

                if (isDelay)
                {
                    if (timeProvider is not null
                        && target.Parameters.Any(p => SymbolEqualityComparer.Default.Equals(p.Type, timeProvider))) return;
                    if (call.Arguments.FirstOrDefault()?.Value.ConstantValue is { HasValue: true, Value: int ms } && ms <= 1) return;
                }

                ctx.ReportDiagnostic(Diagnostic.Create(
                    Rule, call.Syntax.GetLocation(), isSleep ? "Thread.Sleep" : "Task.Delay"));
            }, OperationKind.Invocation);
        });
    }
}
