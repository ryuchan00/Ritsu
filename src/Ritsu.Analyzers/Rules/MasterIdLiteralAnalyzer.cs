using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// HC001: a master data ID compared with a number, so a data change needs a code change.
///
/// Reported (the value's name ends with Id, ID or Code, and it is compared with a numeric constant):
///   if (item.ItemId == 1001)
///   if (user.RoleId != AdminRoleId)        // const int AdminRoleId = 3; is still a hardcoded ID
///   switch (stage.StageId) { case 10: ... }
///   if (quest.QuestId is 5 or 6)
///   reward.RewardCode switch { 200 => ..., _ => ... }
///
/// Not reported:
///   if (item.ItemId == 0) / == -1 / == int.MaxValue   // "not set" and other sentinels
///   if (item.Kind == ItemKind.Weapon)        // enums
///   if (item.ItemId == master.SwordId)       // compared with a value from master data
///   StatusCode, ExitCode, ErrorCode, KeyCode, ThreadId and similar names (add more with ritsu.hc001.excluded_names)
///   test code
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MasterIdLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.MasterIdLiteral, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly Regex IdName = new(@"(Id|ID|Code|_id|_code)$|^(id|code)$", RegexOptions.Compiled);

    /// <summary>Names that end with Id or Code but are not master data. More can be added with ritsu.hc001.excluded_names.</summary>
    private static readonly ImmutableHashSet<string> NotMasterIds = ImmutableHashSet.Create(System.StringComparer.OrdinalIgnoreCase,
        "StatusCode", "ExitCode", "ErrorCode", "HResult", "KeyCode", "ThreadId", "ManagedThreadId", "ProcessId",
        "EventId", "SessionId", "RequestId", "TraceId", "SpanId", "CorrelationId", "ResultCode", "ReturnCode", "ResponseCode");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            if (TestCode.IsTestProject(start.Compilation)) return;

            start.RegisterOperationAction(ctx =>
            {
                var op = (IBinaryOperation)ctx.Operation;
                if (op.OperatorKind is not (BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)) return;
                if (TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;

                if (IdNameOf(op.LeftOperand, Excluded(ctx)) is { } left && IsIdConstant(op.RightOperand))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), left, op.RightOperand.Syntax.ToString()));
                }
                else if (IdNameOf(op.RightOperand, Excluded(ctx)) is { } right && IsIdConstant(op.LeftOperand))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), right, op.LeftOperand.Syntax.ToString()));
                }
            }, OperationKind.Binary);

            start.RegisterOperationAction(ctx =>
            {
                var op = (IIsPatternOperation)ctx.Operation;
                if (IdNameOf(op.Value, Excluded(ctx)) is not { } name || TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                ReportPatterns(ctx, op.Pattern, name);
            }, OperationKind.IsPattern);

            start.RegisterOperationAction(ctx =>
            {
                var op = (ISwitchOperation)ctx.Operation;
                if (IdNameOf(op.Value, Excluded(ctx)) is not { } name || TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                foreach (var section in op.Cases)
                {
                    foreach (var clause in section.Clauses)
                    {
                        if (clause is ISingleValueCaseClauseOperation single && IsIdConstant(single.Value))
                        {
                            ctx.ReportDiagnostic(Diagnostic.Create(Rule, single.Value.Syntax.GetLocation(), name, single.Value.Syntax.ToString()));
                        }
                        else if (clause is IPatternCaseClauseOperation pattern)
                        {
                            ReportPatterns(ctx, pattern.Pattern, name);
                        }
                    }
                }
            }, OperationKind.Switch);

            start.RegisterOperationAction(ctx =>
            {
                var op = (ISwitchExpressionOperation)ctx.Operation;
                if (IdNameOf(op.Value, Excluded(ctx)) is not { } name || TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                foreach (var arm in op.Arms) ReportPatterns(ctx, arm.Pattern, name);
            }, OperationKind.SwitchExpression);
        });
    }

    private static ImmutableHashSet<string> Excluded(OperationAnalysisContext ctx)
    {
        var options = ctx.Options.AnalyzerConfigOptionsProvider.GetOptions(ctx.Operation.Syntax.SyntaxTree);
        if (!options.TryGetValue("ritsu.hc001.excluded_names", out var value)) return ImmutableHashSet<string>.Empty;
        return ImmutableHashSet.CreateRange(System.StringComparer.OrdinalIgnoreCase,
            System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(value.Split(','), x => x.Trim()), x => x.Length > 0));
    }

    private static void ReportPatterns(OperationAnalysisContext ctx, IPatternOperation pattern, string name)
    {
        foreach (var p in pattern.DescendantsAndSelf())
        {
            if (p is IConstantPatternOperation constant && IsIdConstant(constant.Value))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, constant.Syntax.GetLocation(), name, constant.Value.Syntax.ToString()));
            }
        }
    }

    private static string? IdNameOf(IOperation operation, ImmutableHashSet<string> excluded)
    {
        var op = operation.WalkDownConversion();
        if (op.Type is null || !IsInteger(op.Type)) return null;
        var name = op switch
        {
            IPropertyReferenceOperation p => p.Property.Name,
            IFieldReferenceOperation f => f.Field.Name,
            ILocalReferenceOperation l => l.Local.Name,
            IParameterReferenceOperation p => p.Parameter.Name,
            _ => null,
        };
        return name is not null && IdName.IsMatch(name) && !NotMasterIds.Contains(name) && !excluded.Contains(name) ? name : null;
    }

    private static bool IsIdConstant(IOperation operation)
    {
        var op = operation.WalkDownConversion();
        if (!op.ConstantValue.HasValue || op.ConstantValue.Value is null) return false;
        if (op.Type is null || !IsInteger(op.Type)) return false;
        if (op is IFieldReferenceOperation { Field.Name: "MaxValue" or "MinValue" }) return false;   // sentinels
        if (op.ConstantValue.Value is ulong u) return u != 0;   // larger than long.MaxValue possible
        var value = System.Convert.ToInt64(op.ConstantValue.Value, System.Globalization.CultureInfo.InvariantCulture);
        return value != 0 && value != -1;
    }

    private static bool IsInteger(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or
        SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Byte or SpecialType.System_SByte;
}
