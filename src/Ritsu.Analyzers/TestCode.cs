using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Ritsu.Analyzers;

/// <summary>
/// Tells test code from production code.
/// Code is test code when its project references a test framework (the whole project counts,
/// helpers included), or when the containing method or type has a test attribute.
/// </summary>
internal static class TestCode
{
    private static readonly ImmutableArray<string> FrameworkAssemblyPrefixes = ImmutableArray.Create(
        "xunit", "nunit.framework", "Microsoft.VisualStudio.TestPlatform.TestFramework", "MSTest.TestFramework", "TUnit");

    private static readonly ImmutableHashSet<string> TestAttributes = ImmutableHashSet.Create(
        "FactAttribute", "TheoryAttribute", "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute",
        "TestMethodAttribute", "DataTestMethodAttribute", "TestClassAttribute", "TestFixtureAttribute");

    public static bool IsTestProject(Compilation compilation)
    {
        foreach (var name in compilation.ReferencedAssemblyNames)
        {
            foreach (var prefix in FrameworkAssemblyPrefixes)
            {
                if (name.Name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    public static bool HasTestAttribute(ISymbol? symbol)
    {
        for (var s = symbol; s is not null; s = s.ContainingSymbol)
        {
            if (s is not IMethodSymbol and not INamedTypeSymbol) continue;
            foreach (var attribute in s.GetAttributes())
            {
                if (attribute.AttributeClass is { } c && TestAttributes.Contains(c.Name)) return true;
            }
        }
        return false;
    }
}
