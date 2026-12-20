using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Ritsu.Analyzers.Rules;

/// <summary>
/// AI001 / AI002: comments that AI assistants leave behind.
///
/// AI001 (placeholder) - the comment stands in for code that was never written:
///   // ... existing code ...
///   // Add your logic here
///   // TODO: implement
///   // 以下省略 / ここに処理を書く
///
/// AI002 (excuse) - the comment admits that the code is a shortcut:
///   // In a real application, you would read this from the database.
///   // For simplicity, we hardcode the value.
///   // 本番では設定ファイルから読む / 簡略化のため
///
/// Both are plain text checks on comments. XML doc comments are not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AICommentAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor PlaceholderRule =
        Resources.Descriptor(DiagnosticIds.PlaceholderComment, Categories.Maintainability, DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor ExcuseRule =
        Resources.Descriptor(DiagnosticIds.ExcuseComment, Categories.Maintainability, DiagnosticSeverity.Warning);

    private const RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    private static readonly Regex Placeholder = new(
        string.Join("|",
            @"\.\.\.\s*(existing|rest of|remaining|previous|other|more)\b",
            @"\b(existing|unchanged|remaining|previous) (code|implementation|logic|methods?|members?)\b",
            @"\brest of (the )?(code|implementation|logic|method|class|file)\b",
            @"\b(add|put|insert|write|implement) (your|the|actual|real)( own)? (logic|code|implementation)( goes)? here\b",
            @"\b(your|actual|real) (code|logic|implementation) (goes )?here\b",
            @"\bimplement(ation)? (goes )?here\b",
            @"\bTODO\b\W*(implement|add (the )?(logic|implementation))",
            @"\b(code|implementation|logic) (omitted|elided)\b",
            @"\bsame as (above|before)\b",
            @"既存の(コード|処理|実装)",
            @"(以下|残り|後略|中略).{0,10}(省略|同様|略)",
            @"(コード|実装|処理|ロジック)(は|を)?省略",
            @"ここに.{0,20}(実装|処理|ロジック|コード).{0,10}(書|追加|記述|入れ)",
            @"TODO\W*実装"),
        Options);

    private static readonly Regex Excuse = new(
        string.Join("|",
            @"\bin a (real|production|real-world|actual) (app|application|project|system|implementation|scenario|environment|world)\b",
            @"\bin (a )?real[- ]world (code|usage|apps?|applications?|scenarios?)\b",
            @"\bin production,? (you|we|this) (would|should|might)\b",
            @"\bfor (simplicity|brevity|demonstration|demo purposes|the sake of simplicity|now)\b",
            @"\bthis is (just )?(a )?(simplified|placeholder|mock|dummy|naive)\b",
            @"\bsimplified (version|implementation|example|logic)\b",
            @"\b(you|we) (may|might|would|should|could) want to\b",
            @"実際の(アプリ|アプリケーション|プロジェクト|システム|運用|実装|環境)では",
            @"本番(環境)?では",
            @"簡略化(のため|して|した|しています)",
            @"簡単のため",
            @"(簡易|暫定)的な(実装|処理)",
            @"デモ(用|のため)",
            @"とりあえず",
            @"仮(の)?実装"),
        Options);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(PlaceholderRule, ExcuseRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext ctx)
    {
        var root = ctx.Tree.GetRoot(ctx.CancellationToken);
        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) &&
                !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            {
                continue;
            }

            var text = trivia.ToString();
            var rule = Placeholder.IsMatch(text) ? PlaceholderRule
                : Excuse.IsMatch(text) ? ExcuseRule
                : null;
            if (rule is null) continue;

            ctx.ReportDiagnostic(Diagnostic.Create(rule, trivia.GetLocation(), Shorten(text)));
        }
    }

    private static string Shorten(string comment)
    {
        var text = comment.Trim();
        var newline = text.IndexOfAny(new[] { '\r', '\n' });
        if (newline >= 0) text = text.Substring(0, newline).TrimEnd() + " ...";
        text = Regex.Replace(text, @"\s+", " ");
        return text.Length <= 60 ? text : text.Substring(0, 57) + "...";
    }
}
