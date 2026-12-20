using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI004: #pragma warning disable without a reason.
///
/// Reported:
///   #pragma warning disable CS8618
///
/// Not reported (a comment on the same line or on the line above gives the reason):
///   #pragma warning disable CS8618 // set by the serializer
///
///   // The serializer sets these properties.
///   #pragma warning disable CS8618
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PragmaWithoutReasonAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.PragmaWithoutReason, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext ctx)
    {
        var root = ctx.Tree.GetRoot(ctx.CancellationToken);
        var text = ctx.Tree.GetText(ctx.CancellationToken);

        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(SyntaxKind.PragmaWarningDirectiveTrivia)) continue;
            if (trivia.GetStructure() is not PragmaWarningDirectiveTriviaSyntax pragma) continue;
            if (!pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)) continue;

            if (HasTrailingComment(text, pragma) || HasCommentOnLineAbove(text, pragma)) continue;

            var ids = pragma.ErrorCodes.Count == 0 ? "all warnings" : pragma.ErrorCodes.ToString();
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, pragma.GetLocation(), ids));
        }
    }

    // A comment after the codes, on the same line as the directive.
    private static bool HasTrailingComment(Microsoft.CodeAnalysis.Text.SourceText text, PragmaWarningDirectiveTriviaSyntax pragma)
    {
        var line = text.Lines.GetLineFromPosition(pragma.SpanStart);
        var afterKeyword = text.ToString(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(
            pragma.DisableOrRestoreKeyword.Span.End, line.End));
        return afterKeyword.Contains("//") || afterKeyword.Contains("/*");
    }

    private static bool HasCommentOnLineAbove(Microsoft.CodeAnalysis.Text.SourceText text, SyntaxNode pragma)
    {
        var line = text.Lines.GetLineFromPosition(pragma.SpanStart).LineNumber;
        if (line == 0) return false;
        var above = text.Lines[line - 1].ToString().Trim();
        return above.StartsWith("//") || above.EndsWith("*/");
    }
}
