using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// ASYNC004: an async lambda or anonymous method passed as a void-returning delegate.
///
/// The delegate type decides what an async lambda returns. Given Action, Action&lt;T&gt; or TimerCallback
/// it becomes async void: nothing awaits the work, and an exception in it is rethrown on the thread pool
/// or synchronization context, where it crashes the process or is lost. An AI writes this often:
///   items.ForEach(async x => await SaveAsync(x));
///   Parallel.ForEach(items, async x => await SaveAsync(x));
///   new Timer(async _ => await PollAsync(), null, 0, 1000);
///   Action a = async () => await WorkAsync();
///
/// Fix: pass a delegate that returns Task and await it:
///   foreach (var x in items) await SaveAsync(x);
///   await Task.WhenAll(items.Select(SaveAsync));
///   await Parallel.ForEachAsync(items, async (x, ct) => await SaveAsync(x, ct));
///
/// Not reported:
///   button.Clicked += async (s, e) => ...   event handlers are the one sanctioned use of async void
///   EditorApplication.delayCall += async () => ...
///                                           += to a delegate-typed field or property subscribes the same way
///   Task.Run(async () => ...)               the lambda is a Func&lt;Task&gt;
///   any code in a project that references UniTask, where UNITY003 reports every async void lambda
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidLambdaAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.AsyncVoidLambda, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("Cysharp.Threading.Tasks.UniTask") is not null) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (IAnonymousFunctionOperation)ctx.Operation;
                if (!op.Symbol.IsAsync || !op.Symbol.ReturnsVoid) return;
                if (op.Parent is not IDelegateCreationOperation { Type: { } delegateType }) return;
                if (IsEventSubscription(op)) return;
                var syntax = (AnonymousFunctionExpressionSyntax)op.Syntax;
                ctx.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    syntax.AsyncKeyword.GetLocation(),
                    delegateType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            }, OperationKind.AnonymousFunction);
        });
    }

    /// <summary>
    /// x.Clicked += async (s, e) => ... to an event or a delegate-typed field or property,
    /// also through a cast or new EventHandler(...).
    /// </summary>
    private static bool IsEventSubscription(IOperation op)
    {
        var parent = op.Parent;
        while (parent is IDelegateCreationOperation or IConversionOperation)
        {
            parent = parent.Parent;
        }
        return parent is IEventAssignmentOperation { Adds: true }
            or ICompoundAssignmentOperation
            {
                OperatorKind: BinaryOperatorKind.Add,
                Target: IFieldReferenceOperation or IPropertyReferenceOperation,
                Target.Type.TypeKind: TypeKind.Delegate,
            };
    }
}
