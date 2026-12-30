using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Ritsu.Analyzers;

/// <summary>One comment of a file, in source order.</summary>
internal readonly struct Comment
{
    public Comment(SyntaxTrivia trivia, bool isNested)
    {
        Kind = trivia.Kind();
        Span = trivia.Span;
        FullSpan = trivia.FullSpan;
        IsNested = isNested;
    }

    public SyntaxKind Kind { get; }
    public TextSpan Span { get; }

    /// <summary>For a doc comment, includes the first "///", which Span leaves out.</summary>
    public TextSpan FullSpan { get; }

    /// <summary>Written inside a directive or skipped code, such as "#endif // DEBUG".</summary>
    public bool IsNested { get; }
}

/// <summary>
/// The comments of a file. Finding them means visiting every token, so the rules about comments share the result.
/// Only positions are kept: holding trivia would keep the syntax nodes in memory as long as the tree.
/// </summary>
internal static class Comments
{
    private static readonly ConditionalWeakTable<SyntaxTree, object> Cache = new();

    public static ImmutableArray<Comment> Of(SyntaxTree tree, CancellationToken cancellationToken)
    {
        if (Cache.TryGetValue(tree, out var cached)) return (ImmutableArray<Comment>)cached;
        var comments = Find(tree.GetRoot(cancellationToken), cancellationToken);
        // Rules run concurrently, so another one may have stored the same result first.
        return (ImmutableArray<Comment>)Cache.GetValue(tree, _ => comments);
    }

    private static ImmutableArray<Comment> Find(SyntaxNode root, CancellationToken cancellationToken)
    {
        var result = ImmutableArray.CreateBuilder<Comment>();
        AddFrom(root, isNested: false, result, cancellationToken);
        return result.ToImmutable();
    }

    private static void AddFrom(
        SyntaxNode node, bool isNested, ImmutableArray<Comment>.Builder result, CancellationToken cancellationToken)
    {
        foreach (var token in node.DescendantTokens())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (token.HasLeadingTrivia) AddFrom(token.LeadingTrivia, isNested, result, cancellationToken);
            if (token.HasTrailingTrivia) AddFrom(token.TrailingTrivia, isNested, result, cancellationToken);
        }
    }

    private static void AddFrom(
        SyntaxTriviaList list, bool isNested, ImmutableArray<Comment>.Builder result, CancellationToken cancellationToken)
    {
        foreach (var trivia in list)
        {
            switch (trivia.Kind())
            {
                case SyntaxKind.WhitespaceTrivia:
                case SyntaxKind.EndOfLineTrivia:
                    break;
                case SyntaxKind.SingleLineCommentTrivia:
                case SyntaxKind.MultiLineCommentTrivia:
                case SyntaxKind.SingleLineDocumentationCommentTrivia:
                case SyntaxKind.MultiLineDocumentationCommentTrivia:
                    result.Add(new Comment(trivia, isNested));
                    break;
                default:
                    if (trivia.GetStructure() is { } structure) AddFrom(structure, isNested: true, result, cancellationToken);
                    break;
            }
        }
    }
}
