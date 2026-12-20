using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.IgnoredTryResultAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class IgnoredTryResultAnalyzerTests
{
    [Fact]
    public Task Reports_ignored_results() => V.VerifyAsync("""
        using System.Collections.Generic;
        class C
        {
            int A(Dictionary<string, int> d)
            {
                {|AI008:d.TryGetValue("a", out var v)|};
                return v;
            }
            int B(string s)
            {
                {|AI008:int.TryParse(s, out var n)|};
                _ = {|AI008:int.TryParse(s, out var m)|};
                return n + m;
            }
        }
        """);

    [Fact]
    public Task Ignores_checked_results_and_effect_methods() => V.VerifyAsync("""
        using System.Collections.Generic;
        class C
        {
            int A(Dictionary<string, int> d, string s)
            {
                if (d.TryGetValue("a", out var v)) return v;
                var ok = int.TryParse(s, out var n);
                d.TryAdd("b", 1);
                return ok ? n : 0;
            }
        }
        """);
}
