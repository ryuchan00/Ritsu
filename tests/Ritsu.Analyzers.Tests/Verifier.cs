using System.Reflection;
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
    /// <param name="editorConfig">Lines to put under [*] in an .editorconfig, for rules with options.</param>
    /// <param name="references">Libraries the source uses, for testing against real types instead of stubs.</param>
    public static Task VerifyAsync(
        string source, bool skipSuppressionCheck = false, string? editorConfig = null, Assembly[]? references = null)
    {
        var test = new CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            // .NET 8 reference assemblies, for TimeOnly and DateOnly
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        foreach (var reference in references ?? [])
        {
            test.TestState.AdditionalReferences.Add(reference);
        }
        if (editorConfig is not null)
        {
            test.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", $"root = true\n\n[*]\n{editorConfig}\n"));
        }
        if (skipSuppressionCheck)
        {
            test.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
        }
        return test.RunAsync();
    }
}
