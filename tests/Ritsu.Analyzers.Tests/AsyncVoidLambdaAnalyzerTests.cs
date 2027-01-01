using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Ritsu.Analyzers.Rules;
using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.AsyncVoidLambdaAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class AsyncVoidLambdaAnalyzerTests
{
    [Fact]
    public Task Reports_async_lambdas_passed_as_void_delegates() => V.VerifyAsync("""
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        class C
        {
            Task SaveAsync(int x) => Task.CompletedTask;
            Task PollAsync() => Task.CompletedTask;
            void M(List<int> items)
            {
                items.ForEach({|ASYNC004:async|} x => await SaveAsync(x));
                Parallel.ForEach(items, {|ASYNC004:async|} x => await SaveAsync(x));
                var timer = new Timer({|ASYNC004:async|} _ => await PollAsync(), null, 0, 1000);
                Action a = {|ASYNC004:async|} () => await PollAsync();
                Action b = {|ASYNC004:async|} delegate { await PollAsync(); };
                ThreadPool.QueueUserWorkItem({|ASYNC004:async|} _ => await PollAsync());
            }
        }
        """);

    [Fact]
    public Task Names_the_delegate_type_in_the_message()
    {
        var test = new CSharpAnalyzerTest<AsyncVoidLambdaAnalyzer, DefaultVerifier>
        {
            TestCode = """
                using System.Collections.Generic;
                using System.Threading;
                using System.Threading.Tasks;
                class C
                {
                    void M(List<int> items)
                    {
                        items.ForEach({|#0:async|} x => await Task.Yield());
                        var timer = new Timer({|#1:async|} _ => await Task.Yield());
                    }
                }
                """,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.ExpectedDiagnostics.Add(new DiagnosticResult(AsyncVoidLambdaAnalyzer.Rule).WithLocation(0).WithArguments("Action<int>"));
        test.ExpectedDiagnostics.Add(new DiagnosticResult(AsyncVoidLambdaAnalyzer.Rule).WithLocation(1).WithArguments("TimerCallback"));
        return test.RunAsync();
    }

    [Fact]
    public Task Ignores_event_subscriptions() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        class Button { public event EventHandler Clicked; }
        class C
        {
            void M(Button button)
            {
                button.Clicked += async (s, e) => await Task.Yield();
                button.Clicked += async delegate { await Task.Yield(); };
                button.Clicked += new EventHandler(async (s, e) => await Task.Yield());
                button.Clicked += (EventHandler)(async (s, e) => await Task.Yield());
            }
        }
        """);

    [Fact]
    public Task Ignores_additions_to_a_delegate_field_or_property() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        static class EditorApplication
        {
            public static Action delayCall;
            public static Action Update { get; set; }
        }
        class C
        {
            void M()
            {
                EditorApplication.delayCall += async () => await Task.Yield();
                EditorApplication.Update += async () => await Task.Yield();
            }
        }
        """);

    [Fact]
    public Task Reports_assignments_and_removals_from_a_delegate_field() => V.VerifyAsync("""
        using System;
        using System.Threading.Tasks;
        static class X
        {
            public static Action callback;
            public static Action delayCall;
        }
        class C
        {
            void M(Action parameter)
            {
                X.callback = {|ASYNC004:async|} () => await Task.Yield();
                X.delayCall -= {|ASYNC004:async|} () => await Task.Yield();
                Action local = null;
                local += {|ASYNC004:async|} () => await Task.Yield();
                parameter += {|ASYNC004:async|} () => await Task.Yield();
            }
        }
        """);

    [Fact]
    public Task Ignores_task_returning_and_synchronous_lambdas() => V.VerifyAsync("""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        class C
        {
            Task SaveAsync(int x) => Task.CompletedTask;
            async Task RunAsync(List<int> items)
            {
                await Task.Run(async () => await SaveAsync(1));
                Func<Task> f = async () => await SaveAsync(1);
                Func<int, Task> g = async x => await SaveAsync(x);
                await Task.WhenAll(items.Select(async x => await SaveAsync(x)));
                items.ForEach(x => Console.WriteLine(x));
                Action a = () => Console.WriteLine();
                foreach (var x in items) await SaveAsync(x);
            }
        }
        """);

    [Fact]
    public Task Leaves_UniTask_projects_to_UNITY003() => V.VerifyAsync("""
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        namespace Cysharp.Threading.Tasks { public struct UniTask { } }
        class C
        {
            void M(List<int> items)
            {
                items.ForEach(async x => await Task.Yield());
                Action a = async () => await Task.Yield();
            }
        }
        """);
}
