using Ritsu.Analyzers.Rules;
using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.HardcodedTimeAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class HardcodedTimeAnalyzerTests
{
    [Fact]
    public Task Reports_DateTime_built_from_literals() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime M() => {|TIME001:new DateTime(2022, 2, 2)|};
        }
        """);

    [Fact]
    public Task Reports_time_built_from_const_fields() => V.VerifyAsync("""
        using System;
        class C
        {
            const int OpenHour = 18;
            TimeOnly M() => {|TIME001:new TimeOnly(OpenHour, 0)|};
        }
        """);

    [Fact]
    public Task Reports_static_readonly_and_target_typed_new() => V.VerifyAsync("""
        using System;
        class C
        {
            static readonly DateTime Start = {|TIME001:new(2025, 1, 1, 10, 0, 0)|};
            static readonly DateOnly Day = {|TIME001:new DateOnly(2025, 1, 1)|};
            static readonly DateTimeOffset At = {|TIME001:new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)|};
        }
        """);

    [Fact]
    public Task Reports_time_built_from_constant_unix_time() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTimeOffset M() => {|TIME001:DateTimeOffset.FromUnixTimeSeconds(1735657200)|};
        }
        """);

    [Fact]
    public Task Ignores_time_built_from_variables() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime M(int y, int m, int d) => new DateTime(y, m, d);
            DateTime Empty() => new DateTime();
            TimeSpan Timeout() => TimeSpan.FromSeconds(30);
        }
        """);
}
