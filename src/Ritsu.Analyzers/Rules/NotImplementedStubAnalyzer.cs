using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI003: a stub left in place.
///
/// Reported:
///   throw new NotImplementedException();
///   public int Price => throw new NotImplementedException("later");
///
/// Not reported:
///   throw new NotSupportedException();   // a deliberate "this operation is not supported"
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NotImplementedStubAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.NotImplementedStub, Categories.Maintainability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var notImplemented = start.Compilation.GetTypeByMetadataName("System.NotImplementedException");
            if (notImplemented is null) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (IThrowOperation)ctx.Operation;
                if (op.Exception?.WalkDownConversion() is IObjectCreationOperation creation &&
                    SymbolEqualityComparer.Default.Equals(creation.Type, notImplemented))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation()));
                }
            }, OperationKind.Throw);
        });
    }
}
