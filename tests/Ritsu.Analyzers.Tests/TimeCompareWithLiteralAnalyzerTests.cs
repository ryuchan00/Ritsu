using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.TimeCompareWithLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class TimeCompareWithLiteralAnalyzerTests
{
    [Fact]
    public Task Reports_Hour_compared_with_constant() => V.VerifyAsync("""
        using System;
        class C
        {
            const int CloseHour = 18;
            bool Open() => {|TIME002:DateTime.Now.Hour >= 10|} && {|TIME002:CloseHour > DateTime.Now.Hour|};
        }
        """);

    [Fact]
    public Task Reports_TimeOfDay_and_DayOfWeek_comparisons() => V.VerifyAsync("""
        using System;
        class C
        {
            bool M(DateTime now) =>
                {|TIME002:now.TimeOfDay < new TimeSpan(18, 0, 0)|}
                || {|TIME002:now.DayOfWeek == DayOfWeek.Sunday|}
                || {|TIME002:now.TimeOfDay >= TimeSpan.FromHours(9)|};
        }
        """);

    [Fact]
    public Task Reports_patterns_and_switches() => V.VerifyAsync("""
        using System;
        class C
        {
            bool A(DateTime now) => {|TIME002:now.Hour is >= 10 and < 18|};

            string B(DateTime now) => {|TIME002:now.Hour|} switch { < 12 => "AM", _ => "PM" };

            int D(DateTime now)
            {
                switch ({|TIME002:now.Hour|})
                {
                    case 12: return 1;
                    default: return 0;
                }
            }
        }
        """);

    [Fact]
    public Task Ignores_comparison_with_master_data() => V.VerifyAsync("""
        using System;
        class Master { public int OpenHour { get; set; } }
        class C
        {
            bool M(DateTime now, Master master) => now.Hour >= master.OpenHour;
            bool N(DateTime now) => now.Hour is int h && h > Limit();
            int Limit() => 0;
        }
        """);
}
