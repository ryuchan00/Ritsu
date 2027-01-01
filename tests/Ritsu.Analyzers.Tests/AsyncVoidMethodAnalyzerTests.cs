using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Ritsu.Analyzers.Rules;
using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.AsyncVoidMethodAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class AsyncVoidMethodAnalyzerTests
{
    [Fact]
    public Task Reports_async_void_methods() => V.VerifyAsync("""
        using System.Threading.Tasks;
        class C
        {
            async void {|ASYNC005:SaveAsync|}() => await Task.Yield();
            static async void {|ASYNC005:Run|}() => await Task.Yield();
            async void {|ASYNC005:Handle|}(object sender, int count) => await Task.Yield();
            async void {|ASYNC005:Send|}(string message) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Names_the_method_in_the_message()
    {
        var test = new CSharpAnalyzerTest<AsyncVoidMethodAnalyzer, DefaultVerifier>
        {
            TestCode = """
                using System.Threading.Tasks;
                class C
                {
                    async void {|#0:SaveAsync|}() => await Task.Yield();
                }
                """,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.ExpectedDiagnostics.Add(new DiagnosticResult(AsyncVoidMethodAnalyzer.Rule).WithLocation(0).WithArguments("SaveAsync"));
        return test.RunAsync();
    }

    [Fact]
    public Task Ignores_event_handlers() => V.VerifyAsync("""
        #nullable enable
        using System;
        using System.Threading.Tasks;
        class FooEventArgs : EventArgs { }
        class C
        {
            async void OnClick(object sender, EventArgs e) => await Task.Yield();
            async void OnFoo(object? sender, FooEventArgs e) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_overrides() => V.VerifyAsync("""
        using System.Threading.Tasks;
        class Base { protected virtual void OnLoaded() { } }
        class C : Base
        {
            protected override async void OnLoaded() => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_interface_implementations() => V.VerifyAsync("""
        using System.Threading.Tasks;
        interface IRunner { void Run(); }
        interface IStopper { void Stop(); }
        class C : IRunner, IStopper
        {
            public async void Run() => await Task.Yield();
            async void IStopper.Stop() => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_MonoBehaviour_methods() => V.VerifyAsync("""
        using System.Threading.Tasks;
        namespace UnityEngine { public class MonoBehaviour { } }
        class Player : UnityEngine.MonoBehaviour
        {
            async void Start() => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_task_returning_and_synchronous_methods() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class C
        {
            async Task SaveAsync() => await Task.Yield();
            async Task<int> CountAsync() { await Task.Yield(); return 1; }
            void Log() => Console.WriteLine();
        }
        """);

    [Fact]
    public Task Leaves_UniTask_projects_to_UNITY003() => V.VerifyAsync("""
        using System.Threading.Tasks;
        namespace Cysharp.Threading.Tasks { public struct UniTask { } }
        class C
        {
            async void SaveAsync() => await Task.Yield();
        }
        """);
}
