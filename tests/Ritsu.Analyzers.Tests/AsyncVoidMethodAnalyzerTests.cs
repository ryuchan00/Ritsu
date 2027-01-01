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
    public Task Ignores_methods_subscribed_to_an_event() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Battle
        {
            public event Action Started;
            public event Action<int> Finished;
            public event Action<int> Scored;
            public event Action<int> Paused;
        }
        class ResultPresenter
        {
            public ResultPresenter(Battle b)
            {
                b.Started += OnStarted;
                b.Finished += OnFinished;
                b.Scored += new Action<int>(OnScored);
                b.Paused += this.OnPaused;
            }
            async void OnStarted() => await Task.Yield();
            async void OnFinished(int score) => await Task.Yield();
            async void OnScored(int score) => await Task.Yield();
            async void OnPaused(int score) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Reports_methods_not_subscribed_to_an_event() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Battle { public event Action<int> Finished; }
        class ResultPresenter
        {
            public ResultPresenter(Battle b)
            {
                Action<int> a = OnAssigned;
                b.Finished -= OnRemoved;
            }
            async void {|ASYNC005:OnAssigned|}(int score) => await Task.Yield();
            async void {|ASYNC005:OnRemoved|}(int score) => await Task.Yield();
            async void {|ASYNC005:OnNothing|}(int score) => await Task.Yield();
        }
        """);

    // Only subscriptions in the method's own type count: the nested and containing types are other types.
    [Fact]
    public Task Sees_subscriptions_in_the_same_type_only() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Battle { public event Action<int> Finished; }
        class Outer
        {
            Outer(Battle b) => b.Finished += Inner.OnFromOuter;
            async void {|ASYNC005:OnFromInner|}(int score) => await Task.Yield();
            internal class Inner
            {
                Inner(Battle b, Outer o)
                {
                    b.Finished += OnSelf;
                    b.Finished += o.OnFromInner;
                }
                async void OnSelf(int score) => await Task.Yield();
                internal static async void {|ASYNC005:OnFromOuter|}(int score) => await Task.Yield();
                internal static async void {|ASYNC005:OnFromOther|}(int score) => await Task.Yield();
            }
        }
        class Other
        {
            Other(Battle b) => b.Finished += Outer.Inner.OnFromOther;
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
    public Task Ignores_Unity_messages_of_ScriptableObject_types() => V.VerifyAsync("""
        using System.Threading.Tasks;
        namespace UnityEngine { public class ScriptableObject { } }
        namespace UnityEditor { public class EditorWindow : UnityEngine.ScriptableObject { } }
        class MasterDataWindow : UnityEditor.EditorWindow
        {
            async void OnEnable() => await Task.Yield();
            async void {|ASYNC005:SaveAsync|}() => await Task.Yield();
        }
        class Settings : UnityEngine.ScriptableObject
        {
            async void OnValidate() => await Task.Yield();
        }
        class Plain
        {
            async void {|ASYNC005:OnEnable|}() => await Task.Yield();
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
