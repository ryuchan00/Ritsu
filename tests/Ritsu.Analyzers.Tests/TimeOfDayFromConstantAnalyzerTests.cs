using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.TimeOfDayFromConstantAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class TimeOfDayFromConstantAnalyzerTests
{
    [Fact]
    public Task Reports_AddHours_on_Today() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME004:DateTime.Today.AddHours(18)|};
            DateTime B(DateTime now) => {|TIME004:now.Date.AddHours(9)|}.AddMinutes(30);
            DateTime D(DateTime now) => {|TIME004:now.Date.Add(TimeSpan.FromHours(18))|};
        }
        """);

    [Fact]
    public Task Reports_TimeSpan_added_to_Today() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => {|TIME004:DateTime.Today + new TimeSpan(18, 0, 0)|};
        }
        """);

    [Fact]
    public Task Ignores_offsets_from_now_and_whole_days() => V.VerifyAsync("""
        using System;
        class C
        {
            DateTime A() => DateTime.Now.AddHours(1);
            DateTime B() => DateTime.Today.AddDays(1);
            DateTime D(int h) => DateTime.Today.AddHours(h);
        }
        """);
}
