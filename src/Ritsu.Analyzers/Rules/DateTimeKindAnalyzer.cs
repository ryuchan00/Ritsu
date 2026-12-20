using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TIME009: a DateTime whose DateTimeKind is left to chance.
///
/// A DateTime with Kind = Unspecified is treated as local time by ToUniversalTime() and as UTC by
/// ToLocalTime(), so the same value shifts by the server's offset depending on what is called.
///
/// Reported:
///   new DateTime(year, month, day)                    -> new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc)
///   DateTime.Parse(text)                              -> DateTime.Parse(text, null, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal)
///   DateTime.ParseExact(text, format, culture)
///   DateTime.SpecifyKind(value, DateTimeKind.Unspecified)
///
/// Not reported: constructors and parse calls that take a DateTimeKind or DateTimeStyles, new DateTime(),
/// and DateTimeOffset (which always carries its offset).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DateTimeKindAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.DateTimeKindUnspecified, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> ParseMethods = ImmutableHashSet.Create(
        "Parse", "ParseExact", "TryParse", "TryParseExact");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var dateTime = start.Compilation.GetSpecialType(SpecialType.System_DateTime);
            var kind = start.Compilation.GetTypeByMetadataName("System.DateTimeKind");
            var styles = start.Compilation.GetTypeByMetadataName("System.Globalization.DateTimeStyles");
            if (kind is null) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (IObjectCreationOperation)ctx.Operation;
                if (!SymbolEqualityComparer.Default.Equals(op.Type, dateTime) || op.Arguments.Length == 0) return;
                if (HasParameterOfType(op.Constructor, kind)) return;
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), "new DateTime(...)"));
            }, OperationKind.ObjectCreation);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IInvocationOperation)ctx.Operation;
                var method = op.TargetMethod;
                if (!SymbolEqualityComparer.Default.Equals(method.ContainingType, dateTime)) return;

                if (ParseMethods.Contains(method.Name) && !HasParameterOfType(method, styles))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), "DateTime." + method.Name));
                    return;
                }

                if (method.Name == "SpecifyKind" &&
                    op.Arguments.Any(a => a.Value.WalkDownConversion() is IFieldReferenceOperation { Field.Name: "Unspecified" } f &&
                                          SymbolEqualityComparer.Default.Equals(f.Field.ContainingType, kind)))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), "DateTimeKind.Unspecified"));
                }
            }, OperationKind.Invocation);
        });
    }

    private static bool HasParameterOfType(IMethodSymbol? method, INamedTypeSymbol? type) =>
        method is not null && type is not null &&
        method.Parameters.Any(p => SymbolEqualityComparer.Default.Equals(p.Type, type));
}
