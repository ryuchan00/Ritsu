using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Ritsu.Analyzers.Tests;

/// <summary>
/// Test helper for the analyzers.
/// Code wrapped in {|TIME001:...|} must get that diagnostic. A diagnostic anywhere else fails the test,
/// so the same helper also tests for false positives.
/// </summary>
public static class Verifier<TAnalyzer>
    where TAnalyzer : DiagnosticAnalyzer, new()
{
    public static Task VerifyAsync(string source)
    {
        var test = new CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            // .NET 8 reference assemblies, for TimeOnly and DateOnly
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        return test.RunAsync();
    }
}
