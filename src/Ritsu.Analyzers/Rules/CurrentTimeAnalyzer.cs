using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME005 / TIME006: reading the current time.
///
/// TIME005 (production code) - the system clock is read directly:
///   DateTime.Now, DateTime.UtcNow, DateTime.Today, DateTimeOffset.Now, DateTimeOffset.UtcNow
/// Inject TimeProvider and call GetUtcNow() / GetLocalNow() instead, so tests can control the time.
/// TimeProvider.System is allowed here: it is how the real clock is registered (for example in DI).
///
/// TIME006 (test code) - a test depends on when it runs:
///   the properties above, and TimeProvider.System
/// Use FakeTimeProvider (Microsoft.Extensions.TimeProvider.Testing) or a fixed time.
///
/// Test code is told apart by <see cref="TestCode"/>. TIME005 is not reported in test code,
/// so that each place gets the one message that applies to it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CurrentTimeAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor DirectRule =
        Resources.Descriptor(DiagnosticIds.CurrentTimeDirect, Categories.Maintainability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor TestRule =
        Resources.Descriptor(DiagnosticIds.CurrentTimeInTest, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> DateTimeClock = ImmutableHashSet.Create("Now", "UtcNow", "Today");
    private static readonly ImmutableHashSet<string> DateTimeOffsetClock = ImmutableHashSet.Create("Now", "UtcNow");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(DirectRule, TestRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            var dateTime = compilation.GetSpecialType(SpecialType.System_DateTime);
            var dateTimeOffset = compilation.GetTypeByMetadataName("System.DateTimeOffset");
            var timeProvider = compilation.GetTypeByMetadataName("System.TimeProvider");
            var isTestProject = TestCode.IsTestProject(compilation);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IPropertyReferenceOperation)ctx.Operation;
                var property = op.Property;
                if (!property.IsStatic) return;

                var type = property.ContainingType;
                var isClock =
                    (SymbolEqualityComparer.Default.Equals(type, dateTime) && DateTimeClock.Contains(property.Name)) ||
                    (SymbolEqualityComparer.Default.Equals(type, dateTimeOffset) && DateTimeOffsetClock.Contains(property.Name));
                var isSystemProvider =
                    SymbolEqualityComparer.Default.Equals(type, timeProvider) && property.Name == "System";
                if (!isClock && !isSystemProvider) return;

                var name = $"{type.Name}.{property.Name}";
                var inTest = isTestProject || TestCode.HasTestAttribute(ctx.ContainingSymbol);

                if (inTest)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(TestRule, op.Syntax.GetLocation(), name));
                }
                else if (isClock)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(DirectRule, op.Syntax.GetLocation(), name));
                }
            }, OperationKind.PropertyReference);
        });
    }
}
