using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.TimeStringLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class TimeStringLiteralAnalyzerTests
{
    [Fact]
    public Task const文字列の時刻と日付を検出する() => V.VerifyAsync("""
        class C
        {
            const string OpenTime = {|TIME003:"18:00"|};
            const string StartDay = {|TIME003:"2025/1/1"|};
            const string Iso = {|TIME003:"2025-01-01T10:00:00+09:00"|};
            static readonly string WithSec = {|TIME003:"09:30:15"|};
        }
        """);

    [Fact]
    public Task Parseに直接渡した文字列も検出する() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => DateTime.Parse({|TIME003:"2025/1/1 18:00"|});
            TimeSpan B() => TimeSpan.Parse({|TIME003:"18:00"|});
        }
        """);

    [Fact]
    public Task 日本語表記の日付と時刻を検出する() => V.VerifyAsync("""
        class C
        {
            string A = {|TIME003:"2025年1月1日"|};
            string B = {|TIME003:"18時30分"|};
        }
        """);

    [Fact]
    public Task 書式文字列や時刻でない文字列は検出しない() => V.VerifyAsync("""
        using System;
        class C
        {
            string A(DateTime now) => now.ToString("yyyy/MM/dd HH:mm");
            string Ratio = "16:9";
            string OutOfRange = "25:00";
            string Version = "1.2.3";
            string Port = "localhost:8080";
            string Message = "開始は 18:00 です";
        }
        """);
}
