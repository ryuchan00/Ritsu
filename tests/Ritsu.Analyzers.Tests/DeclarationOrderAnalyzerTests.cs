using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.DeclarationOrderAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class DeclarationOrderAnalyzerTests
{
    [Fact]
    public Task Reports_members_out_of_order() => V.VerifyAsync("""
        class Player
        {
            int hp;
            const int {|STYLE001:MaxHp|} = 100;
            void Heal() { }
            float {|STYLE001:speed|};
            static readonly int {|STYLE001:Limit|} = 3;
        }
        """);

    [Fact]
    public Task Accepts_the_order_and_nested_types_anywhere() => V.VerifyAsync("""
        using System;
        struct Point
        {
            const int Zero = 0;
            public int X;
            public event Action? Moved;
            class Nested { }
            public int Y;
            public Point(int x) { X = x; Y = 0; Moved = null; }
            public int Sum => X + Y;
            delegate void D();
            public void Move() { }
        }
        """);
}
