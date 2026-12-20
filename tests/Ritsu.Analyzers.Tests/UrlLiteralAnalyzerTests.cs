using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.UrlLiteralAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class UrlLiteralAnalyzerTests
{
    [Fact]
    public Task Reports_urls_in_code() => V.VerifyAsync("""
        using System;
        class C
        {
            const string ApiBase = {|HC002:"https://api.example.com"|};
            Uri A() => new Uri({|HC002:"wss://game.example.com/socket"|});
            string B() => {|HC002:"http://localhost:5000/health"|};
        }
        """);

    [Fact]
    public Task Ignores_namespaces_text_and_allowed_types() => V.VerifyAsync("""
        class C
        {
            string A() => "http://www.w3.org/2001/XMLSchema";
            string B() => "http://schemas.xmlsoap.org/soap/envelope/";
            string D() => "See the docs for details";
            string E() => "https://";
        }
        class Endpoints { public const string Api = "https://api.example.com"; }
        """, editorConfig: "ritsu.hc002.allowed_types = Endpoints");
}
