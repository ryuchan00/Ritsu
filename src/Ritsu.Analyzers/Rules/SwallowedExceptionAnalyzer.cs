using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI007: a catch block that swallows the exception, so the failure disappears.
///
/// Reported:
///   catch { }
///   catch (Exception) { /* ignore */ }
///   catch (Exception) { return null; }
///   catch (Exception) { return false; }
///   catch { return default; }
///   catch { continue; }
///
/// Not reported:
///   catch (Exception ex) { logger.LogError(ex, "..."); return null; }
///   catch (Exception ex) { throw new AppException("...", ex); }
///
/// To ignore an exception on purpose, suppress the warning with a reason,
/// for example #pragma warning disable AI007 // cleanup is best effort (AI004 then checks the reason).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SwallowedExceptionAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.SwallowedException, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.CatchClause);
    }

    private static void Analyze(SyntaxNodeAnalysisContext ctx)
    {
        var clause = (CatchClauseSyntax)ctx.Node;
        var statements = clause.Block.Statements;

        var swallowed = statements.Count == 0
            || (statements.Count == 1 && IsGiveUp(statements[0]));
        if (!swallowed) return;

        var caught = clause.Declaration?.Type.ToString() ?? "all exceptions";
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, clause.CatchKeyword.GetLocation(), caught));
    }

    // return; return null; return false; return default; return 0; return ""; continue; break;
    private static bool IsGiveUp(StatementSyntax statement) => statement switch
    {
        ContinueStatementSyntax or BreakStatementSyntax => true,
        ReturnStatementSyntax { Expression: null } => true,
        ReturnStatementSyntax { Expression: LiteralExpressionSyntax } => true,
        ReturnStatementSyntax { Expression: DefaultExpressionSyntax } => true,
        _ => false,
    };
}
