using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// DOC002: a comment block longer than the limit (10 lines by default).
///
/// A block is a run of // comments on consecutive lines, one /* */ comment, or one XML doc comment.
/// A block that starts on the first line of the file (a license header) is not checked.
///
/// The limit is set in .editorconfig:
///   [*.cs]
///   ritsu.doc002.max_lines = 20
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentLengthAnalyzer : DiagnosticAnalyzer
{
    public const string MaxLinesOption = "ritsu.doc002.max_lines";
    public const int DefaultMaxLines = 10;

    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.CommentTooLong, Categories.Maintainability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext ctx)
    {
        var maxLines = DefaultMaxLines;
        if (ctx.Options.AnalyzerConfigOptionsProvider.GetOptions(ctx.Tree).TryGetValue(MaxLinesOption, out var value) &&
            int.TryParse(value, out var parsed) && parsed > 0)
        {
            maxLines = parsed;
        }

        var text = ctx.Tree.GetText(ctx.CancellationToken);
        foreach (var block in Blocks(Comments.Of(ctx.Tree, ctx.CancellationToken), text))
        {
            var first = text.Lines.GetLineFromPosition(block.Start).LineNumber;
            var last = text.Lines.GetLineFromPosition(block.End - 1).LineNumber;
            var lines = last - first + 1;
            if (lines <= maxLines || first == 0) continue;

            // Report on the first line only, so the warning does not cover the whole block.
            var firstLineEnd = System.Math.Min(block.End, text.Lines[first].End);
            var location = Location.Create(ctx.Tree, TextSpan.FromBounds(block.Start, firstLineEnd));
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, lines, maxLines));
        }
    }

    private static TextSpan TrimEnd(TextSpan span, SourceText text)
    {
        var end = span.End;
        while (end > span.Start && char.IsWhiteSpace(text[end - 1])) end--;
        return TextSpan.FromBounds(span.Start, end);
    }

    /// <summary>Comment blocks: consecutive // lines are merged; other comments are one block each.</summary>
    private static IEnumerable<TextSpan> Blocks(ImmutableArray<Comment> comments, SourceText text)
    {
        TextSpan? current = null;
        var previousLine = -2;

        foreach (var comment in comments)
        {
            if (comment.IsNested) continue;
            if (comment.Kind == SyntaxKind.SingleLineCommentTrivia)
            {
                var line = text.Lines.GetLineFromPosition(comment.Span.Start).LineNumber;
                var startsLine = text.ToString(TextSpan.FromBounds(text.Lines[line].Start, comment.Span.Start)).Trim().Length == 0;

                if (current is { } c && line == previousLine + 1 && startsLine)
                {
                    current = TextSpan.FromBounds(c.Start, comment.Span.End);
                }
                else
                {
                    if (current is { } done) yield return done;
                    current = startsLine ? comment.Span : null;
                }
                previousLine = line;
            }
            else
            {
                if (current is { } done) yield return done;
                current = null;
                previousLine = -2;
                // The span of a doc comment starts after the first "///"; the full span includes it.
                yield return comment.Kind == SyntaxKind.MultiLineCommentTrivia ? comment.Span : TrimEnd(comment.FullSpan, text);
            }
        }

        if (current is { } rest) yield return rest;
    }
}
