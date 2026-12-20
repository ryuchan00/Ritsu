using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.DurationNumberAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class DurationNumberAnalyzerTests
{
    [Fact]
    public Task Reports_duration_numbers() => V.VerifyAsync("""
        class C
        {
            bool A(long elapsed) => elapsed > {|TIME011:86400|};
            int B() => {|TIME011:3600|};
            int D() { var limit = {|TIME011:36000|}; return limit; }
            int E() => {|TIME011:60 * 60 * 1000|};
            long F(long total) => total / {|TIME011:86400|};
        }
        """);

    [Fact]
    public Task Ignores_definitions_conversions_and_other_numbers() => V.VerifyAsync("""
        class C
        {
            const int SecondsPerDay = 86400;
            static readonly long MsPerHour = 3600000;
            int A(int minutes) => minutes * 60;
            int B(int hours) => hours * 3600;
            int D() => 1000 + 60 + 24 + 3601;
            void E() { const int Week = 604800; }
        }
        """);
}
