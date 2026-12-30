using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// PERF002: a string is copied to a character array only to iterate over it.
///
///   foreach (var c in text.ToCharArray())   // allocates a copy of the string
///   foreach (var c in text)                 // the same characters without the copy
///
/// Not reported: ToCharArray(start, length), and an array kept in a variable, which may be changed later.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForEachCharArrayAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.ForEachCharArray, Categories.Performance, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ForEachStatement);
    }

    private static void Analyze(SyntaxNodeAnalysisContext ctx)
    {
        var loop = (ForEachStatementSyntax)ctx.Node;
        var source = loop.Expression;
        while (source is ParenthesizedExpressionSyntax parentheses)
            source = parentheses.Expression;

        if (source is not InvocationExpressionSyntax call ||
            call.ArgumentList.Arguments.Count != 0 ||
            call.Expression is not MemberAccessExpressionSyntax member ||
            member.Name.Identifier.ValueText != "ToCharArray") return;

        if (ctx.SemanticModel.GetSymbolInfo(call, ctx.CancellationToken).Symbol is IMethodSymbol
            { ContainingType.SpecialType: SpecialType.System_String, Parameters.Length: 0 })
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, call.GetLocation()));
        }
    }
}
