using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.HardcodedTimeZoneAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class HardcodedTimeZoneAnalyzerTests
{
    [Fact]
    public Task Reports_hardcoded_zones_and_offsets() => V.VerifyAsync("""
        using System;
        class C
        {
            TimeZoneInfo A() => TimeZoneInfo.FindSystemTimeZoneById({|TIME010:"Tokyo Standard Time"|});
            DateTimeOffset B(DateTime d) => new DateTimeOffset(d, {|TIME010:TimeSpan.FromHours(9)|});
            DateTimeOffset D(DateTimeOffset v) => v.ToOffset({|TIME010:new TimeSpan(9, 0, 0)|});
            DateTime E() => {|TIME010:DateTime.UtcNow.AddHours(9)|};
        }
        """);

    [Fact]
    public Task Accepts_configured_zones_and_utc() => V.VerifyAsync("""
        using System;
        class C
        {
            TimeZoneInfo A(string id) => TimeZoneInfo.FindSystemTimeZoneById(id);
            DateTimeOffset B(DateTime d) => new DateTimeOffset(d, TimeSpan.Zero);
            DateTime D(DateTime utc, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
            DateTime E() => DateTime.Now.AddHours(1);
            DateTimeOffset F(DateTimeOffset v, TimeSpan offset) => v.ToOffset(offset);
            DateTime G() => DateTime.UtcNow.AddHours(1);
            DateTime H() => DateTime.UtcNow.AddHours(-24);
        }
        """);

    [Fact]
    public Task Uses_configured_offsets() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME010:DateTime.UtcNow.AddHours(8)|};
            DateTime B() => DateTime.UtcNow.AddHours(9);
        }
        """, editorConfig: "ritsu.time010.utc_offsets = 8");
}
