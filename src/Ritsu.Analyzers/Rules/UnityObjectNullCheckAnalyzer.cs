using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// UNITY001: a UnityEngine.Object checked for null in a way that skips Unity's own check.
///
/// UnityEngine.Object overloads == so that a destroyed object compares equal to null.
/// These forms do not call that operator, so a destroyed object counts as alive:
///   if (enemy is null) ...            -> if (enemy == null)
///   if (enemy is not null) ...        -> if (enemy != null)  or  if (enemy)
///   enemy?.TakeDamage(1);             -> if (enemy != null) enemy.TakeDamage(1);
///   var t = target ?? fallback;       -> var t = target != null ? target : fallback;
///   cache ??= GetComponent&lt;Rigidbody&gt;();
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnityObjectNullCheckAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.UnityObjectNullCheck, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var unityObject = start.Compilation.GetTypeByMetadataName("UnityEngine.Object");
            if (unityObject is null) return;   // not a Unity project

            start.RegisterOperationAction(ctx =>
            {
                var op = (IIsPatternOperation)ctx.Operation;
                if (!IsNullPattern(op.Pattern, out var form)) return;
                Report(ctx, op.Value.WalkDownConversion().Type, op.Syntax, form, unityObject);
            }, OperationKind.IsPattern);

            start.RegisterOperationAction(ctx =>
            {
                var op = (ICoalesceOperation)ctx.Operation;
                Report(ctx, op.Value.Type, op.Syntax, "??", unityObject);
            }, OperationKind.Coalesce);

            start.RegisterOperationAction(ctx =>
            {
                var op = (ICoalesceAssignmentOperation)ctx.Operation;
                Report(ctx, op.Target.Type, op.Syntax, "??=", unityObject);
            }, OperationKind.CoalesceAssignment);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IConditionalAccessOperation)ctx.Operation;
                Report(ctx, op.Operation.Type, op.Syntax, "?.", unityObject);
            }, OperationKind.ConditionalAccess);
        });
    }

    private static bool IsNullPattern(IPatternOperation pattern, out string form)
    {
        form = "";
        switch (pattern)
        {
            case IConstantPatternOperation c when c.Value.WalkDownConversion().ConstantValue is { HasValue: true, Value: null }:
                form = "is null";
                return true;
            case INegatedPatternOperation { Pattern: IConstantPatternOperation n }
                when n.Value.WalkDownConversion().ConstantValue is { HasValue: true, Value: null }:
                form = "is not null";
                return true;
            default:
                return false;
        }
    }

    private static void Report(OperationAnalysisContext ctx, ITypeSymbol? type, SyntaxNode syntax, string form, INamedTypeSymbol unityObject)
    {
        if (!DerivesFrom(type, unityObject)) return;
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, syntax.GetLocation(), type!.Name, form));
    }

    private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol baseType)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(t, baseType)) return true;
        }
        return false;
    }
}
