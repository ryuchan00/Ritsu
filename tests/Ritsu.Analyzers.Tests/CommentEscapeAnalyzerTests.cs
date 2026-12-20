using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.CommentEscapeAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class CommentEscapeAnalyzerTests
{
    [Fact]
    public Task Reports_entities_in_doc_and_ordinary_comments() => V.VerifyAsync("""
        using System.Collections.Generic;
        class C
        {
            /// <summary>Returns a List{|DOC001:&lt;|}T{|DOC001:&gt;|}.</summary>
            List<int> M() => new();

            // true when a {|DOC001:&lt;|} b
            bool N(int a, int b) => a < b;
        }
        """);

    [Fact]
    public Task Accepts_tags_cdata_and_plain_brackets() => V.VerifyAsync("""
        using System.Collections.Generic;
        class C
        {
            /// <summary>Returns a <see cref="List{T}"/> of <typeparamref name="T"/>.</summary>
            /// <code><![CDATA[ var xs = new List<int>(); ]]></code>
            List<T> M<T>() => new();

            // true when a < b
            bool N(int a, int b) => a < b;

            string S = "&lt;";
        }
        """);
}
