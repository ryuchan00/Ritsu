using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.DateTimeKindAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class DateTimeKindAnalyzerTests
{
    [Fact]
    public Task Reports_DateTime_without_kind() => V.VerifyAsync("""
        using System;
        using System.Globalization;
        class C
        {
            DateTime A(int y, int m, int d) => {|TIME009:new DateTime(y, m, d)|};
            DateTime B(string s) => {|TIME009:DateTime.Parse(s)|};
            DateTime D(string s) => {|TIME009:DateTime.ParseExact(s, "o", CultureInfo.InvariantCulture)|};
            DateTime E(DateTime v) => {|TIME009:DateTime.SpecifyKind(v, DateTimeKind.Unspecified)|};
        }
        """);

    [Fact]
    public Task Accepts_explicit_kind_and_styles() => V.VerifyAsync("""
        using System;
        using System.Globalization;
        class C
        {
            DateTime A(int y, int m, int d) => new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Utc);
            DateTime B(string s) => DateTime.Parse(s, null, DateTimeStyles.AdjustToUniversal);
            DateTime D(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc);
            DateTime E() => new DateTime();
            DateTimeOffset F(string s) => DateTimeOffset.Parse(s);
            bool G(DateTime v) => v.Kind == DateTimeKind.Unspecified;
        }
        """);
}
