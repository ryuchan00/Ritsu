using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.TimeOfDayFromConstantAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class TimeOfDayFromConstantAnalyzerTests
{
    [Fact]
    public Task TodayにAddHoursすると検出する() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME004:DateTime.Today.AddHours(18)|};
            DateTime B(DateTime now) => {|TIME004:now.Date.AddHours(9)|}.AddMinutes(30);
            DateTime D(DateTime now) => {|TIME004:now.Date.Add(TimeSpan.FromHours(18))|};
        }
        """);

    [Fact]
    public Task TodayにTimeSpanを足すと検出する() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME004:DateTime.Today + new TimeSpan(18, 0, 0)|};
        }
        """);

    [Fact]
    public Task 現在時刻からの相対や日単位は検出しない() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => DateTime.Now.AddHours(1);
            DateTime B() => DateTime.Today.AddDays(1);
            DateTime D(int h) => DateTime.Today.AddHours(h);
        }
        """);
}
