using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.CommentLengthAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class CommentLengthAnalyzerTests
{
    [Fact]
    public Task Reports_blocks_over_the_configured_limit() => V.VerifyAsync("""
        class C
        {
            {|DOC002:// one|}
            // two
            // three
            // four
            int A;

            {|DOC002:/* one|}
               two
               three
               four */
            int B;

            {|DOC002:/// <summary>|}
            /// two
            /// three
            /// </summary>
            int D;
        }
        """, editorConfig: "ritsu.doc002.max_lines = 3");

    [Fact]
    public Task Accepts_blocks_within_the_limit_and_separated_comments() => V.VerifyAsync("""
        class C
        {
            // one
            // two
            // three
            int A;

            // one
            // two

            // three
            // four
            int B;

            int D; // trailing
            int E; // trailing
            int F; // trailing
            int G; // trailing
        }
        """, editorConfig: "ritsu.doc002.max_lines = 3");

    [Fact]
    public Task Uses_ten_lines_by_default_and_skips_the_file_header() => V.VerifyAsync("""
        // License header
        // 2
        // 3
        // 4
        // 5
        // 6
        // 7
        // 8
        // 9
        // 10
        // 11
        class C
        {
            {|DOC002:// 1|}
            // 2
            // 3
            // 4
            // 5
            // 6
            // 7
            // 8
            // 9
            // 10
            // 11
            int A;
        }
        """);

    [Fact]
    public Task Skips_comments_on_directives() => V.VerifyAsync("""
        class C
        {
            int A;
        #if true // one
        #endif // two
        #if true // three
        #endif // four
            int B;
        }
        """, editorConfig: "ritsu.doc002.max_lines = 3");
}
