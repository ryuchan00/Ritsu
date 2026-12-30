using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.ConditionalArgumentAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class ConditionalArgumentAnalyzerTests
{
    private const string Log = """
        using System.Diagnostics;
        static class GameLog
        {
            [Conditional("DEVELOPMENT_BUILD")]
            public static void Warning(string message) { }
            public static void Always(string message) { }
        }
        """;

    [Fact]
    public Task Reports_locals_built_only_for_a_conditional_call() => V.VerifyAsync(Log + """

        class C
        {
            void A(int hp, object pos)
            {
                var message = $"HP: {hp}, pos: {pos}";
                GameLog.Warning({|PERF001:message|});

                var joined = "hp=" + hp;
                GameLog.Warning({|PERF001:joined|});

                var text = pos.ToString();
                System.Diagnostics.Debug.WriteLine({|PERF001:text|});
            }
        }
        """);

    [Fact]
    public Task Ignores_inline_arguments_shared_locals_and_plain_methods() => V.VerifyAsync(Log + """

        class C
        {
            void A(int hp)
            {
                GameLog.Warning($"HP: {hp}");

                var shared = $"HP: {hp}";
                GameLog.Warning(shared);
                GameLog.Always(shared);

                var other = $"HP: {hp}";
                GameLog.Always(other);

                const string fixedText = "fixed";
                GameLog.Warning(fixedText);

                var literal = "literal";
                GameLog.Warning(literal);

                var list = new System.Collections.Generic.List<int> { 1 };
                var removed = list.Remove(1);
                System.Diagnostics.Debug.Assert(removed);
            }
        }
        """);

    [Fact]
    public Task Distinguishes_fields_and_captured_locals_with_the_same_index() => V.VerifyAsync(Log + """

        class C
        {
            string text = "";
            void A(int hp)
            {
                var text = "hp=" + hp;
                GameLog.Warning({|PERF001:text|});
                GameLog.Always(this.text);

                var shared = "hp=" + hp;
                GameLog.Warning(shared);
                System.Action later = () => GameLog.Always(shared);
            }
        }
        """);
}
