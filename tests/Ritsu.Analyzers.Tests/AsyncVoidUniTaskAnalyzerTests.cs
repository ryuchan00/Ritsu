using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.AsyncVoidUniTaskAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class AsyncVoidUniTaskAnalyzerTests
{
    private const string UniTaskStub = """
        using System;
        using System.Threading.Tasks;
        namespace Cysharp.Threading.Tasks
        {
            public struct UniTask { }
            public struct UniTaskVoid { public void Forget() { } }
        }
        """;

    [Fact]
    public Task Reports_async_void_when_UniTask_is_referenced() => V.VerifyAsync(UniTaskStub + """

        class Player
        {
            async void {|UNITY003:Start|}() => await Task.Yield();
            void Subscribe(Action a) { }
            void M() => Subscribe({|UNITY003:async|} () => await Task.Yield());
            async Task Ok() => await Task.Yield();
            void Sync() { }
        }
        """);

    [Fact]
    public Task Ignores_projects_without_UniTask() => V.VerifyAsync("""
        using System.Threading.Tasks;
        class Player
        {
            async void Start() => await Task.Yield();
        }
        """);
}
