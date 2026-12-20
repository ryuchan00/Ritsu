using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.SuppressMessageWithoutJustificationAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class SuppressMessageWithoutJustificationAnalyzerTests
{
    [Fact]
    public Task Reports_missing_empty_or_pending_justification() => V.VerifyAsync("""
        using System.Diagnostics.CodeAnalysis;
        class C
        {
            [{|AI005:SuppressMessage("Usage", "CA2201")|}]
            void A() { }
            [{|AI005:SuppressMessage("Usage", "CA2201", Justification = "")|}]
            void B() { }
            [{|AI005:SuppressMessage("Usage", "CA2201", Justification = "<Pending>")|}]
            void D() { }
            [{|AI005:UnconditionalSuppressMessage("Trimming", "IL2026")|}]
            void E() { }
        }
        """);

    [Fact]
    public Task Accepts_justification() => V.VerifyAsync("""
        using System.Diagnostics.CodeAnalysis;
        class C
        {
            [SuppressMessage("Usage", "CA2201", Justification = "Matches the legacy API")]
            void A() { }
            [System.Obsolete]
            void B() { }
        }
        """);
}
