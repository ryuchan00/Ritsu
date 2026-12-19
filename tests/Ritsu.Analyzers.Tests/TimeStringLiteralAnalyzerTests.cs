using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.TimeStringLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class TimeStringLiteralAnalyzerTests
{
    [Fact]
    public Task Reports_const_time_and_date_strings() => V.VerifyAsync("""
        class C
        {
            const string OpenTime = {|TIME003:"18:00"|};
            const string StartDay = {|TIME003:"2025/1/1"|};
            const string Iso = {|TIME003:"2025-01-01T10:00:00+09:00"|};
            static readonly string WithSec = {|TIME003:"09:30:15"|};
        }
        """);

    [Fact]
    public Task Reports_strings_passed_to_Parse() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => DateTime.Parse({|TIME003:"2025/1/1 18:00"|});
            TimeSpan B() => TimeSpan.Parse({|TIME003:"18:00"|});
        }
        """);

    [Fact]
    public Task Reports_Japanese_date_and_time_notation() => V.VerifyAsync("""
        class C
        {
            string A = {|TIME003:"2025年1月1日"|};
            string B = {|TIME003:"18時30分"|};
        }
        """);

    [Fact]
    public Task Ignores_format_strings_and_non_time_strings() => V.VerifyAsync("""
        using System;
        class C
        {
            string A(DateTime now) => now.ToString("yyyy/MM/dd HH:mm");
            string Ratio = "16:9";
            string OutOfRange = "25:00";
            string Version = "1.2.3";
            string Port = "localhost:8080";
            string Message = "Opens at 18:00";
        }
        """);
}
