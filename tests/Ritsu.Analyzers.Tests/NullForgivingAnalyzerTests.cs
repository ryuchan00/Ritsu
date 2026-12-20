using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.NullForgivingAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class NullForgivingAnalyzerTests
{
    [Fact]
    public Task Reports_null_forgiving_on_values() => V.VerifyAsync("""
        #nullable enable
        class User { public string Name { get; set; } = ""; }
        class C
        {
            User? Find(int id) => null;
            string M(User? user) => {|AI006:user!|}.Name;
            User N() => {|AI006:Find(1)!|};
        }
        """);

    [Fact]
    public Task Ignores_null_and_default_initializers() => V.VerifyAsync("""
        #nullable enable
        class Entity
        {
            public string Name { get; set; } = null!;
            public string Code { get; set; } = default!;
            public bool Flag => !true;
            public bool Diff(int a, int b) => a != b;
        }
        """);
}
