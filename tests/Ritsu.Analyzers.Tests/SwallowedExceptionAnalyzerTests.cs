using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.SwallowedExceptionAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class SwallowedExceptionAnalyzerTests
{
    [Fact]
    public Task Reports_swallowed_exceptions() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() { try { } {|AI007:catch|} { } }
            void B() { try { } {|AI007:catch|} (Exception) { /* ignore */ } }
            object? D() { try { return 1; } {|AI007:catch|} (Exception) { return null; } }
            bool E() { try { return true; } {|AI007:catch|} { return false; } }
            int F() { try { return 1; } {|AI007:catch|} { return default; } }
            void G(int[] xs) { foreach (var x in xs) { try { } {|AI007:catch|} { continue; } } }
        }
        """);

    [Fact]
    public Task Ignores_handled_exceptions() => V.VerifyAsync("""
        using System;
        class C
        {
            void A() { try { } catch (Exception ex) { Console.Error.WriteLine(ex); } }
            void B() { try { } catch (Exception ex) { throw new InvalidOperationException("failed", ex); } }
            void D() { try { } catch { throw; } }
            object? E() { try { return 1; } catch (Exception ex) { Console.Error.WriteLine(ex); return null; } }
        }
        """);
}
