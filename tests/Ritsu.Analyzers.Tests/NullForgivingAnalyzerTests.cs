using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.NullForgivingAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class NullForgivingAnalyzerTests
{
    [Fact]
    public Task Reports_null_forgiving_on_values() => V.VerifyAsync("""
        #nullable enable
        class User { public string Name { get; set; } = ""; }
        class C
        {
            User? Find(int id) => null;
            string M(User? user) => {|AI006:user!|}.Name;
            User N() => {|AI006:Find(1)!|};
        }
        """);

    [Fact]
    public Task Ignores_null_and_default_initializers() => V.VerifyAsync("""
        #nullable enable
        class Entity
        {
            public string Name { get; set; } = null!;
            public string Code { get; set; } = default!;
            public bool Flag => !true;
            public bool Diff(int a, int b) => a != b;
        }
        """);

    [Fact]
    public Task Ignores_test_attributes_but_reports_production_code() => V.VerifyAsync("""
        #nullable enable
        using System;
        class FactAttribute : Attribute { }
        class TestFixtureAttribute : Attribute { }
        class Mixed
        {
            [Fact] public void Test() { var length = Get()!.Length; }
            string? Get() => null;
            int Production() => {|AI006:Get()!|}.Length;
        }
        [TestFixture]
        class Fixture
        {
            string Read(string? value) => value!;
        }
        """);

    [Fact]
    public async Task Ignores_helpers_in_test_projects()
    {
        var test = new Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerTest<
            Ritsu.Analyzers.Rules.NullForgivingAnalyzer, Microsoft.CodeAnalysis.Testing.DefaultVerifier>
        {
            ReferenceAssemblies = Microsoft.CodeAnalysis.Testing.ReferenceAssemblies.Net.Net80,
            TestCode = """
                #nullable enable
                class FakeHandler
                {
                    string Read(System.Text.Json.JsonElement root) => root.GetProperty("userId").GetString()!;
                }
                """,
        };
        test.TestState.AdditionalReferences.Add(
            Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(typeof(FactAttribute).Assembly.Location));
        await test.RunAsync();
    }
}
