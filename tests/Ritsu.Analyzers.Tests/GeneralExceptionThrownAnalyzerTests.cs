using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.GeneralExceptionThrownAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class GeneralExceptionThrownAnalyzerTests
{
    [Fact]
    public Task Reports_general_exceptions() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() => throw {|AI009:new Exception("not found")|};
            void B() { throw {|AI009:new ApplicationException()|}; }
            void D() { throw {|AI009:new SystemException()|}; }
        }
        """);

    [Fact]
    public Task Ignores_specific_exceptions() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() => throw new InvalidOperationException();
            void B() { try { } catch (Exception) { throw; } }
        }
        """);
}
