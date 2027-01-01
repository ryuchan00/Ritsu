using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
///   a method subscribed with += to an event, or to a delegate-typed field or property such as Unity's
///       EditorApplication.delayCall, in the same type, its nested types included
///       event handlers are the one sanctioned use of async void, and returning Task breaks the +=.
///       A subscription from any other type, the containing type included, is not seen,
///       so such a method is still reported.
///   async void OnClick(object sender, EventArgs e)   a designer-wired handler is never subscribed in code
///   override, an interface implementation, or the implementation of a partial method
///                                                    the signature is fixed by someone else
///   methods of a UnityEngine.MonoBehaviour subclass  Unity's synchronization context logs the exception
///   Unity messages (OnEnable, OnGUI, ...) of a UnityEngine.ScriptableObject subclass, such as
///       EditorWindow or Editor, and OnWizardCreate and the like of a UnityEditor.ScriptableWizard subclass;
///       other methods of those types are still reported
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
        "OnSceneGUI", "OnBecameVisible", "OnBecameInvisible", "OnDidOpenScene");

    private static readonly ImmutableHashSet<string> ScriptableWizardMessages = ImmutableHashSet.Create(
        "OnWizardCreate", "OnWizardUpdate", "OnWizardOtherButton");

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
            var scriptableWizard = compilation.GetTypeByMetadataName("UnityEditor.ScriptableWizard");

            start.RegisterSyntaxNodeAction(ctx =>
            {
                var declaration = (MethodDeclarationSyntax)ctx.Node;
                if (!declaration.Modifiers.Any(SyntaxKind.AsyncKeyword)
                    || declaration.ReturnType is not PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword }) return;
                if (ctx.SemanticModel.GetDeclaredSymbol(declaration, ctx.CancellationToken) is not { } method) return;
                if (IsAllowed(method, eventArgs, monoBehaviour, scriptableObject, scriptableWizard)) return;
                if (IsSubscribedInContainingType(method, ctx.SemanticModel, ctx.CancellationToken)) return;
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation(), method.Name));
            }, SyntaxKind.MethodDeclaration);
        });
    }

    // Async void methods are rare, so only they pay for this walk: a syntax scan for "+= Name" in every
    // declaration of the containing type, nested types included, and the semantic model only on a match.
    // The model covers the method's own file; in another file of a partial type a "+= Name" counts as is.
    private static bool IsSubscribedInContainingType(IMethodSymbol method, SemanticModel model, CancellationToken cancellationToken)
    {
        foreach (var reference in method.ContainingType.DeclaringSyntaxReferences)
        {
            var sameFile = reference.SyntaxTree == model.SyntaxTree;
            foreach (var assignment in reference.GetSyntax(cancellationToken).DescendantNodes()
                         .Where(node => node.IsKind(SyntaxKind.AddAssignmentExpression))
                         .Cast<AssignmentExpressionSyntax>())
            {
                if (HandlerName(assignment.Right) != method.Name) continue;
                if (!sameFile
                    || SymbolEqualityComparer.Default.Equals(
                        SubscribedMethod(AddedHandler(model.GetOperation(assignment, cancellationToken)))?.OriginalDefinition,
                        method.OriginalDefinition))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string? HandlerName(ExpressionSyntax handler)
    {
        while (true)
        {
            switch (handler)
            {
                case ParenthesizedExpressionSyntax parenthesized: handler = parenthesized.Expression; break;
                case CastExpressionSyntax cast: handler = cast.Expression; break;
                case BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: 1 } creation:
                    handler = creation.ArgumentList.Arguments[0].Expression; break;
                case MemberAccessExpressionSyntax memberAccess: return memberAccess.Name.Identifier.ValueText;
                case SimpleNameSyntax name: return name.Identifier.ValueText;
                default: return null;
            }
        }
    }

    // Unity's EditorApplication.delayCall and update are delegate fields, not events, so += on a delegate field or
    // property is a subscription too. A local or a parameter is not: whoever wrote it can make it a Func<Task>.
    private static IOperation? AddedHandler(IOperation? assignment) => assignment switch
    {
        IEventAssignmentOperation { Adds: true } subscription => subscription.HandlerValue,
        ICompoundAssignmentOperation
        {
            OperatorKind: BinaryOperatorKind.Add,
            Target: IFieldReferenceOperation or IPropertyReferenceOperation,
            Target.Type.TypeKind: TypeKind.Delegate,
        } combination =>
            combination.Value,
        _ => null,
    };

    private static IMethodSymbol? SubscribedMethod(IOperation? handler)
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
        IMethodSymbol method,
        INamedTypeSymbol? eventArgs,
        INamedTypeSymbol? monoBehaviour,
        INamedTypeSymbol? scriptableObject,
        INamedTypeSymbol? scriptableWizard) =>
        IsEventHandlerShape(method, eventArgs)
        || method.IsOverride
        || ImplementsInterfaceMember(method)
        || method.PartialDefinitionPart is not null
        || DerivesFrom(method.ContainingType, monoBehaviour)
        || (ScriptableObjectMessages.Contains(method.Name) && DerivesFrom(method.ContainingType, scriptableObject))
        || (ScriptableWizardMessages.Contains(method.Name) && DerivesFrom(method.ContainingType, scriptableWizard));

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
