using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.JapaneseTextLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class JapaneseTextLiteralAnalyzerTests
{
    [Fact]
    public Task Reports_Japanese_display_text() => V.VerifyAsync("""
        using System;
        class Label { public string text = ""; }
        class GameException : Exception { public GameException(string m) : base(m) { } }
        class Ui
        {
            void A(Label label, int count)
            {
                label.text = {|HC003:"ゲームオーバー"|};
                label.text = $"{count}{|HC003:個のアイテムを獲得しました|}";
                throw new GameException({|HC003:"所持金が足りません"|});
            }
        }
        """);

    [Fact]
    public Task Ignores_logs_attributes_ascii_and_allowed_types() => V.VerifyAsync("""
        using System;
        using System.ComponentModel;
        static class GameLog { public static void Warning(string m) { } }
        class Ui
        {
            [Description("体力")]
            public int Hp { get; set; }

            void A(int hp)
            {
                GameLog.Warning($"体力が少ない: {hp}");
                Console.WriteLine("開始");
                System.Diagnostics.Debug.WriteLine("デバッグ");
                var s = "Game Over";
            }
        }
        static class Texts { public const string GameOver = "ゲームオーバー"; }
        """, editorConfig: "ritsu.hc003.allowed_types = Texts");
}
