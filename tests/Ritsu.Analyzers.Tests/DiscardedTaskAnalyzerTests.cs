using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.DiscardedTaskAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class DiscardedTaskAnalyzerTests
{
    [Fact]
    public Task Reports_discarded_tasks() => V.VerifyAsync("""
        using System.Threading.Tasks;
        class Mailer
        {
            Task SendAsync() => Task.CompletedTask;
            ValueTask<int> CountAsync() => default;
            void M()
            {
                {|AI010:_ = SendAsync()|};
                {|AI010:_ = Task.Run(() => { })|};
                {|AI010:_ = CountAsync()|};
            }
        }
        """);

    [Fact]
    public Task Ignores_other_discards_and_awaited_tasks() => V.VerifyAsync("""
        using System.Collections.Generic;
        using System.Threading.Tasks;
        class Mailer
        {
            Task SendAsync() => Task.CompletedTask;
            async Task M(Dictionary<string, int> d)
            {
                await SendAsync();
                _ = d.Remove("a");
                _ = int.TryParse("1", out _);
                var t = SendAsync();
                await t;
            }
        }
        """);
}
