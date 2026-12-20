using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// DB001: a database round trip on every iteration of a loop (the N+1 problem).
///
/// Database calls that are recognized:
///   - a query that runs an IQueryable (EF Core and others): ToList, First, Count, Any, Find, ... and their Async forms
///   - DbContext.SaveChanges / SaveChangesAsync
///   - ADO.NET: DbCommand.ExecuteReader / ExecuteNonQuery / ExecuteScalar (and Async)
///   - Dapper: connection.Query* / Execute* on an IDbConnection
///
/// Loops that are recognized:
///   - the body of for / foreach / while / do (the condition of for and while too, since it runs each time;
///     the collection of a foreach runs once, so it is not a loop)
///   - a lambda passed to a LINQ to Objects method (Select, Where, ...), List.ForEach or Parallel.ForEach
///
/// Reported:
///   foreach (var order in orders)
///       order.Customer = db.Customers.First(c => c.Id == order.CustomerId);
///   var names = ids.Select(id => db.Users.Find(id)!.Name).ToList();
///   foreach (var item in items) { db.Add(item); await db.SaveChangesAsync(); }
///
/// Not reported:
///   foreach (var order in db.Orders.Where(o => o.Open).ToList()) { ... }    // the query runs once
///   db.Blogs.Select(b => b.Posts.Count()).ToList()                          // translated to one SQL query
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryInLoopAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.QueryInLoop, Categories.Performance, DiagnosticSeverity.Warning);

    /// <summary>Methods that run an IQueryable. The "Async" suffix is removed before the lookup.</summary>
    private static readonly ImmutableHashSet<string> QueryTerminals = ImmutableHashSet.Create(
        "ToList", "ToArray", "ToDictionary", "ToHashSet", "ToLookup",
        "First", "FirstOrDefault", "Single", "SingleOrDefault", "Last", "LastOrDefault",
        "ElementAt", "ElementAtOrDefault", "Any", "All", "Count", "LongCount",
        "Sum", "Min", "Max", "Average", "Contains", "Find", "Load", "ExecuteUpdate", "ExecuteDelete");

    private static readonly ImmutableHashSet<string> LoopLikeMethods = ImmutableHashSet.Create("ForEach", "ForEachAsync");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var symbols = new Symbols(start.Compilation);
            start.RegisterOperationAction(ctx => Analyze(ctx, symbols), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext ctx, Symbols symbols)
    {
        var op = (IInvocationOperation)ctx.Operation;
        if (!IsDatabaseCall(op, symbols)) return;
        if (!IsInsideLoop(op, symbols)) return;

        var method = op.TargetMethod;
        ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), method.Name));
    }

    private static bool IsDatabaseCall(IInvocationOperation op, Symbols symbols)
    {
        var method = op.TargetMethod;
        var receiverType = Receiver(op)?.Type;
        if (receiverType is null) return false;

        var name = method.Name.EndsWith("Async", StringComparison.Ordinal)
            ? method.Name.Substring(0, method.Name.Length - "Async".Length)
            : method.Name;

        // EF Core and other LINQ providers
        if (QueryTerminals.Contains(name) && symbols.IsQueryable(receiverType)) return true;

        // DbContext.SaveChanges
        if (name == "SaveChanges" && IsDbContext(receiverType)) return true;

        // ADO.NET
        if (name.StartsWith("Execute", StringComparison.Ordinal) && symbols.IsDbCommand(receiverType)) return true;

        // Dapper: extension methods on IDbConnection
        if (method.IsExtensionMethod &&
            (name.StartsWith("Query", StringComparison.Ordinal) || name.StartsWith("Execute", StringComparison.Ordinal)) &&
            symbols.IsDbConnection(receiverType))
        {
            return true;
        }

        return false;
    }

    /// <summary>The object the method is called on: the instance, or the first argument of an extension method.</summary>
    private static IOperation? Receiver(IInvocationOperation op)
    {
        if (op.Instance is not null) return op.Instance;
        if (op.TargetMethod.IsExtensionMethod && op.Arguments.Length > 0)
        {
            return op.Arguments[0].Value.WalkDownConversion();
        }
        return null;
    }

    private static bool IsDbContext(ITypeSymbol type)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.Name == "DbContext")
            {
                var ns = t.ContainingNamespace?.ToDisplayString() ?? "";
                if (ns == "Microsoft.EntityFrameworkCore" || ns == "System.Data.Entity") return true;
            }
        }
        return false;
    }

    private static bool IsInsideLoop(IOperation operation, Symbols symbols)
    {
        var child = operation;
        for (var parent = operation.Parent; parent is not null; child = parent, parent = parent.Parent)
        {
            switch (parent)
            {
                case IForEachLoopOperation forEach:
                    // The collection is evaluated once, before the loop starts.
                    if (!ReferenceEquals(child, forEach.Collection)) return true;
                    break;

                case ILoopOperation:
                    return true;

                case IAnonymousFunctionOperation lambda:
                    // A lambda only counts as a loop when it is run once per element.
                    // Anything else (a Queryable expression, Task.Run, an event handler) ends the search.
                    return IsLoopLikeLambda(lambda, symbols);

                case ILocalFunctionOperation:
                    return false;
            }
        }
        return false;
    }

    private static bool IsLoopLikeLambda(IAnonymousFunctionOperation lambda, Symbols symbols)
    {
        for (var p = lambda.Parent; p is not null; p = p.Parent)
        {
            if (p is IInvocationOperation call)
            {
                var method = call.TargetMethod;
                if (SymbolEqualityComparer.Default.Equals(method.ContainingType, symbols.Enumerable)) return true;
                if (LoopLikeMethods.Contains(method.Name)) return true;
                return false;
            }
            if (p is not (IDelegateCreationOperation or IConversionOperation or IArgumentOperation)) return false;
        }
        return false;
    }

    private sealed class Symbols
    {
        private readonly INamedTypeSymbol? _queryable;
        private readonly INamedTypeSymbol? _dbCommand;
        private readonly INamedTypeSymbol? _dbConnection;

        public INamedTypeSymbol? Enumerable { get; }

        public Symbols(Compilation compilation)
        {
            _queryable = compilation.GetTypeByMetadataName("System.Linq.IQueryable");
            _dbCommand = compilation.GetTypeByMetadataName("System.Data.IDbCommand");
            _dbConnection = compilation.GetTypeByMetadataName("System.Data.IDbConnection");
            Enumerable = compilation.GetTypeByMetadataName("System.Linq.Enumerable");
        }

        public bool IsQueryable(ITypeSymbol type) => Implements(type, _queryable);
        public bool IsDbCommand(ITypeSymbol type) => Implements(type, _dbCommand);
        public bool IsDbConnection(ITypeSymbol type) => Implements(type, _dbConnection);

        private static bool Implements(ITypeSymbol type, INamedTypeSymbol? @interface)
        {
            if (@interface is null) return false;
            if (SymbolEqualityComparer.Default.Equals(type, @interface)) return true;
            foreach (var i in type.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(i, @interface)) return true;
            }
            return false;
        }
    }
}
