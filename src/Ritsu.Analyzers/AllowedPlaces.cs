using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers;

/// <summary>
/// "Use this only in the designated place" rules: the types where a rule does not apply.
///
/// Set in .editorconfig, as full or simple type names separated by commas:
///   ritsu.api001.allowed_types = MyGame.GameRandom, TestRandom
///
/// Code inside an allowed type (nested types included) is not reported.
/// </summary>
internal static class AllowedPlaces
{
    public static bool IsAllowed(
        AnalyzerOptions options, SyntaxTree tree, string ruleId, ISymbol? containingSymbol,
        Func<INamedTypeSymbol, bool>? byDefault = null)
    {
        var allowed = ImmutableHashSet<string>.Empty;
        var key = "ritsu." + ruleId.ToLowerInvariant() + ".allowed_types";
        if (options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(key, out var value))
        {
            allowed = value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToImmutableHashSet();
        }

        for (var type = containingSymbol as INamedTypeSymbol ?? containingSymbol?.ContainingType;
             type is not null;
             type = type.ContainingType)
        {
            if (allowed.Contains(type.Name) || allowed.Contains(type.ToDisplayString())) return true;
            if (byDefault?.Invoke(type) == true) return true;
        }
        return false;
    }
}
