using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// UNITY004: a lookup that runs every frame.
///
/// Update, LateUpdate, FixedUpdate and OnGUI of a MonoBehaviour run every frame. A lookup there repeats
/// work whose result does not change; find the object once in Awake or Start and keep it in a field.
///
/// Reported inside those methods:
///   GetComponent&lt;Rigidbody&gt;()           on this object (this, gameObject, transform)
///   GameObject.Find("Player")             and FindWithTag, FindGameObjectsWithTag
///   FindObjectOfType&lt;GameManager&gt;()      and FindObjectsOfType, FindFirstObjectByType ...
///   Camera.main
///
/// Not reported: GetComponent on another object (hit.collider.GetComponent&lt;Enemy&gt;()), because the
/// target changes from frame to frame. Methods called from Update are not followed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LookupInUpdateAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.LookupInUpdate, Categories.Performance, DiagnosticSeverity.Warning);

    private static readonly ImmutableHashSet<string> FrameMethods = ImmutableHashSet.Create(
        "Update", "LateUpdate", "FixedUpdate", "OnGUI");

    private static readonly ImmutableHashSet<string> ComponentLookups = ImmutableHashSet.Create(
        "GetComponent", "GetComponents", "GetComponentInChildren", "GetComponentsInChildren",
        "GetComponentInParent", "GetComponentsInParent", "TryGetComponent");

    private static readonly ImmutableHashSet<string> SceneLookups = ImmutableHashSet.Create(
        "Find", "FindWithTag", "FindGameObjectWithTag", "FindGameObjectsWithTag",
        "FindObjectOfType", "FindObjectsOfType", "FindFirstObjectByType", "FindAnyObjectByType", "FindObjectsByType");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var monoBehaviour = start.Compilation.GetTypeByMetadataName("UnityEngine.MonoBehaviour");
            var unityObject = start.Compilation.GetTypeByMetadataName("UnityEngine.Object");
            var camera = start.Compilation.GetTypeByMetadataName("UnityEngine.Camera");
            if (monoBehaviour is null) return;

            start.RegisterOperationBlockStartAction(block =>
            {
                if (block.OwningSymbol is not IMethodSymbol { Parameters.Length: 0 } method
                    || !FrameMethods.Contains(method.Name)
                    || !InheritsFrom(method.ContainingType, monoBehaviour)) return;

                block.RegisterOperationAction(ctx =>
                {
                    var call = (IInvocationOperation)ctx.Operation;
                    var target = call.TargetMethod;
                    var declaring = target.ContainingType;
                    if (declaring is null || unityObject is null || !InheritsFrom(declaring, unityObject)) return;

                    var lookup =
                        (ComponentLookups.Contains(target.Name) && IsOwnObject(call.Instance))
                        || (target.IsStatic && SceneLookups.Contains(target.Name));
                    if (!lookup) return;
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, call.Syntax.GetLocation(), target.Name, method.Name));
                }, OperationKind.Invocation);

                block.RegisterOperationAction(ctx =>
                {
                    var property = (IPropertyReferenceOperation)ctx.Operation;
                    if (property.Property.Name != "main" || camera is null
                        || !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, camera)) return;
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, property.Syntax.GetLocation(), "Camera.main", method.Name));
                }, OperationKind.PropertyReference);
            });
        });
    }

    /// <summary>this, implicit this, gameObject or transform of this object.</summary>
    private static bool IsOwnObject(IOperation? instance) => instance switch
    {
        null => false,
        IInstanceReferenceOperation => true,
        IPropertyReferenceOperation { Property.Name: "gameObject" or "transform" } p =>
            p.Instance is null or IInstanceReferenceOperation,
        _ => false,
    };

    private static bool InheritsFrom(INamedTypeSymbol? type, INamedTypeSymbol baseType)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(t, baseType)) return true;
        }
        return false;
    }
}
