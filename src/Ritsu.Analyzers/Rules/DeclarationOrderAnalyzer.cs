using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// STYLE001: members out of order. Inside a class, struct or record the order is
///   1. constants
///   2. fields (static or instance, readonly or not; event fields count as fields)
///   3. everything else (properties, constructors, methods, events, indexers, operators)
/// Nested types and delegates may go anywhere.
///
/// Reported:
///   class Player
///   {
///       int hp;
///       const int MaxHp = 100;        // constant after a field
///       void Heal() { }
///       float speed;                  // field after a method
///   }
///
/// StyleCop (SA1201, SA1203) has a finer order; this rule only enforces the three groups.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeclarationOrderAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule =
        Resources.Descriptor(DiagnosticIds.DeclarationOrder, Categories.Maintainability, DiagnosticSeverity.Warning);

    private static readonly LocalizableString[] GroupNames =
    {
        Resources.Localizable("GroupConstant"), Resources.Localizable("GroupField"), Resources.Localizable("GroupMember"),
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze,
            SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext ctx)
    {
        var type = (TypeDeclarationSyntax)ctx.Node;
        var highest = -1;

        foreach (var member in type.Members)
        {
            var group = GroupOf(member);
            if (group < 0) continue;

            if (group < highest)
            {
                ctx.ReportDiagnostic(Diagnostic.Create(
                    Rule, NameLocation(member), NameOf(member), GroupNames[group], GroupNames[highest]));
            }
            else
            {
                highest = group;
            }
        }
    }

    private static int GroupOf(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax or DelegateDeclarationSyntax => -1,
        FieldDeclarationSyntax f when f.Modifiers.Any(SyntaxKind.ConstKeyword) => 0,
        FieldDeclarationSyntax or EventFieldDeclarationSyntax => 1,
        _ => 2,
    };

    private static string NameOf(MemberDeclarationSyntax member) => member switch
    {
        BaseFieldDeclarationSyntax f => f.Declaration.Variables[0].Identifier.ValueText,
        MethodDeclarationSyntax m => m.Identifier.ValueText,
        PropertyDeclarationSyntax p => p.Identifier.ValueText,
        ConstructorDeclarationSyntax c => c.Identifier.ValueText,
        EventDeclarationSyntax e => e.Identifier.ValueText,
        _ => member.Kind().ToString(),
    };

    private static Location NameLocation(MemberDeclarationSyntax member) => member switch
    {
        BaseFieldDeclarationSyntax f => f.Declaration.Variables[0].Identifier.GetLocation(),
        MethodDeclarationSyntax m => m.Identifier.GetLocation(),
        PropertyDeclarationSyntax p => p.Identifier.GetLocation(),
        ConstructorDeclarationSyntax c => c.Identifier.GetLocation(),
        EventDeclarationSyntax e => e.Identifier.GetLocation(),
        _ => member.GetLocation(),
    };
}
