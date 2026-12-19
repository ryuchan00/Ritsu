using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Ritsu.Analyzers.Tests;

/// <summary>
/// アナライザーのテスト用ヘルパー。
/// コード中の {|TIME001:...|} で囲んだ範囲に、その ID の診断が出ることを検証する。
/// 囲んでいない場所に診断が出たらテストは失敗する（＝誤検知のテストにもなる）。
/// </summary>
public static class Verifier<TAnalyzer>
    where TAnalyzer : DiagnosticAnalyzer, new()
{
    public static Task VerifyAsync(string source)
    {
        var test = new CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            // .NET 8 の参照アセンブリ（TimeOnly / DateOnly を使うため）
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        return test.RunAsync();
    }
}
