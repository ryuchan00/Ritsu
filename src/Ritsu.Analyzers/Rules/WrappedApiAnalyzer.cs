using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// APIs that must go through one place in the project. Each rule takes the allowed types from
/// .editorconfig (see <see cref="AllowedPlaces"/>):
///
/// API001 - random numbers: new Random(), Random.Shared, UnityEngine.Random.*
///   ritsu.api001.allowed_types = MyGame.GameRandom
/// API002 - Guid.NewGuid() (and Guid.CreateVersion7())
///   ritsu.api002.allowed_types = MyApp.IdGenerator
/// CFG001 - Environment.GetEnvironmentVariable(s)
///   ritsu.cfg001.allowed_types = MyApp.AppSettings
///   Without the option, types named *Settings, *Options, *Config, *Configuration and Program are allowed.
/// UNITY002 - UnityEngine.Debug.Log, LogWarning, LogError, LogException, LogFormat, ...
///   ritsu.unity002.allowed_types = MyGame.GameLog
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WrappedApiAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor RandomRule =
        Resources.Descriptor(DiagnosticIds.DirectRandom, Categories.Maintainability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor GuidRule =
        Resources.Descriptor(DiagnosticIds.DirectNewGuid, Categories.Maintainability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor EnvironmentRule =
        Resources.Descriptor(DiagnosticIds.EnvironmentVariableAccess, Categories.Maintainability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor UnityLogRule =
        Resources.Descriptor(DiagnosticIds.DirectUnityDebugLog, Categories.Maintainability, DiagnosticSeverity.Warning);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RandomRule, GuidRule, EnvironmentRule, UnityLogRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var c = start.Compilation;
            var random = c.GetTypeByMetadataName("System.Random");
            var unityRandom = c.GetTypeByMetadataName("UnityEngine.Random");
            var guid = c.GetTypeByMetadataName("System.Guid");
            var environment = c.GetTypeByMetadataName("System.Environment");
            var unityDebug = c.GetTypeByMetadataName("UnityEngine.Debug");

            start.RegisterOperationAction(ctx =>
            {
                var op = (IObjectCreationOperation)ctx.Operation;
                if (Is(op.Type, random)) Report(ctx, RandomRule, "new Random()");
            }, OperationKind.ObjectCreation);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IPropertyReferenceOperation)ctx.Operation;
                var type = op.Property.ContainingType;
                if ((Is(type, random) && op.Property.Name == "Shared") || Is(type, unityRandom))
                {
                    Report(ctx, RandomRule, type.Name + "." + op.Property.Name);
                }
            }, OperationKind.PropertyReference);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IInvocationOperation)ctx.Operation;
                var method = op.TargetMethod;
                var type = method.ContainingType;
                var name = type.Name + "." + method.Name + "()";

                if (Is(type, unityRandom))
                {
                    Report(ctx, RandomRule, name);
                }
                else if (Is(type, guid) && method.Name is "NewGuid" or "CreateVersion7")
                {
                    Report(ctx, GuidRule, name);
                }
                else if (Is(type, environment) && method.Name is "GetEnvironmentVariable" or "GetEnvironmentVariables")
                {
                    Report(ctx, EnvironmentRule, name, IsConfigurationType);
                }
                else if (Is(type, unityDebug) && method.Name.StartsWith("Log", StringComparison.Ordinal))
                {
                    Report(ctx, UnityLogRule, name);
                }
            }, OperationKind.Invocation);
        });
    }

    private static bool Is(ITypeSymbol? type, INamedTypeSymbol? expected) =>
        expected is not null && SymbolEqualityComparer.Default.Equals(type, expected);

    private static void Report(OperationAnalysisContext ctx, DiagnosticDescriptor rule, string name,
        Func<INamedTypeSymbol, bool>? byDefault = null)
    {
        var tree = ctx.Operation.Syntax.SyntaxTree;
        if (AllowedPlaces.IsAllowed(ctx.Options, tree, rule.Id, ctx.ContainingSymbol, byDefault)) return;
        ctx.ReportDiagnostic(Diagnostic.Create(rule, ctx.Operation.Syntax.GetLocation(), name));
    }

    private static bool IsConfigurationType(INamedTypeSymbol type) =>
        type.Name == "Program" ||
        type.Name.EndsWith("Settings", StringComparison.Ordinal) ||
        type.Name.EndsWith("Options", StringComparison.Ordinal) ||
        type.Name.EndsWith("Config", StringComparison.Ordinal) ||
        type.Name.EndsWith("Configuration", StringComparison.Ordinal);
}
