using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

if (args.Length != 0 && (args.Length != 4 || args[0] != "--oss"))
    throw new ArgumentException("Expected --oss <source directory> <analyzer DLL> <output JSON>");

var dll = args.Length == 0 ? Path.Combine(AppContext.BaseDirectory, "Ritsu.Analyzers.dll") : args[2];
// Isolate the measured DLL from the copy in the runner’s dependency manifest.
var assembly = new AssemblyLoadContext("measured").LoadFromAssemblyPath(Path.GetFullPath(dll));
if (assembly.Location != Path.GetFullPath(dll))
    throw new InvalidOperationException($"Loaded {assembly.Location} instead of {dll}");
var analyzers = assembly.GetTypes()
    .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t)
        && t.IsDefined(typeof(DiagnosticAnalyzerAttribute), false))
    .OrderBy(t => t.Name, StringComparer.Ordinal)
    .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t)!).ToImmutableArray();
if (analyzers.IsEmpty) throw new InvalidOperationException("No analyzers found");
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
    .Split(Path.PathSeparator).Where(p => Path.GetFileName(p) != "Ritsu.Analyzers.dll")
    .Select(p => MetadataReference.CreateFromFile(p)).ToArray();

if (args.Length > 0)
{
    var reports = new List<object>();
    foreach (var project in new[] { "Dapper", "Sprache" })
    {
        var root = Path.Combine(args[1], project);
        var symbols = project == "Dapper"
            ? new[] { "PLAT_NO_REMOTING", "PLAT_SKIP_LOCALS_INIT" }
            : new[] { "STRING_IS_ENUMERABLE", "STRING_JOIN_ENUMERABLE" };
        var parse = new CSharpParseOptions(preprocessorSymbols: symbols);
        var sources = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), parse,
                Path.GetRelativePath(root, p).Replace('\\', '/'))).ToArray();
        var corpus = Compile(project, sources);
        var diagnostics = await corpus.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync();
        var findings = diagnostics.Select(d =>
        {
            var span = d.Location.GetLineSpan();
            var pos = span.StartLinePosition;
            return $"{project}/{span.Path}:{pos.Line + 1}:{pos.Character + 1}:{d.Id}";
        }).Order(StringComparer.Ordinal).ToArray();
        var stats = await Measure(corpus, analyzers, project);
        if (stats.Count != findings.Length) throw new InvalidOperationException("Unstable diagnostics");
        reports.Add(new { project, files = sources.Length, stats, findings });
    }
    File.WriteAllText(args[3], JsonSerializer.Serialize(reports, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

var trees = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Corpus"), "*.cs")
    .Order(StringComparer.Ordinal)
    .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), path: Path.GetFileName(p))).ToArray();
var compilation = Compile("Corpus", trees);

CSharpCompilation Compile(string name, SyntaxTree[] sources)
{
    if (sources.Length == 0) throw new InvalidOperationException($"Missing sources: {name}");
    var c = CSharpCompilation.Create(name, sources, references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    foreach (var error in c.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
        throw new InvalidOperationException(error.ToString());
    return c;
}

var results = new List<Result>();
foreach (var analyzer in analyzers)
{
    var ids = analyzer.SupportedDiagnostics.Select(d => d.Id).Order(StringComparer.Ordinal).ToArray();
    results.Add(await Measure(compilation, ImmutableArray.Create(analyzer), string.Join(" / ", ids)));
}
var all = await Measure(compilation, analyzers, "ALL");
var rows = results.OrderByDescending(r => r.Bytes).ToArray();
File.WriteAllLines("ritsu.csv", new[] { "IDs,Analyzer,Bytes,Milliseconds,Diagnostics" }
    .Concat(rows.Append(all).Select(r => FormattableString.Invariant(
        $"{r.Ids},{r.Name},{r.Bytes},{r.Ms:F4},{r.Count}"))));
var data = new { rows, all, files = trees.Length, sdk = Environment.Version.ToString() };
var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "report.html"));
File.WriteAllText("ritsu.html", template.Replace("/*DATA*/", JsonSerializer.Serialize(data)));
Console.WriteLine(Path.GetFullPath("ritsu.html"));

async Task<Result> Measure(CSharpCompilation target, ImmutableArray<DiagnosticAnalyzer> group, string ids)
{
    var times = new List<double>();
    var bytes = new List<long>();
    int? count = null;
    for (int i = -3; i < 11; i++)
    {
        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        var diagnostics = await target.WithAnalyzers(group).GetAnalyzerDiagnosticsAsync();
        var elapsed = Stopwatch.GetElapsedTime(start);
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        if (diagnostics.Any(d => d.Id.StartsWith("AD", StringComparison.Ordinal)))
            throw new InvalidOperationException(string.Join(Environment.NewLine, diagnostics));
        count ??= diagnostics.Length;
        if (diagnostics.Length != count) throw new InvalidOperationException($"Unstable count: {ids}");
        if (i < 0) continue;
        times.Add(elapsed.TotalMilliseconds);
        bytes.Add(allocated);
    }
    var result = new Result(ids, group.Length == 1 ? group[0].GetType().Name : "All",
        bytes.Order().ElementAt(5), times.Order().ElementAt(5), count.Value);
    Console.WriteLine(result);
    return result;
}

record Result(string Ids, string Name, long Bytes, double Ms, int Count);
