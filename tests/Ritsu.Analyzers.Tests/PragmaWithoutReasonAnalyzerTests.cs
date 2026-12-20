using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.PragmaWithoutReasonAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class PragmaWithoutReasonAnalyzerTests
{
    [Fact]
    public Task Reports_pragma_without_reason() => V.VerifyAsync("""
        {|AI004:#pragma warning disable CS0168|}
        class C
        {
        {|AI004:#pragma warning disable|}
            void M() { }
        #pragma warning restore
        }
        """, skipSuppressionCheck: true);

    [Fact]
    public Task Accepts_reason_on_same_line_or_line_above() => V.VerifyAsync("""
        #pragma warning disable CS0168 // kept for the debugger
        class C
        {
            // The serializer sets the fields.
        #pragma warning disable CS0649
            int x;
        #pragma warning restore CS0649
        }
        """, skipSuppressionCheck: true);
}
