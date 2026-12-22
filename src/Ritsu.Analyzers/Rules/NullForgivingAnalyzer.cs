using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI006: the null-forgiving operator silences a nullable warning instead of handling null.
///
/// Reported:
///   user!.Name
///   FindUser(id)!
///
/// Not reported:
///   test projects and members with test attributes
///   public string Name { get; set; } = null!;   // the usual idiom for properties set by a framework
///   default!
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullForgivingAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.NullForgiving, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (TestCode.IsTestProject(start.Compilation)) return;
            start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.SuppressNullableWarningExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext ctx)
    {
        if (TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;

        var node = (PostfixUnaryExpressionSyntax)ctx.Node;
        if (node.Operand.IsKind(SyntaxKind.NullLiteralExpression) ||
            node.Operand.IsKind(SyntaxKind.DefaultLiteralExpression) ||
            node.Operand.IsKind(SyntaxKind.DefaultExpression))
        {
            return;
        }

        ctx.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), node.Operand.ToString()));
    }
}
