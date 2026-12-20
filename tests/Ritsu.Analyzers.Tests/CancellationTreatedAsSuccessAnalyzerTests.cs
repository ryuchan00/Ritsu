using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.CancellationTreatedAsSuccessAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class CancellationTreatedAsSuccessAnalyzerTests
{
    [Fact]
    public Task Reports_cancellation_that_returns_normally() => V.VerifyAsync("""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        class C
        {
            async Task<int?> A(CancellationToken ct)
            {
                if ({|ASYNC001:ct.IsCancellationRequested|}) return null;
                for (var i = 0; i < 3; i++)
                {
                    if ({|ASYNC001:ct.IsCancellationRequested|}) { Console.WriteLine("stop"); break; }
                }
                try { await Task.Delay(1, ct); }
                {|ASYNC001:catch|} (OperationCanceledException) { return null; }
                try { await Task.Delay(1, ct); }
                {|ASYNC001:catch|} (TaskCanceledException) { }
                return 1;
            }
        }
        """);

    [Fact]
    public Task Ignores_cancellation_that_throws() => V.VerifyAsync("""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        class C
        {
            async Task A(CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                try { await Task.Delay(1, ct); }
                catch (OperationCanceledException) { Console.WriteLine("cleanup"); throw; }
                if (!ct.IsCancellationRequested) Console.WriteLine("running");
                try { await Task.Delay(1, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            }
            Task B(CancellationToken ct)
            {
                if (ct.IsCancellationRequested) return Task.FromCanceled(ct);
                return Task.CompletedTask;
            }
            Task<int> D(CancellationToken ct, TaskCompletionSource<int> tcs)
            {
                if (ct.IsCancellationRequested) { tcs.TrySetCanceled(ct); return tcs.Task; }
                return tcs.Task;
            }
            static async Task Main() { try { await Task.Delay(1); } catch (OperationCanceledException) { } }
        }
        """);

    [Fact]
    public Task Reports_UniTask_SuppressCancellationThrow() => V.VerifyAsync("""
        namespace Cysharp.Threading.Tasks
        {
            public struct UniTask { public UniTask<bool> SuppressCancellationThrow() => default; }
            public struct UniTask<T> { }
        }
        class C
        {
            void A(Cysharp.Threading.Tasks.UniTask task) { var r = {|ASYNC001:task.SuppressCancellationThrow()|}; }
        }
        """);
}
