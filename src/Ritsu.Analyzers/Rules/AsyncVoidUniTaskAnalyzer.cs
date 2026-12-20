using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// UNITY003: async void in a project that uses UniTask.
///
/// An exception from async void cannot be caught by the caller and the work cannot be awaited.
/// Only checked when Cysharp.Threading.Tasks.UniTask is referenced.
///
/// Reported:
///   async void Start() { await LoadAsync(); }
///       -> void Start() => StartAsync(destroyCancellationToken).Forget();
///          async UniTaskVoid StartAsync(CancellationToken ct) { await LoadAsync(ct); }
///   async void OnClick() { ... }                    -> async UniTask OnClickAsync() / UniTaskVoid + Forget()
///   button.onClick.AddListener(async () => { ... }) -> UniTask.UnityAction(async () => { ... })
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidUniTaskAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.AsyncVoidInsteadOfUniTask, Categories.Reliability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("Cysharp.Threading.Tasks.UniTask") is null) return;

            start.RegisterSymbolAction(ctx =>
            {
                var method = (IMethodSymbol)ctx.Symbol;
                if (!method.IsAsync || !method.ReturnsVoid) return;
                foreach (var location in method.Locations)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
                }
            }, SymbolKind.Method);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IAnonymousFunctionOperation)ctx.Operation;
                if (!op.Symbol.IsAsync || !op.Symbol.ReturnsVoid) return;
                var syntax = op.Syntax;
                var location = syntax is Microsoft.CodeAnalysis.CSharp.Syntax.AnonymousFunctionExpressionSyntax f
                    ? f.AsyncKeyword.GetLocation()
                    : syntax.GetLocation();
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, "async lambda"));
            }, OperationKind.AnonymousFunction);
        });
    }
}
