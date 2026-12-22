using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// DOC001: escaped angle brackets (the entities for &lt; and &gt;) in comments.
///
/// They are hard to read in the source, and AI assistants write them often.
///   /// Returns a List&amp;lt;T&amp;gt;.          -> /// Returns a <see cref="List{T}"/>.
///   /// where &amp;lt;T&amp;gt; is the item type   -> /// where <typeparamref name="T"/> is the item type
///   /// x &amp;lt; 10                         -> /// <c>x</c> is less than 10
///   // compares a &amp;lt; b                  -> // compares a < b   (ordinary comments are not XML)
///
/// Code samples inside &lt;code&gt; can use CDATA instead: &lt;code&gt;&lt;![CDATA[ List&lt;int&gt; ]]&gt;&lt;/code&gt;
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentEscapeAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.EscapedAngleBracket, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly string[] Entities = { "&lt;", "&gt;" };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext ctx)
    {
        // Search the file text for the entities, then check that each hit is inside a comment,
        // instead of walking every comment in the file.
        var text = ctx.Tree.GetText(ctx.CancellationToken).ToString();
        SyntaxNode? root = null;
        foreach (var entity in Entities)
        {
            for (var i = text.IndexOf(entity, System.StringComparison.Ordinal);
                 i >= 0;
                 i = text.IndexOf(entity, i + entity.Length, System.StringComparison.Ordinal))
            {
                root ??= ctx.Tree.GetRoot(ctx.CancellationToken);
                if (!IsComment(root.FindTrivia(i))) continue;
                var span = new TextSpan(i, entity.Length);
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, Location.Create(ctx.Tree, span), entity));
            }
        }
    }

    private static bool IsComment(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
        trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) ||
        trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
        trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
}
