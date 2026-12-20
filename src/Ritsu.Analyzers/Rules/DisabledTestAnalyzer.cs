using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TEST002: a test switched off without a link to the issue that tracks it.
///
/// When a test fails and the fix is not obvious, an AI skips the test and reports the build as green.
///
/// Reported:
///   [Fact(Skip = "flaky")]               xUnit
///   [Ignore("temporarily")]              NUnit, MSTest ([Ignore] with no reason as well)
///
/// Not reported: a reason that links an issue, matched by ritsu.test002.reason_pattern
/// (a regular expression; default: "#123", "ABC-123" or a URL).
///   [Fact(Skip = "Fails on Linux, see #482")]
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DisabledTestAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.DisabledTest, Categories.Reliability, DiagnosticSeverity.Warning);

    private const string DefaultReasonPattern = @"#\d+|\b[A-Z][A-Z0-9]+-\d+\b|https?://";

    private static readonly ImmutableHashSet<string> SkippableAttributes = ImmutableHashSet.Create(
        "FactAttribute", "TheoryAttribute");

    private static readonly ImmutableHashSet<string> IgnoreAttributes = ImmutableHashSet.Create(
        "IgnoreAttribute");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(ctx =>
        {
            foreach (var attribute in ctx.Symbol.GetAttributes())
            {
                if (attribute.AttributeClass is not { } type) continue;

                string? reason;
                if (SkippableAttributes.Contains(type.Name))
                {
                    var skip = attribute.NamedArguments.FirstOrDefault(a => a.Key == "Skip");
                    if (skip.Key is null) continue;
                    reason = skip.Value.Value as string ?? "";
                }
                else if (IgnoreAttributes.Contains(type.Name) && IsTestFramework(type))
                {
                    reason = attribute.ConstructorArguments.FirstOrDefault().Value as string ?? "";
                }
                else continue;

                var syntax = attribute.ApplicationSyntaxReference?.GetSyntax(ctx.CancellationToken);
                if (syntax is null) continue;
                if (LinksIssue(ctx.Options, syntax.SyntaxTree, reason)) continue;
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, syntax.GetLocation(), ctx.Symbol.Name));
            }
        }, SymbolKind.Method, SymbolKind.NamedType);
    }

    // [Ignore] is a common name; only the test frameworks' attribute counts.
    private static bool IsTestFramework(INamedTypeSymbol attribute)
    {
        var ns = attribute.ContainingNamespace?.ToDisplayString() ?? "";
        return ns.StartsWith("NUnit", StringComparison.Ordinal)
            || ns.StartsWith("Microsoft.VisualStudio.TestTools", StringComparison.Ordinal);
    }

    private static bool LinksIssue(AnalyzerOptions options, SyntaxTree tree, string reason)
    {
        var pattern = options.AnalyzerConfigOptionsProvider.GetOptions(tree)
            .TryGetValue("ritsu.test002.reason_pattern", out var value) && value.Trim().Length > 0
            ? value.Trim()
            : DefaultReasonPattern;
        try
        {
            return Regex.IsMatch(reason, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException)
        {
            return Regex.IsMatch(reason, DefaultReasonPattern);
        }
    }
}
