using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Ritsu.Analyzers.Rules;

var references = new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) };
var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new ConditionalArgumentAnalyzer());
foreach (var count in new[] { 1, 100, 500 })
{
    var body = string.Join("\n", Enumerable.Range(0, count)
        .Select(i => $"var m{i} = \"value=\" + x; Log(m{i});"));
    var tree = CSharpSyntaxTree.ParseText($$"""
        class C {
            [System.Diagnostics.Conditional("TRACE")]
            static void Log(string s) {}
            void M(int x) { {{body}} }
        }
        """);
    var compilation = CSharpCompilation.Create("Bench", new[] { tree }, references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    if (compilation.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
        throw new InvalidOperationException("Invalid benchmark source");

    var times = new List<double>();
    var allocations = new List<long>();
    for (int run = -3; run < 11; run++)
    {
        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        var diagnostics = await compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync();
        var elapsed = Stopwatch.GetElapsedTime(start);
        var bytes = GC.GetTotalAllocatedBytes(true) - before;
        if (diagnostics.Length != count || diagnostics.Any(d => d.Id != "PERF001"))
            throw new InvalidOperationException("Unexpected diagnostics");
        if (run < 0) continue;
        times.Add(elapsed.TotalMilliseconds);
        allocations.Add(bytes);
    }
    Console.WriteLine($"{count} calls: {times.Order().ElementAt(5):F3} ms, {allocations.Order().ElementAt(5):N0} bytes (medians)");
}
