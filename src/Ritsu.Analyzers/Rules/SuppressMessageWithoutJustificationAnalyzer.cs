using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI005: [SuppressMessage] without a Justification.
///
/// Reported:
///   [SuppressMessage("Usage", "CA2201")]
///   [SuppressMessage("Usage", "CA2201", Justification = "")]
///   [SuppressMessage("Usage", "CA2201", Justification = "&lt;Pending&gt;")]   // what Visual Studio generates
///
/// Not reported:
///   [SuppressMessage("Usage", "CA2201", Justification = "Matches the legacy API")]
///
/// UnconditionalSuppressMessage is checked the same way.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressMessageWithoutJustificationAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.SuppressMessageWithoutJustification, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> AttributeTypes = ImmutableHashSet.Create(
        "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute",
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeAttribute, SyntaxKind.Attribute);
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext ctx)
    {
        var attribute = (AttributeSyntax)ctx.Node;

        // Cheap name check before asking the semantic model.
        var name = attribute.Name.ToString();
        if (!name.Contains("SuppressMessage")) return;

        if (ctx.SemanticModel.GetSymbolInfo(attribute, ctx.CancellationToken).Symbol is not IMethodSymbol ctor) return;
        if (!AttributeTypes.Contains(ctor.ContainingType.ToDisplayString())) return;

        foreach (var arg in attribute.ArgumentList?.Arguments ?? default)
        {
            if (arg.NameEquals?.Name.Identifier.ValueText != "Justification") continue;

            var value = ctx.SemanticModel.GetConstantValue(arg.Expression, ctx.CancellationToken);
            if (value.HasValue && value.Value is string s && !string.IsNullOrWhiteSpace(s) && s.Trim() != "<Pending>")
            {
                return;
            }
        }

        var checkId = attribute.ArgumentList?.Arguments.Count >= 2
            ? attribute.ArgumentList.Arguments[1].Expression.ToString()
            : "?";
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, attribute.GetLocation(), checkId));
    }
}
