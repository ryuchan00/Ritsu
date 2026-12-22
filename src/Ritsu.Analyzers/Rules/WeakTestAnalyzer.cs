using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// TEST001: a test that cannot fail.
///
/// An AI asked to "add tests" or "make the tests pass" tends to write tests that pass whatever the code does.
///
/// Reported, for methods with a test attribute ([Fact], [Test], [TestMethod] ...):
///   no assertion at all                    [Fact] void Works() { new Calc().Add(1, 2); }
///   only constants asserted                Assert.True(true);  Assert.Equal(1, 1);
///   only a not-null / not-empty check      Assert.NotNull(result);  result.Should().NotBeNull();
///
/// An assertion is a call whose name starts with Assert, Verify, Should, Expect or Received, or whose
/// type name is Should or contains Assert or Verifier (xUnit, NUnit, MSTest, FluentAssertions, Shouldly, Moq,
/// NSubstitute, and the Roslyn analyzer test verifiers). Helpers with other names can be added:
///   ritsu.test001.assertion_methods = CheckSnapshot, AssertOk
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WeakTestAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.WeakTest, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly LocalizableString NoAssertion = Resources.Localizable("WeakTestNoAssertion");
    private static readonly LocalizableString ConstantOnly = Resources.Localizable("WeakTestConstantOnly");
    private static readonly LocalizableString NotNullOnly = Resources.Localizable("WeakTestNotNullOnly");

    private static readonly ImmutableHashSet<string> TestMethodAttributes = ImmutableHashSet.Create(
        "FactAttribute", "TheoryAttribute", "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute",
        "TestMethodAttribute", "DataTestMethodAttribute");

    private static readonly string[] AssertionPrefixes = { "Assert", "Verify", "Should", "Expect", "Received" };

    // Assertion helpers that check nothing beyond "something came back".
    private static readonly ImmutableHashSet<string> WeakAssertions = ImmutableHashSet.Create(
        "NotNull", "IsNotNull", "NotBeNull", "ShouldNotBeNull",
        "NotEmpty", "IsNotEmpty", "NotBeEmpty", "ShouldNotBeEmpty", "Should");

    // Calls that end a test on purpose: a constant message argument does not make them trivial.
    private static readonly ImmutableHashSet<string> Outcomes = ImmutableHashSet.Create(
        "Fail", "Inconclusive", "Ignore", "Skip");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterOperationBlockAction(ctx =>
        {
            if (ctx.OwningSymbol is not IMethodSymbol method || !IsTestMethod(method)) return;

            var extra = ExtraAssertionNames(ctx.Options, ctx.OperationBlocks.FirstOrDefault()?.Syntax.SyntaxTree);
            var assertions = new List<IInvocationOperation>();
            foreach (var block in ctx.OperationBlocks)
            {
                foreach (var op in block.DescendantsAndSelf())
                {
                    if (op is IInvocationOperation call && IsAssertion(call.TargetMethod, extra)) assertions.Add(call);
                }
            }

            LocalizableString? reason = null;
            if (assertions.Count == 0) reason = NoAssertion;
            else if (assertions.All(IsConstantOnly)) reason = ConstantOnly;
            else if (assertions.All(a => WeakAssertions.Contains(a.TargetMethod.Name))) reason = NotNullOnly;
            if (reason is null) return;

            foreach (var location in method.Locations)
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name, reason));
            }
        });
    }

    private static bool IsTestMethod(IMethodSymbol method) =>
        method.GetAttributes().Any(a => a.AttributeClass is { } c && TestMethodAttributes.Contains(c.Name));

    private static bool IsAssertion(IMethodSymbol target, ImmutableHashSet<string> extra)
    {
        if (extra.Contains(target.Name)) return true;
        foreach (var prefix in AssertionPrefixes)
        {
            if (target.Name.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }
        var typeName = target.ContainingType?.Name ?? "";
        return typeName.IndexOf("Assert", StringComparison.Ordinal) >= 0
            || typeName.IndexOf("Verifier", StringComparison.Ordinal) >= 0
            || typeName == "Should";
    }

    /// <summary>
    /// Assert.True(true), Assert.Equal(1, 1): every argument of an Assert method is a compile-time constant.
    /// Only Assert classes count: a verifier given a constant input (VerifyAsync("class C { }")) still tests code.
    /// </summary>
    private static bool IsConstantOnly(IInvocationOperation call)
    {
        if (Outcomes.Contains(call.TargetMethod.Name)) return false;
        if ((call.TargetMethod.ContainingType?.Name ?? "").IndexOf("Assert", StringComparison.Ordinal) < 0) return false;
        var arguments = call.Arguments.Where(a => !a.IsImplicit).ToList();
        return arguments.Count > 0 && arguments.All(a => a.Value.ConstantValue.HasValue);
    }

    private static ImmutableHashSet<string> ExtraAssertionNames(AnalyzerOptions options, SyntaxTree? tree)
    {
        if (tree is not null
            && options.AnalyzerConfigOptionsProvider.GetOptions(tree)
                .TryGetValue("ritsu.test001.assertion_methods", out var value))
        {
            return value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToImmutableHashSet();
        }
        return ImmutableHashSet<string>.Empty;
    }
}
