using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.InlineDateFormatAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class InlineDateFormatAnalyzerTests
{
    [Fact]
    public Task Reports_inline_formats() => V.VerifyAsync("""
        using System;
        class C
        {
            string A(DateTime now) => now.ToString({|TIME008:"yyyy-MM-dd"|});
            DateTime B(string s) => DateTime.ParseExact(s, {|TIME008:"yyyy/MM/dd HH:mm"|}, null);
            string D(DateTime now) => $"{now{|TIME008::yyyy-MM-dd|}}";
            string E(DateTime now) => string.Format({|TIME008:"Date: {0:yyyy/MM/dd}"|}, now);
            string F(DateTime now) => now.ToString({|TIME008:"yyyy年M月d日 HH時mm分"|});
            string G(DateTime now) => now.ToString({|TIME008:"yyyyMMdd"|});
        }
        """);

    [Fact]
    public Task Accepts_definitions_and_standard_formats() => V.VerifyAsync("""
        using System;
        static class Formats
        {
            public const string Date = "yyyy-MM-dd";
            public static readonly string DateTime = "yyyy/MM/dd HH:mm";
        }
        class C
        {
            string A(DateTime now) => now.ToString(Formats.Date);
            string B(DateTime now) => now.ToString("o");
            string D(DateTime now) => now.ToString("d");
            string E(decimal price) => price.ToString("N0");
            string F() => "MM";
            string G() => "Hello";
            string H(DateTime now) => $"{now:o} at {now:t}";
        }
        """);
}
