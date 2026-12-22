using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI004: #pragma warning disable without a reason.
///
/// Reported:
///   #pragma warning disable CS8618
///
/// Not reported (a comment on the same line or on the line above gives the reason):
///   #pragma warning disable CS8618 // set by the serializer
///
///   // The serializer sets these properties.
///   #pragma warning disable CS8618
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PragmaWithoutReasonAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.PragmaWithoutReason, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext ctx)
    {
        var root = ctx.Tree.GetRoot(ctx.CancellationToken);
        var text = ctx.Tree.GetText(ctx.CancellationToken);

        // Most files have no directives at all; then there is nothing to walk.
        if (!root.ContainsDirectives) return;

        for (var directive = root.GetFirstDirective(); directive is not null; directive = directive.GetNextDirective())
        {
            if (directive is not PragmaWarningDirectiveTriviaSyntax pragma) continue;
            if (!pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)) continue;

            if (DirectiveReason.HasReason(text, pragma, pragma.DisableOrRestoreKeyword)) continue;

            var ids = pragma.ErrorCodes.Count == 0 ? "all warnings" : pragma.ErrorCodes.ToString();
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, pragma.GetLocation(), ids));
        }
    }
}
