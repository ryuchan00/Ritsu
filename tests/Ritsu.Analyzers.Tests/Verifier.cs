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
    /// <param name="skipSuppressionCheck">
    /// The test framework also re-runs each test with "#pragma warning disable" added, to check that the
    /// diagnostics can be suppressed. Rules that look at the pragma itself (AI004) must turn this off.
    /// </param>
    public static Task VerifyAsync(string source, bool skipSuppressionCheck = false)
    {
        var test = new CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            // .NET 8 reference assemblies, for TimeOnly and DateOnly
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        if (skipSuppressionCheck)
        {
            test.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
        }
        return test.RunAsync();
    }
}
