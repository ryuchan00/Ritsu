using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.WeakTestAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class WeakTestAnalyzerTests
{
    private const string Stubs = """
        using System;
        public class FactAttribute : Attribute { }
        public static class Assert
        {
            public static void True(bool condition) { }
            public static void Equal<T>(T expected, T actual) { }
            public static void NotNull(object value) { }
            public static void NotEmpty(string value) { }
            public static void Fail(string message) { }
            public static T Throws<T>(Action action) where T : Exception => null;
            public static System.Threading.Tasks.Task<T> ThrowsAsync<T>(Func<System.Threading.Tasks.Task> action)
                where T : Exception => null;
        }
        public class Mock { public void Verify() { } }
        public static class Verifier { public static void VerifyAsync(string source) { } }
        public static class Fluent
        {
            public static ObjectAssertions Should(this object value) => new ObjectAssertions();
        }
        public class ObjectAssertions { public void Be(object o) { } public void NotBeNull() { } }
        public class Calc { public int Add(int a, int b) => a + b; }
        """;

    [Fact]
    public Task Reports_tests_that_cannot_fail() => V.VerifyAsync(Stubs + """

        public class CalcTests
        {
            [Fact] public void {|TEST001:NoAssert|}() { new Calc().Add(1, 2); }
            [Fact] public void {|TEST001:ConstantTrue|}() { new Calc().Add(1, 2); Assert.True(true); }
            [Fact] public void {|TEST001:ConstantEqual|}() => Assert.Equal(3, 3);
            [Fact] public void {|TEST001:OnlyNotNull|}() { var c = new Calc(); Assert.NotNull(c); Assert.NotEmpty(c.ToString()); }
            [Fact] public void {|TEST001:FluentNotNull|}() => new Calc().Should().NotBeNull();
        }
        """);

    [Fact]
    public Task Accepts_real_assertions() => V.VerifyAsync(Stubs + """

        public class CalcTests
        {
            [Fact] public void Equal() => Assert.Equal(3, new Calc().Add(1, 2));
            [Fact] public void NotNullThenEqual() { var c = new Calc(); Assert.NotNull(c); Assert.Equal(3, c.Add(1, 2)); }
            [Fact] public void Throws() => Assert.Throws<ArgumentException>(() => throw new ArgumentException());
            [Fact] public void Fluent() => new Calc().Add(1, 2).Should().Be(3);
            [Fact] public void Mocked() => new Mock().Verify();
            [Fact] public void Fails() => Assert.Fail("not reached");
            [Fact] public void ConstantInput() => Verifier.VerifyAsync("class C { }");
            public void NotATest() { new Calc().Add(1, 2); }
        }
        """);

    [Fact]
    public Task Accepts_configured_assertion_helpers() => V.VerifyAsync(Stubs + """

        public class CalcTests
        {
            [Fact] public void Snapshot() => CheckSnapshot(new Calc().Add(1, 2));
            static void CheckSnapshot(int value) { }
        }
        """, editorConfig: "ritsu.test001.assertion_methods = CheckSnapshot");
    [Fact]
    public Task Accepts_xUnit_exception_assertions() => V.VerifyAsync(Stubs + """

        public class ExceptionTests
        {
            [Fact] public void Throws() => Assert.Throws<Exception>(() => throw new Exception());
            [Fact] public async System.Threading.Tasks.Task ThrowsAsync() =>
                await Assert.ThrowsAsync<Exception>(() => System.Threading.Tasks.Task.FromException(new Exception()));
        }
        """);

    [Fact]
    public Task Accepts_Shouldly_exception_assertions() => V.VerifyAsync(Stubs + """

        namespace Shouldly
        {
            public static class Should
            {
                public static void Throw<T>(Action action) where T : Exception { }
                public static System.Threading.Tasks.Task ThrowAsync<T>(Func<System.Threading.Tasks.Task> action)
                    where T : Exception => System.Threading.Tasks.Task.CompletedTask;
                public static void NotThrow(Action action) { }
                public static System.Threading.Tasks.Task NotThrowAsync(Func<System.Threading.Tasks.Task> action)
                    => System.Threading.Tasks.Task.CompletedTask;
            }
        }
        public class ExceptionTests
        {
            [Fact] public void Throws() => Shouldly.Should.Throw<Exception>(() => throw new Exception());
            [Fact] public async System.Threading.Tasks.Task ThrowsAsync() =>
                await Shouldly.Should.ThrowAsync<Exception>(() => System.Threading.Tasks.Task.FromException(new Exception()));
            [Fact] public void DoesNotThrow() => Shouldly.Should.NotThrow(() => new Calc().Add(1, 2));
            [Fact] public async System.Threading.Tasks.Task DoesNotThrowAsync() =>
                await Shouldly.Should.NotThrowAsync(() => System.Threading.Tasks.Task.CompletedTask);
        }
        """);

    [Fact]
    public Task Does_not_treat_similarly_named_business_types_as_assertions() => V.VerifyAsync(Stubs + """

        public static class ShouldService { public static void Throw() { } }
        public class BusinessTests
        {
            [Fact] public void {|TEST001:NoAssertion|}() => ShouldService.Throw();
        }
        """);
}
