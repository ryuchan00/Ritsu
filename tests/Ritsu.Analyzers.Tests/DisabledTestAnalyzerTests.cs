using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.DisabledTestAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class DisabledTestAnalyzerTests
{
    private const string Stubs = """
        using System;
        namespace NUnit.Framework
        {
            public class TestAttribute : Attribute { }
            public class IgnoreAttribute : Attribute { public IgnoreAttribute(string reason) { } }
        }
        namespace Xunit
        {
            public class FactAttribute : Attribute { public string Skip { get; set; } }
        }
        namespace Other
        {
            public class IgnoreAttribute : Attribute { }
        }
        """;

    [Fact]
    public Task Reports_tests_disabled_without_issue() => V.VerifyAsync(Stubs + """

        namespace Tests
        {
            public class Calc
            {
                [{|TEST002:Xunit.Fact(Skip = "flaky")|}] public void A() { }
                [{|TEST002:Xunit.Fact(Skip = "")|}] public void B() { }
                [NUnit.Framework.Test, {|TEST002:NUnit.Framework.Ignore("temporarily")|}] public void C() { }
            }
            [{|TEST002:NUnit.Framework.Ignore("later")|}]
            public class Whole { }
        }
        """);

    [Fact]
    public Task Accepts_linked_issues_and_other_attributes() => V.VerifyAsync(Stubs + """

        namespace Tests
        {
            public class Calc
            {
                [Xunit.Fact] public void A() { }
                [Xunit.Fact(Skip = "Fails on Linux, see #482")] public void B() { }
                [NUnit.Framework.Ignore("Tracked in GAME-120")] public void C() { }
                [Xunit.Fact(Skip = "https://github.com/org/repo/issues/9")] public void D() { }
                [Other.Ignore] public void E() { }
            }
        }
        """);

    [Fact]
    public Task Uses_the_configured_pattern() => V.VerifyAsync(Stubs + """

        namespace Tests
        {
            public class Calc
            {
                [Xunit.Fact(Skip = "TICKET:55")] public void A() { }
                [{|TEST002:Xunit.Fact(Skip = "#482")|}] public void B() { }
            }
        }
        """, editorConfig: "ritsu.test002.reason_pattern = TICKET:\\d+");
}
