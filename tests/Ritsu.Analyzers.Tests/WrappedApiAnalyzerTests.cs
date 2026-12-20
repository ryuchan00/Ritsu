using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.WrappedApiAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class WrappedApiAnalyzerTests
{
    private const string UnityStub = """
        using System;
        namespace UnityEngine
        {
            public static class Random { public static int Range(int a, int b) => a; public static float value => 0; }
            public static class Debug
            {
                public static void Log(object m) { }
                public static void LogWarning(object m) { }
                public static void DrawLine(int a, int b) { }
            }
        }
        """;

    [Fact]
    public Task Reports_direct_use_outside_allowed_types() => V.VerifyAsync(UnityStub + """

        class Enemy
        {
            void A()
            {
                var r = {|API001:new Random()|};
                var s = {|API001:Random.Shared|}.Next();
                var u = {|API001:UnityEngine.Random.Range(0, 10)|};
                var v = {|API001:UnityEngine.Random.value|};
                var id = {|API002:Guid.NewGuid()|};
                var env = {|CFG001:Environment.GetEnvironmentVariable("API_KEY")|};
                {|UNITY002:UnityEngine.Debug.Log("hit")|};
                {|UNITY002:UnityEngine.Debug.LogWarning("low hp")|};
                UnityEngine.Debug.DrawLine(0, 1);
            }
        }
        """);

    [Fact]
    public Task Accepts_allowed_and_default_types() => V.VerifyAsync(UnityStub + """

        class GameRandom { int Next() => new Random(1).Next() + UnityEngine.Random.Range(0, 1); }
        class IdGenerator { Guid New() => Guid.NewGuid(); }
        class GameLog { class Inner { void W(string m) => UnityEngine.Debug.LogWarning(m); } }
        class AppSettings { string? Key => Environment.GetEnvironmentVariable("API_KEY"); }
        class DbOptions { string? Cs => Environment.GetEnvironmentVariable("DB"); }
        class Bootstrap { string? Url => Environment.GetEnvironmentVariable("URL"); }
        """, editorConfig: """
        ritsu.api001.allowed_types = GameRandom
        ritsu.api002.allowed_types = MyApp.Other, IdGenerator
        ritsu.unity002.allowed_types = GameLog
        ritsu.cfg001.allowed_types = Bootstrap
        """);
}
