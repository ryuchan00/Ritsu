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
        var stats = await Measure(() => Compile(project, Reparse(sources), check: false), analyzers, project);
        if (stats.Count != findings.Length) throw new InvalidOperationException("Unstable diagnostics");
        reports.Add(new { project, files = sources.Length, stats, findings });
    }
    File.WriteAllText(args[3], JsonSerializer.Serialize(reports, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

var trees = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Corpus"), "*.cs")
    .Order(StringComparer.Ordinal)
    .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), path: Path.GetFileName(p))).ToArray();
Compile("Corpus", trees); // stops on a compile error

// Rules may cache what they find per syntax tree, and a build sees each tree only once.
SyntaxTree[] Reparse(SyntaxTree[] sources) => sources
    .Select(t => CSharpSyntaxTree.ParseText(t.GetText(), (CSharpParseOptions)t.Options, t.FilePath)).ToArray();

CSharpCompilation Compile(string name, SyntaxTree[] sources, bool check = true)
{
    if (sources.Length == 0) throw new InvalidOperationException($"Missing sources: {name}");
    var c = CSharpCompilation.Create(name, sources, references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    if (!check) return c;
    foreach (var error in c.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
        throw new InvalidOperationException(error.ToString());
    return c;
}

CSharpCompilation Fresh() => Compile("Corpus", Reparse(trees), check: false);
var (baselineMs, ownMs) = await MeasureOwn(Fresh, analyzers.Select(a => ImmutableArray.Create(a)).Append(analyzers).ToArray());
var results = new List<Result>();
foreach (var analyzer in analyzers)
{
    var ids = analyzer.SupportedDiagnostics.Select(d => d.Id).Order(StringComparer.Ordinal).ToArray();
    var alone = await Measure(Fresh, ImmutableArray.Create(analyzer), string.Join(" / ", ids));
    results.Add(alone with { OwnMs = ownMs[results.Count] });
}
var all = await Measure(Fresh, analyzers, "ALL") with { OwnMs = ownMs[^1] };
var rows = results.OrderByDescending(r => r.OwnMs).ToArray();
File.WriteAllLines("ritsu.csv", new[] { "IDs,Analyzer,Bytes,Milliseconds,Diagnostics,OwnMilliseconds" }
    .Concat(rows.Append(all).Select(r => FormattableString.Invariant(
        $"{r.Ids},{r.Name},{r.Bytes},{r.Ms:F4},{r.Count},{r.OwnMs:F4}"))));
var data = new { rows, all, baselineMs, files = trees.Length, sdk = Environment.Version.ToString() };
var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "report.html"));
File.WriteAllText("ritsu.html", template.Replace("/*DATA*/", JsonSerializer.Serialize(data)));
Console.WriteLine(Path.GetFullPath("ritsu.html"));

async Task<Result> Measure(Func<CSharpCompilation> create, ImmutableArray<DiagnosticAnalyzer> group, string ids)
{
    var times = new List<double>();
    var bytes = new List<long>();
    int? count = null;
    for (int i = -3; i < 11; i++)
    {
        var target = create();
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

// The time each group adds to an analyzer that does nothing. The differences are a few milliseconds, so this runs
// on one thread and compares every run with the baseline of its own round, which cancels slow drift of the machine.
async Task<(double Baseline, double[] Own)> MeasureOwn(Func<CSharpCompilation> create, ImmutableArray<DiagnosticAnalyzer>[] groups)
{
    var noRule = ImmutableArray.Create<DiagnosticAnalyzer>(new NoRuleAnalyzer());
    var options = new CompilationWithAnalyzersOptions(new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty),
        onAnalyzerException: null, concurrentAnalysis: false, logAnalyzerExecutionTime: false);
    var baselines = new List<double>();
    var own = groups.Select(_ => new List<double>()).ToArray();
    for (int round = -2; round < 11; round++)
    {
        var baseline = await Run(noRule);
        if (round >= 0) baselines.Add(baseline);
        for (int i = 0; i < groups.Length; i++)
        {
            var ms = await Run(noRule.AddRange(groups[i]));
            if (round >= 0) own[i].Add(ms - baseline);
        }
    }
    return (Median(baselines), own.Select(Median).ToArray());

    async Task<double> Run(ImmutableArray<DiagnosticAnalyzer> group)
    {
        var target = create();
        GC.Collect();
        var start = Stopwatch.GetTimestamp();
        await target.WithAnalyzers(group, options).GetAnalyzerDiagnosticsAsync();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    static double Median(List<double> values) => values.Order().ElementAt(values.Count / 2);
}

/// <param name="OwnMs">Time added to a run that already pays Roslyn's shared cost. Small values can be negative noise.</param>
record Result(string Ids, string Name, long Bytes, double Ms, int Count, double OwnMs = 0);

/// <summary>Reports nothing. Makes Roslyn do the shared work that any analyzer using operations causes.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable RS1036, RS2008 // not a shipped analyzer
sealed class NoRuleAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule =
        new("BASELINE", "None", "None", "None", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(_ => { },
            OperationKind.Invocation, OperationKind.Literal, OperationKind.Binary, OperationKind.ObjectCreation);
    }
}
