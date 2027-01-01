using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// ASYNC005: an async void method that is not an event handler.
///
/// Nobody can await an async void method, and an exception in it is rethrown on the thread pool or
/// synchronization context, where the caller cannot catch it and it crashes the process or is lost.
/// An AI writes this when it wants "fire and forget" or forgets the return type:
///   async void SaveAsync() { await db.SaveChangesAsync(); }
///
/// Fix: return Task and await it:
///   async Task SaveAsync() { await db.SaveChangesAsync(); }
///   await SaveAsync();
///
/// Not reported:
///   a method subscribed to an event with += in the same type
///       event handlers are the one sanctioned use of async void, and returning Task breaks the +=.
///       A subscription from another type, including a nested or containing type, is not seen,
///       so such a method is still reported.
///   async void OnClick(object sender, EventArgs e)   a designer-wired handler is never subscribed in code
///   override, or an interface implementation         the signature is fixed by someone else
///   methods of a UnityEngine.MonoBehaviour subclass  Unity's synchronization context logs the exception
///   Unity messages (OnEnable, OnGUI, ...) of a UnityEngine.ScriptableObject subclass, such as
///       EditorWindow or Editor; other methods of those types are still reported
///   local functions                                  they are not members of the type
///   any code in a project that references UniTask, where UNITY003 reports every async void method
/// ASYNC004 reports async lambdas that become async void.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidMethodAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.AsyncVoidMethod, Categories.Reliability, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> ScriptableObjectMessages = ImmutableHashSet.Create(
        "Awake", "OnEnable", "OnDisable", "OnDestroy", "OnValidate", "Reset", "CreateGUI", "OnGUI", "Update",
        "OnFocus", "OnLostFocus", "OnInspectorUpdate", "OnSelectionChange", "OnHierarchyChange", "OnProjectChange",
        "OnSceneGUI");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            if (compilation.GetTypeByMetadataName("Cysharp.Threading.Tasks.UniTask") is not null) return;
            var eventArgs = compilation.GetTypeByMetadataName("System.EventArgs");
            var monoBehaviour = compilation.GetTypeByMetadataName("UnityEngine.MonoBehaviour");
            var scriptableObject = compilation.GetTypeByMetadataName("UnityEngine.ScriptableObject");

            start.RegisterSymbolStartAction(typeStart =>
            {
                // Operation actions registered here see only the type's own member bodies, not those
                // of its nested types, so each type pairs its own methods with its own subscriptions.
                var candidates = ((INamedTypeSymbol)typeStart.Symbol).GetMembers().OfType<IMethodSymbol>()
                    .Where(method => method.IsAsync && method.ReturnsVoid)
                    .Where(method => !IsAllowed(method, eventArgs, monoBehaviour, scriptableObject))
                    .ToList();
                if (candidates.Count == 0) return;

                var subscribed = new ConcurrentDictionary<IMethodSymbol, byte>(SymbolEqualityComparer.Default);
                typeStart.RegisterOperationAction(ctx =>
                {
                    var assignment = (IEventAssignmentOperation)ctx.Operation;
                    if (assignment.Adds && SubscribedMethod(assignment.HandlerValue) is { } method)
                    {
                        subscribed.TryAdd(method.OriginalDefinition, 0);
                    }
                }, OperationKind.EventAssignment);

                typeStart.RegisterSymbolEndAction(ctx =>
                {
                    foreach (var method in candidates.Where(m => !subscribed.ContainsKey(m)))
                    {
                        foreach (var location in method.Locations)
                        {
                            ctx.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
                        }
                    }
                });
            }, SymbolKind.NamedType);
        });
    }

    private static IMethodSymbol? SubscribedMethod(IOperation handler)
    {
        while (true)
        {
            switch (handler)
            {
                case IConversionOperation conversion: handler = conversion.Operand; break;
                case IDelegateCreationOperation creation: handler = creation.Target; break;
                case IMethodReferenceOperation reference: return reference.Method;
                default: return null;
            }
        }
    }

    private static bool IsAllowed(
        IMethodSymbol method, INamedTypeSymbol? eventArgs, INamedTypeSymbol? monoBehaviour, INamedTypeSymbol? scriptableObject) =>
        IsEventHandlerShape(method, eventArgs)
        || method.IsOverride
        || ImplementsInterfaceMember(method)
        || DerivesFrom(method.ContainingType, monoBehaviour)
        || (ScriptableObjectMessages.Contains(method.Name) && DerivesFrom(method.ContainingType, scriptableObject));

    private static bool IsEventHandlerShape(IMethodSymbol method, INamedTypeSymbol? eventArgs) =>
        method.Parameters.Length == 2
        && method.Parameters[0].Type.SpecialType == SpecialType.System_Object
        && DerivesFrom(method.Parameters[1].Type, eventArgs);

    private static bool ImplementsInterfaceMember(IMethodSymbol method) =>
        method.ContainingType.AllInterfaces
            .SelectMany(i => i.GetMembers())
            .Any(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member), method));

    private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol? baseType)
    {
        if (baseType is null) return false;
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType)) return true;
        }
        return false;
    }
}
