using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.GeneralExceptionAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class GeneralExceptionAnalyzerTests
{
    [Fact]
    public Task Reports_general_throw_and_catch() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() => throw {|AI008:new Exception("not found")|};
            void B() { throw {|AI008:new ApplicationException()|}; }
            void D() { try { } {|AI009:catch|} (Exception ex) { Console.WriteLine(ex); } }
            void E() { try { } {|AI009:catch|} { Console.WriteLine("failed"); } }
        }
        """);

    [Fact]
    public Task Ignores_specific_rethrow_filter_and_Main() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() => throw new InvalidOperationException();
            void B() { try { } catch (FormatException) { Console.WriteLine(); } }
            void D() { try { } catch (Exception ex) { Console.WriteLine(ex); throw; } }
            void E() { try { } catch (Exception ex) { throw new InvalidOperationException("x", ex); } }
            void F() { try { } catch (Exception ex) when (ex is not OperationCanceledException) { Console.WriteLine(ex); } }
            static int Main() { try { return 0; } catch (Exception ex) { Console.WriteLine(ex); return 1; } }
        }
        """);
}
