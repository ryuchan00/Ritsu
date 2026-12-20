using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.ManualTimeUnitConversionAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class ManualTimeUnitConversionAnalyzerTests
{
    [Fact]
    public Task Reports_unit_factors_on_names_with_a_time_unit() => V.VerifyAsync("""
        class Settings
        {
            public int AutoRecoveryMinutes { get; set; }
            public int timeout_sec;
        }
        class C
        {
            int A(Settings s) => {|TIME007:s.AutoRecoveryMinutes * 60|};
            int B(Settings s) => {|TIME007:1000 * s.timeout_sec|};
            double D(long elapsedMs) => {|TIME007:elapsedMs / 1000.0|};
            int E(int retentionDays) => {|TIME007:retentionDays * 24|} * 60 * 60;
            int F(int hours) => {|TIME007:hours * 3600|};
        }
        """);

    [Fact]
    public Task Ignores_other_names_and_factors() => V.VerifyAsync("""
        class C
        {
            int A(int count) => count * 60;
            int B(int minutes) => minutes * 2;
            int D(int[] seconds) => seconds.Length * 60;
            int E(int administrator) => administrator * 60;
            int F(int minutes) => minutes + 60;
            int G(int minWidth, int minPrice) => minWidth * 24 + minPrice * 1000;
            const int SecondsPerDay = 60 * 60 * 24;
        }
        """);
}
