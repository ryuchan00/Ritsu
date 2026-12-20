using System;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// HC003: Japanese display text written in code. Text shown to users belongs in resources
/// (resx, localization tables) or master data, so it can be fixed and translated without a release.
///
/// Reported:
///   label.text = "ゲームオーバー";
///   ShowDialog($"{count}個のアイテムを獲得しました");
///   throw new GameException("所持金が足りません");     // messages that may reach users
///
/// Not reported:
///   log calls: Debug.Log("..."), logger.LogWarning("..."), GameLog.Warning("...")
///     (a method whose name starts with Log, or a type whose name contains Log or Logger, or Debug/Trace)
///   attribute arguments: [Tooltip("体力")], [Header("設定")]
///   test code, and types listed in ritsu.hc003.allowed_types (for example the class that holds the texts)
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JapaneseTextLiteralAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.JapaneseTextLiteral, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly Regex Japanese = new(
        @"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]", RegexOptions.Compiled);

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
                var op = (ILiteralOperation)ctx.Operation;
                if (op.ConstantValue.Value is not string text || !Japanese.IsMatch(text)) return;
                if (op.Syntax.FirstAncestorOrSelf<AttributeSyntax>() is not null) return;
                if (IsLogArgument(op)) return;
                if (TestCode.HasTestAttribute(ctx.ContainingSymbol)) return;
                if (AllowedPlaces.IsAllowed(ctx.Options, op.Syntax.SyntaxTree, Rule.Id, ctx.ContainingSymbol)) return;

                var shown = text.Length <= 30 ? text : text.Substring(0, 27) + "...";
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, op.Syntax.GetLocation(), shown));
            }, OperationKind.Literal);
        });
    }

    // The literal (or the interpolated string it is part of) is an argument of a log call.
    private static bool IsLogArgument(IOperation op)
    {
        for (var p = op.Parent; p is not null; p = p.Parent)
        {
            if (p is IInvocationOperation call)
            {
                var method = call.TargetMethod;
                var typeName = method.ContainingType.Name;
                return method.Name.StartsWith("Log", StringComparison.Ordinal) ||
                       typeName.IndexOf("Log", StringComparison.Ordinal) >= 0 ||
                       typeName is "Debug" or "Trace" or "Console";
            }
            if (p is IBlockOperation or IMethodBodyBaseOperation or IObjectCreationOperation or ISimpleAssignmentOperation or
                IReturnOperation or IVariableDeclaratorOperation or IFieldInitializerOperation)
            {
                return false;
            }
        }
        return false;
    }
}
