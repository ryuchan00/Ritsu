using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.SleepInTestAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class SleepInTestAnalyzerTests
{
    private const string Stubs = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        public class FactAttribute : Attribute { }
        """;

    [Fact]
    public Task Reports_fixed_waits_in_tests() => V.VerifyAsync(Stubs + """

        public class Tests
        {
            [Fact]
            public async Task Waits()
            {
                {|TEST003:Thread.Sleep(500)|};
                await {|TEST003:Task.Delay(1000)|};
                await {|TEST003:Task.Delay(TimeSpan.FromSeconds(1))|};
            }
        }
        """);

    [Fact]
    public Task Ignores_tiny_delays_time_providers_and_production_code() => V.VerifyAsync(Stubs + """

        public class Tests
        {
            [Fact]
            public async Task Ok(TimeProvider time)
            {
                await Task.Delay(0);
                await Task.Delay(1);
                await Task.Delay(TimeSpan.FromSeconds(1), time);
            }
        }
        public class Poller
        {
            public async Task Run() { Thread.Sleep(100); await Task.Delay(1000); }
        }
        """);
}
