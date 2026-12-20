using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.NotImplementedStubAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class NotImplementedStubAnalyzerTests
{
    [Fact]
    public Task Reports_NotImplementedException() => V.VerifyAsync("""
        using System;
        class C
        {
            void M() { {|AI003:throw new NotImplementedException();|} }
            int P => {|AI003:throw new NotImplementedException("later")|};
        }
        """);

    [Fact]
    public Task Ignores_other_exceptions_and_rethrow() => V.VerifyAsync("""
        using System;
        class C
        {
            void M() { throw new NotSupportedException(); }
            void N() { try { } catch (Exception) { throw; } }
        }
        """);
}
