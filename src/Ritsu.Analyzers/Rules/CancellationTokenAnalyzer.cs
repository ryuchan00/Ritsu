using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// ASYNC002 / ASYNC003: cancellation that does not reach the work.
///
/// ASYNC002 - an asynchronous method (returning Task, ValueTask, UniTask or async void) that cannot be cancelled:
/// it has no CancellationToken parameter and uses no token inside (such as destroyCancellationToken in Unity).
///   public async Task SaveAsync(Order order) { ... }      -> SaveAsync(Order order, CancellationToken ct)
/// Not reported: overrides, interface implementations, Main, test methods, methods with no body,
/// and async void event handlers (object sender, EventArgs e).
///
/// ASYNC003 - a token is available (a CancellationToken parameter) but is not passed on:
///   await db.SaveChangesAsync(CancellationToken.None);
///   await client.GetAsync(url, default);
///   await stream.ReadAsync(buffer);                        // optional token left out
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CancellationTokenAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor MissingRule =
        Resources.Descriptor(DiagnosticIds.AsyncWithoutCancellationToken, Categories.Reliability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor NotForwardedRule =
        Resources.Descriptor(DiagnosticIds.CancellationTokenNotForwarded, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> AsyncReturnTypes = ImmutableHashSet.Create(
        "Task", "ValueTask", "UniTask", "UniTaskVoid", "IAsyncEnumerable");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(MissingRule, NotForwardedRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var token = start.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
            if (token is null) return;

            start.RegisterOperationBlockAction(ctx => AnalyzeMethod(ctx, token));
            start.RegisterOperationAction(ctx => AnalyzeArgument(ctx, token), OperationKind.Argument);
        });
    }

    private static void AnalyzeMethod(OperationBlockAnalysisContext ctx, INamedTypeSymbol token)
    {
        if (ctx.OwningSymbol is not IMethodSymbol method) return;
        if (method.MethodKind != MethodKind.Ordinary) return;
        if (!method.IsAsync && !AsyncReturnTypes.Contains(method.ReturnType.Name)) return;
        if (method.IsOverride || method.IsAbstract || method.IsExtern) return;
        if (method.Name is "Main" or "<Main>$") return;
        if (method.Parameters.Any(p => SymbolEqualityComparer.Default.Equals(p.Type, token))) return;
        if (TestCode.HasTestAttribute(method) || ImplementsInterface(method)) return;
        if (method.ReturnsVoid && IsEventHandlerShape(method)) return;

        // A token taken from elsewhere (a field, destroyCancellationToken, a CancellationTokenSource) is fine.
        foreach (var block in ctx.OperationBlocks)
        {
            if (block.DescendantsAndSelf().Any(o => IsRealToken(o, token))) return;
        }

        var location = method.Locations.FirstOrDefault() ?? Location.None;
        ctx.ReportDiagnostic(Diagnostic.Create(MissingRule, location, method.Name));
    }

    // CancellationToken.None and default are not a token that can be cancelled.
    private static bool IsRealToken(IOperation op, INamedTypeSymbol token) =>
        SymbolEqualityComparer.Default.Equals(op.Type, token) &&
        op is not IDefaultValueOperation &&
        op is not IPropertyReferenceOperation { Property.Name: "None" } &&
        op is not IArgumentOperation &&
        !(op.Parent is IArgumentOperation { ArgumentKind: ArgumentKind.DefaultValue });

    // (object sender, EventArgs e): the signature is fixed by the event, so no token can be added.
    private static bool IsEventHandlerShape(IMethodSymbol method)
    {
        if (method.Parameters.Length != 2 || method.Parameters[0].Type.SpecialType != SpecialType.System_Object) return false;
        for (var t = method.Parameters[1].Type; t is not null; t = t.BaseType)
        {
            if (t.ToDisplayString() == "System.EventArgs") return true;
        }
        return false;
    }

    private static bool ImplementsInterface(IMethodSymbol method)
    {
        if (!method.ExplicitInterfaceImplementations.IsEmpty) return true;
        var type = method.ContainingType;
        foreach (var i in type.AllInterfaces)
        {
            foreach (var member in i.GetMembers(method.Name))
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(member), method)) return true;
            }
        }
        return false;
    }

    private static void AnalyzeArgument(OperationAnalysisContext ctx, INamedTypeSymbol token)
    {
        var arg = (IArgumentOperation)ctx.Operation;
        if (arg.Parameter is null || !SymbolEqualityComparer.Default.Equals(arg.Parameter.Type, token)) return;

        var value = arg.Value.WalkDownConversion();
        var notForwarded =
            arg.ArgumentKind == ArgumentKind.DefaultValue ||
            value is IDefaultValueOperation ||
            value is IPropertyReferenceOperation { Property.Name: "None" } p && SymbolEqualityComparer.Default.Equals(p.Property.ContainingType, token);
        if (!notForwarded) return;

        var available = AvailableToken(ctx.ContainingSymbol, token);
        if (available is null) return;

        var location = arg.ArgumentKind == ArgumentKind.DefaultValue
            ? arg.Parent?.Syntax.GetLocation() ?? arg.Syntax.GetLocation()
            : arg.Syntax.GetLocation();
        ctx.ReportDiagnostic(Diagnostic.Create(NotForwardedRule, location, available));
    }

    private static string? AvailableToken(ISymbol symbol, INamedTypeSymbol token)
    {
        for (var s = symbol; s is IMethodSymbol m; s = m.ContainingSymbol)
        {
            var p = m.Parameters.FirstOrDefault(x => SymbolEqualityComparer.Default.Equals(x.Type, token));
            if (p is not null) return p.Name;
        }
        return null;
    }
}
