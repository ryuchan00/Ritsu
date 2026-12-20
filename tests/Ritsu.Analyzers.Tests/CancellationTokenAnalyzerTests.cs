using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.CancellationTokenAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class CancellationTokenAnalyzerTests
{
    [Fact]
    public Task Reports_async_methods_without_a_token() => V.VerifyAsync("""
        using System.Threading.Tasks;
        class C
        {
            public async Task {|ASYNC002:SaveAsync|}(int id) => await Task.Delay(id);
            public Task<int> {|ASYNC002:LoadAsync|}() => Task.FromResult(1);
            async void {|ASYNC002:OnClick|}() => await Task.Yield();
        }
        """);

    [Fact]
    public Task Ignores_methods_that_have_or_use_a_token() => V.VerifyAsync("""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        interface IStore { Task SaveAsync(); }
        abstract class Base { public abstract Task RunAsync(); }
        class FactAttribute : Attribute { }

        class C : Base, IStore
        {
            readonly CancellationTokenSource _cts = new();

            public async Task SaveAsync(int id, CancellationToken ct) => await Task.Delay(id, ct);
            public async Task UsesFieldAsync() => await Task.Delay(1, _cts.Token);
            public Task SaveAsync() => Task.CompletedTask;
            public override Task RunAsync() => Task.CompletedTask;
            [Fact] public async Task Test() => await Task.Yield();
            static async Task Main() => await Task.Yield();
            public int Sync() => 1;
            private async void SaveButton_Click(object sender, EventArgs e) => await Task.Yield();
        }
        """);

    [Fact]
    public Task Reports_tokens_that_are_not_passed_on() => V.VerifyAsync("""
        using System.IO;
        using System.Threading;
        using System.Threading.Tasks;
        class C
        {
            async Task A(CancellationToken ct)
            {
                await Task.Delay(1, {|ASYNC003:CancellationToken.None|});
                await Task.Delay(1, {|ASYNC003:default|});
            }

            async Task B(Stream s, byte[] buffer, CancellationToken cancellationToken)
            {
                await {|ASYNC003:s.ReadAsync(buffer)|};
                await s.ReadAsync(buffer, cancellationToken);
            }

            // No token available here: nothing to pass on (ASYNC002 asks for a parameter instead)
            async Task {|ASYNC002:D|}() => await Task.Delay(1, CancellationToken.None);
        }
        """);
}
