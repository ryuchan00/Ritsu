using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// HC002: a URL written in code. URLs change per environment and belong in configuration.
///
/// Reported:
///   new HttpClient { BaseAddress = new Uri("https://api.example.com/") }
///   const string ApiBase = "https://api.example.com";
///   await ws.ConnectAsync(new Uri("wss://game.example.com/socket"), ct);
///
/// Not reported:
///   XML and schema namespaces (http://www.w3.org/..., http://schemas.xmlsoap.org/..., https://json-schema.org/...)
///   test code
///   types listed in ritsu.hc002.allowed_types
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UrlLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.UrlLiteral, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly Regex Url = new(@"^\s*(https?|wss?|ftp)://[^\s/]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Namespace = new(
        @"^\s*https?://(www\.w3\.org|schemas\.|json-schema\.org|purl\.org|xmlns\.|docs\.oasis-open\.org)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            if (TestCode.IsTestProject(start.Compilation)) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (ILiteralOperation)ctx.Operation;
                if (op.ConstantValue.Value is not string text) return;
                if (!Url.IsMatch(text) || Namespace.IsMatch(text)) return;
                if (TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                if (AllowedPlaces.IsAllowed(ctx.Options, op.Syntax.SyntaxTree, Rule.Id, ctx.ContainingSymbol)) return;

                var shown = text.Length <= 60 ? text : text.Substring(0, 57) + "...";
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), shown));
            }, OperationKind.Literal);
        });
    }
}
