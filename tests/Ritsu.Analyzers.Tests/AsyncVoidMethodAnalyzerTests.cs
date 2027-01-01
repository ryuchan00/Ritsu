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
            public event Action<int> Resumed;
        }
        class ResultPresenter
        {
            public ResultPresenter(Battle b)
            {
                b.Started += OnStarted;
                b.Finished += OnFinished;
                b.Scored += new Action<int>(OnScored);
                b.Paused += this.OnPaused;
                b.Resumed += ((Action<int>)OnResumed);
            }
            async void OnStarted() => await Task.Yield();
            async void OnFinished(int score) => await Task.Yield();
            async void OnScored(int score) => await Task.Yield();
            async void OnPaused(int score) => await Task.Yield();
            async void OnResumed(int score) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Reports_methods_not_subscribed_to_an_event() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Battle { public event Action<int> Finished; }
        class Logger { public void OnLogged(int score) { } }
        class ResultPresenter
        {
            public ResultPresenter(Battle b, Logger logger)
            {
                Action<int> a = OnAssigned;
                b.Finished -= OnRemoved;
                b.Finished += logger.OnLogged;
            }
            async void {|ASYNC005:OnAssigned|}(int score) => await Task.Yield();
            async void {|ASYNC005:OnRemoved|}(int score) => await Task.Yield();
            async void {|ASYNC005:OnLogged|}(int score) => await Task.Yield();
            async void {|ASYNC005:OnNothing|}(int score) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_methods_added_to_a_delegate_field_or_property() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        static class EditorApplication
        {
            public static Action delayCall;
            public static Action Update { get; set; }
        }
        static class MasterDataMenu
        {
            static void Open()
            {
                EditorApplication.delayCall += Refresh;
                EditorApplication.Update += Poll;
            }
            static async void Refresh() => await Task.Yield();
            static async void Poll() => await Task.Yield();
        }
        """);

    [Fact]
    public Task Reports_methods_assigned_or_removed_from_a_delegate_field() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        static class X
        {
            public static Action callback;
            public static Action delayCall;
        }
        static class MasterDataMenu
        {
            static void Open(Action parameter)
            {
                X.callback = Refresh;
                X.delayCall -= Poll;
                Action local = null;
                local += Save;
                parameter += Load;
            }
            static async void {|ASYNC005:Refresh|}() => await Task.Yield();
            static async void {|ASYNC005:Poll|}() => await Task.Yield();
            static async void {|ASYNC005:Save|}() => await Task.Yield();
            static async void {|ASYNC005:Load|}() => await Task.Yield();
        }
        """);

    // Subscriptions in the method's own type count, its nested types included; the containing type and other types do not.
    [Fact]
    public Task Sees_subscriptions_in_the_same_type_only() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Battle { public event Action<int> Finished; }
        class Outer
        {
            Outer(Battle b) => b.Finished += Inner.OnFromOuter;
            async void OnFromInner(int score) => await Task.Yield();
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
    public Task Sees_subscriptions_in_other_files_of_a_partial_type()
    {
        var test = new CSharpAnalyzerTest<AsyncVoidMethodAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.TestState.Sources.Add("""
            using System;
            class Battle { public event Action<int> Finished; }
            partial class ResultPresenter
            {
                ResultPresenter(Battle b) => b.Finished += OnFinished;
            }
            """);
        test.TestState.Sources.Add("""
            using System.Threading.Tasks;
            partial class ResultPresenter
            {
                async void OnFinished(int score) => await Task.Yield();
                async void {|ASYNC005:OnNothing|}(int score) => await Task.Yield();
            }
            """);
        return test.RunAsync();
    }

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
    public Task Ignores_partial_method_implementations() => V.VerifyAsync("""
        using System.Threading.Tasks;
        partial class ShopViewModel
        {
            partial void OnItemIdChanged(int value);
        }
        partial class ShopViewModel
        {
            async partial void OnItemIdChanged(int value) => await Task.Yield();
            async void {|ASYNC005:SaveAsync|}() => await Task.Yield();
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
    public Task Ignores_visibility_and_wizard_messages() => V.VerifyAsync("""
        using System.Threading.Tasks;
        namespace UnityEngine { public class ScriptableObject { } }
        namespace UnityEditor
        {
            public class EditorWindow : UnityEngine.ScriptableObject { }
            public class ScriptableWizard : EditorWindow { }
        }
        class MasterDataWindow : UnityEditor.EditorWindow
        {
            async void OnBecameVisible() => await Task.Yield();
            async void {|ASYNC005:OnWizardCreate|}() => await Task.Yield();
        }
        class CreateItemWizard : UnityEditor.ScriptableWizard
        {
            async void OnWizardCreate() => await Task.Yield();
        }
        class Settings : UnityEngine.ScriptableObject
        {
            async void {|ASYNC005:OnWizardCreate|}() => await Task.Yield();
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
