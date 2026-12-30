using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// PERF001: an argument of a [Conditional] method is built in a local variable before the call.
///
/// A call to a [Conditional("DEBUG")] method is removed, arguments included, from builds without DEBUG.
/// Work done in a separate statement before the call is not removed:
///   var message = $"HP: {hp}, pos: {transform.position}";   // still runs in release builds
///   GameLog.Warning(message);                               // removed in release builds
/// Write it in the argument instead:
///   GameLog.Warning($"HP: {hp}, pos: {transform.position}");
///
/// Reported only when the local is used by that one call and nothing else, and its initializer does
/// work without side effects (string interpolation, concatenation, ToString, string.Format/Concat/Join).
/// Other calls are not reported: var ok = cache.TryAdd(k, v); Debug.Assert(ok); must keep TryAdd outside the Assert. Debug.Assert and Debug.WriteLine are
/// [Conditional] too, so this also applies outside Unity.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConditionalArgumentAnalyzer : DiagnosticAnalyzer
{
    private sealed class ScopeIndex
    {
        public readonly ILookup<string, IdentifierNameSyntax> References;

        public ScopeIndex(SyntaxNode scope, CancellationToken token)
        {
            References = scope.DescendantNodes().OfType<IdentifierNameSyntax>().ToLookup(id =>
            {
                token.ThrowIfCancellationRequested();
                return id.Identifier.ValueText;
            });
        }
    }

    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.ConditionalArgumentBuiltAhead, Categories.Performance, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var conditional = start.Compilation.GetTypeByMetadataName("System.Diagnostics.ConditionalAttribute");
            if (conditional is null) return;
            // Keep syntax only, and let the index expire with its block.
            var indexes = new ConditionalWeakTable<SyntaxNode, ScopeIndex>();
            start.RegisterOperationAction(ctx => Analyze(ctx, conditional, indexes), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext ctx, INamedTypeSymbol conditional,
        ConditionalWeakTable<SyntaxNode, ScopeIndex> indexes)
    {
        var op = (IInvocationOperation)ctx.Operation;
        var symbol = ConditionalSymbol(op.TargetMethod, conditional);
        if (symbol is null) return;

        foreach (var arg in op.Arguments)
        {
            if (arg.Value.WalkDownConversion() is not ILocalReferenceOperation local) continue;
            if (!IsBuiltAhead(local.Local, op, indexes, ctx.CancellationToken)) continue;

            ctx.ReportDiagnostic(Diagnostic.Create(
                Rule, arg.Syntax.GetLocation(), local.Local.Name, op.TargetMethod.Name, symbol));
        }
    }

    private static string? ConditionalSymbol(IMethodSymbol method, INamedTypeSymbol conditional)
    {
        var target = method.ReducedFrom ?? method;
        foreach (var attribute in target.OriginalDefinition.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, conditional) &&
                attribute.ConstructorArguments.Length == 1)
            {
                return attribute.ConstructorArguments[0].Value as string;
            }
        }
        return null;
    }

    private static bool IsBuiltAhead(ILocalSymbol local, IInvocationOperation call,
        ConditionalWeakTable<SyntaxNode, ScopeIndex> indexes, CancellationToken cancellationToken)
    {
        if (local.DeclaringSyntaxReferences.Length != 1) return false;
        if (local.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not VariableDeclaratorSyntax declarator) return false;
        if (declarator.Initializer?.Value is not { } initializer) return false;

        var model = call.SemanticModel;
        if (model is null) return false;
        if (model.GetOperation(initializer, cancellationToken) is not { } value) return false;
        if (value.ConstantValue.HasValue) return false;

        var doesWork = value.WalkDownConversion() switch
        {
            IInterpolatedStringOperation => true,
            IBinaryOperation { OperatorKind: BinaryOperatorKind.Add } b => b.Type?.SpecialType == SpecialType.System_String,
            // Only side-effect-free builders: moving any other call into the argument would remove it from release builds.
            IInvocationOperation { TargetMethod.Name: "ToString" } => true,
            IInvocationOperation i => i.TargetMethod.ContainingType.SpecialType == SpecialType.System_String &&
                                      i.TargetMethod.Name is "Format" or "Concat" or "Join",
            _ => false,
        };
        if (!doesWork) return false;

        // The local must be used by this call only.
        var scope = declarator.FirstAncestorOrSelf<BlockSyntax>() as SyntaxNode
            ?? declarator.FirstAncestorOrSelf<CompilationUnitSyntax>();
        if (scope is null) return false;

        var index = indexes.GetValue(scope, node => new ScopeIndex(node, cancellationToken));
        var found = false;
        foreach (var id in index.References[local.Name])
        {
            var symbol = model.GetSymbolInfo(id, cancellationToken).Symbol;
            if (!SymbolEqualityComparer.Default.Equals(symbol, local)) continue;
            if (found) return false;
            found = true;
        }
        return found;
    }
}
