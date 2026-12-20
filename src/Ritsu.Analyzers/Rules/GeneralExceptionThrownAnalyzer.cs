using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI009: a general exception type is thrown, so callers cannot catch it selectively.
///
/// Reported:
///   throw new Exception("not found");          -> throw new KeyNotFoundException(...) or a custom exception
///   throw new ApplicationException(...);
///   throw new SystemException(...);
///
/// The built-in CA2201 covers more reserved types (NullReferenceException and so on); turn it on as well.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GeneralExceptionThrownAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.GeneralExceptionThrown, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> GeneralTypes = ImmutableHashSet.Create(
        "System.Exception", "System.ApplicationException", "System.SystemException");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(ctx =>
        {
            var op = (IThrowOperation)ctx.Operation;
            if (op.Exception?.WalkDownConversion() is not IObjectCreationOperation creation) return;
            if (creation.Type is null || !GeneralTypes.Contains(creation.Type.ToDisplayString())) return;
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, creation.Syntax.GetLocation(), creation.Type.Name));
        }, OperationKind.Throw);
    }
}
