using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.FirstWithoutContextAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class FirstWithoutContextAnalyzerTests
{
    [Fact]
    public Task Reports_First_Single_Last() => V.VerifyAsync("""
        using System.Collections.Generic;
        using System.Linq;
        class C
        {
            int A(List<int> xs, IQueryable<int> q) =>
                {|LINQ001:xs.First(x => x > 1)|} + {|LINQ001:xs.Single()|} + {|LINQ001:q.Last()|};
        }
        """);

    [Fact]
    public Task Ignores_OrDefault_and_tests() => V.VerifyAsync("""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        class FactAttribute : Attribute { }
        class C
        {
            int A(List<int> xs) => xs.FirstOrDefault(x => x > 1);
            IEnumerable<int> G(List<int> xs) => xs.GroupBy(x => x % 2).Select(g => g.First() + g.OrderBy(x => -x).First());
            IEnumerable<int> H(List<int> xs) => xs.GroupBy(x => x % 2).Select(g => {|LINQ001:g.First(x => x > 5)|});
            [Fact] public void Test() { var x = new List<int> { 1 }.First(); }
            IQueryable<int> Q(IQueryable<List<int>> orders) => orders.Select(o => o.First());
        }
        """);
}
