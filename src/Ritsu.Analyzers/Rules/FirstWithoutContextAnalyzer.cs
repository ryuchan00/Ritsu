using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// LINQ001: First, Single or Last throws InvalidOperationException ("Sequence contains no elements")
/// that does not say what was missing.
///
/// Reported:
///   var item = items.First(x => x.Id == id);
///   var user = await db.Users.SingleAsync(u => u.Name == name);
///
/// Write instead:
///   var item = items.FirstOrDefault(x => x.Id == id) ?? throw new ItemNotFoundException(id);
///
/// Not reported:
///   test code, where an exception from First() is a fine failure
///   group.First() and group.OrderBy(...).First() without a predicate: a group from GroupBy is never empty
///   calls inside an expression tree (db.Orders.Select(o => o.Lines.First())), which are translated to SQL
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FirstWithoutContextAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.FirstWithoutContext, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> Methods = ImmutableHashSet.Create(
        "First", "Single", "Last", "FirstAsync", "SingleAsync", "LastAsync");

    private static readonly ImmutableHashSet<string> LinqTypes = ImmutableHashSet.Create(
        "System.Linq.Enumerable", "System.Linq.Queryable", "System.Linq.AsyncEnumerable",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    // Inside a lambda converted to Expression<T> (an EF projection), the call becomes SQL and "?? throw" does not compile.
    private static bool IsInsideExpressionTree(IOperation op)
    {
        var model = op.SemanticModel;
        if (model is null) return false;
        foreach (var node in op.Syntax.Ancestors())
        {
            if (node is Microsoft.CodeAnalysis.CSharp.Syntax.LambdaExpressionSyntax lambda)
            {
                var converted = model.GetTypeInfo(lambda).ConvertedType;
                if (converted?.OriginalDefinition.ToDisplayString() == "System.Linq.Expressions.Expression<TDelegate>") return true;
            }
        }
        return false;
    }

    // Follows OrderBy/ThenBy/Select-style calls back to the source and checks for an IGrouping.
    private static bool ComesFromGroup(IOperation source)
    {
        for (var op = source.WalkDownConversion(); op is not null;)
        {
            if (IsGrouping(op.Type)) return true;
            if (op is IInvocationOperation { TargetMethod.Name: "OrderBy" or "OrderByDescending" or "ThenBy" or "ThenByDescending" or "Select" } call &&
                call.Arguments.Length > 0)
            {
                op = call.Arguments[0].Value.WalkDownConversion();
                continue;
            }
            return false;
        }
        return false;
    }

    private static bool IsGrouping(ITypeSymbol? type)
    {
        if (type is null) return false;
        if (type.OriginalDefinition.ToDisplayString() == "System.Linq.IGrouping<TKey, TElement>") return true;
        foreach (var i in type.AllInterfaces)
        {
            if (i.OriginalDefinition.ToDisplayString() == "System.Linq.IGrouping<TKey, TElement>") return true;
        }
        return false;
    }

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            if (TestCode.IsTestProject(start.Compilation)) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (IInvocationOperation)ctx.Operation;
                var method = op.TargetMethod;
                if (!Methods.Contains(method.Name)) return;
                if (!LinqTypes.Contains(method.ContainingType.ToDisplayString())) return;
                if (TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                if (op.Arguments.Length == 1 && ComesFromGroup(op.Arguments[0].Value)) return;
                if (IsInsideExpressionTree(op)) return;

                var suggestion = method.Name.EndsWith("Async", System.StringComparison.Ordinal)
                    ? method.Name.Substring(0, method.Name.Length - 5) + "OrDefaultAsync"
                    : method.Name + "OrDefault";
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), method.Name, suggestion));
            }, OperationKind.Invocation);
        });
    }
}
