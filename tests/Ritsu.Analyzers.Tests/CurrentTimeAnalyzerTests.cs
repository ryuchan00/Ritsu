using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.CurrentTimeAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class CurrentTimeAnalyzerTests
{
    [Fact]
    public Task Reports_system_clock_in_production_code() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME005:DateTime.Now|};
            DateTime B() => {|TIME005:DateTime.UtcNow|};
            DateTime D() => {|TIME005:DateTime.Today|}.AddDays(1);
            DateTimeOffset E() => {|TIME005:DateTimeOffset.UtcNow|};
            DateOnly F() => DateOnly.FromDateTime({|TIME005:DateTime.Now|});
        }
        """);

    [Fact]
    public Task Accepts_TimeProvider_in_production_code() => V.VerifyAsync("""
        using System;
        class Clock(TimeProvider time)
        {
            public DateTimeOffset Now() => time.GetUtcNow();
            public static TimeProvider Default => TimeProvider.System;
            public DateTime Other(DateTime d) => d.Date;
        }
        """);

    [Fact]
    public Task Reports_current_time_in_tests() => V.VerifyAsync("""
        using System;
        class FactAttribute : Attribute { }
        class TestClassAttribute : Attribute { }
        class TestMethodAttribute : Attribute { }

        class OrderTests
        {
            [Fact]
            public void Expires()
            {
                var now = {|TIME006:DateTime.Now|};
                var clock = {|TIME006:TimeProvider.System|};
            }
        }

        [TestClass]
        class OtherTests
        {
            DateTime Helper() => {|TIME006:DateTimeOffset.UtcNow|}.DateTime;

            [TestMethod]
            public void Uses_a_fixed_time()
            {
                var now = new DateTime(2025, 1, 1);
            }
        }
        """);
}
