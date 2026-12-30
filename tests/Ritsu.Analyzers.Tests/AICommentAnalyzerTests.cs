using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.AICommentAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class AICommentAnalyzerTests
{
    [Fact]
    public Task Reports_placeholder_comments() => V.VerifyAsync("""
        class C
        {
            void M()
            {
                {|AI001:// ... existing code ...|}
                {|AI001:// TODO: implement validation|}
                {|AI001:// Add your logic here|}
                {|AI001:/* rest of the implementation */|}
            }
        }
        """);

    [Fact]
    public Task Reports_Japanese_placeholder_comments() => V.VerifyAsync("""
        class C
        {
            void M()
            {
                {|AI001:// 既存のコードはそのまま|}
                {|AI001:// 以下省略|}
                {|AI001:// ここに処理を書く|}
            }
        }
        """);

    [Fact]
    public Task Reports_excuse_comments() => V.VerifyAsync("""
        class C
        {
            {|AI002:// In a real application, read this from the database.|}
            const int Limit = 100;
            {|AI002:// For simplicity, we keep everything in memory.|}
            int[] items = new int[0];
            {|AI002:// 本番では設定ファイルから読む|}
            string url = "";
            {|AI002:// 簡略化のため固定値にしている|}
            int rate = 10;
        }
        """);

    [Fact]
    public Task Ignores_ordinary_comments() => V.VerifyAsync("""
        class C
        {
            /// <summary>For simplicity of the API, this takes a string.</summary>
            void M()
            {
                // Retry once because the first call warms the cache.
                // TODO: remove after the v2 migration (#123)
                // 締め日は月末。マスタの ClosingDay を参照する。
                var s = "// ... existing code ...";
            }
        }
        """);

    [Fact]
    public Task Reports_comments_on_directives() => V.VerifyAsync("""
        class C
        {
        #if true {|AI001:// TODO: implement|}
        #endif {|AI002:// For simplicity|}
        }
        """);
}
