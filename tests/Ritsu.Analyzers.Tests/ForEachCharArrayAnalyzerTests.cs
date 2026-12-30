using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.ForEachCharArrayAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class ForEachCharArrayAnalyzerTests
{
    [Fact]
    public Task Reports_only_full_string_copies_in_foreach() => V.VerifyAsync("""
        class C
        {
            char[] ToCharArray() => new char[0];
            void M(string text)
            {
                foreach (char c in {|PERF002:text.ToCharArray()|}) { }
                foreach (var c in ({|PERF002:text.ToCharArray()|})) { }
                foreach (var c in text.ToCharArray(1, 2)) { }
                foreach (var c in this.ToCharArray()) { }
                foreach (var c in text) { }
                var copy = text.ToCharArray();
                copy[0] = 'x';
            }
        }
        """);
}
