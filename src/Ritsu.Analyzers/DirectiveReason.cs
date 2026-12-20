using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Ritsu.Analyzers;

/// <summary>
/// Whether a preprocessor directive (#pragma warning disable, #nullable disable) comes with a reason:
/// a comment after the keyword on the same line, or a comment on the line above.
/// The text is checked directly, because the parser does not keep a comment inside a directive as trivia.
/// </summary>
internal static class DirectiveReason
{
    public static bool HasReason(SourceText text, SyntaxNode directive, SyntaxToken keyword) =>
        HasTrailingComment(text, directive, keyword) || HasCommentOnLineAbove(text, directive);

    private static bool HasTrailingComment(SourceText text, SyntaxNode directive, SyntaxToken keyword)
    {
        var line = text.Lines.GetLineFromPosition(directive.SpanStart);
        var after = text.ToString(TextSpan.FromBounds(keyword.Span.End, line.End));
        return after.Contains("//") || after.Contains("/*");
    }

    private static bool HasCommentOnLineAbove(SourceText text, SyntaxNode directive)
    {
        var line = text.Lines.GetLineFromPosition(directive.SpanStart).LineNumber;
        if (line == 0) return false;
        var above = text.Lines[line - 1].ToString().Trim();
        return above.StartsWith("//") || above.EndsWith("*/");
    }
}
