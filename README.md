# Ritsu (律)

English | [日本語](README.ja.md)

[![NuGet](https://img.shields.io/nuget/v/Ritsu.Analyzers.svg)](https://www.nuget.org/packages/Ritsu.Analyzers)
[![NuGet downloads](https://img.shields.io/nuget/dt/Ritsu.Analyzers.svg)](https://www.nuget.org/packages/Ritsu.Analyzers)
[![CI](https://github.com/ryuchan00/Ritsu/actions/workflows/ci.yml/badge.svg)](https://github.com/ryuchan00/Ritsu/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Article (in Japanese): [AI がやりがちな書き方を警告する C# の Roslyn Analyzer を作った](https://leokun0210.hatenablog.com/entry/2026/12/23/AI_%E3%81%8C%E3%82%84%E3%82%8A%E3%81%8C%E3%81%A1%E3%81%AA%E6%9B%B8%E3%81%8D%E6%96%B9%E3%82%92%E8%AD%A6%E5%91%8A%E3%81%99%E3%82%8B_C%23_%E3%81%AE_Roslyn_Analyzer_%E3%82%92%E4%BD%9C%E3%81%A3%E3%81%9F)

Ritsu is a C# linter for **Unity clients and .NET game servers**. Its Roslyn analyzers flag problems at build time and suggest fixes in English or Japanese.

| Where | Example | Diagnostic |
|---|---|---|
| Unity client | Calling `GameObject.Find("Player")` every frame in `Update()` | UNITY004 |
| Game server | Hardcoding the daily reset hour in `now.Hour == 5` | TIME002 |
| Shared game logic | Comparing `item.ItemId == 1001` instead of reading the ID from game data | HC001 |

Ritsu also works in general C# projects. When reviewing AI-assisted changes, it can flag unfinished implementations, swallowed exceptions and tests that cannot fail.

[Unity setup](#using-it-in-unity) · [.NET package](https://www.nuget.org/packages/Ritsu.Analyzers/) · [Rule list](#rules)

## Try Ritsu

Create a disposable console project and install [Ritsu.Analyzers](https://www.nuget.org/packages/Ritsu.Analyzers/).

```sh
dotnet new console -n TryRitsu
cd TryRitsu
dotnet add package Ritsu.Analyzers --version 0.10.0
```

Replace the contents of the new `Program.cs` with the following code, then run `dotnet build`. The build succeeds with **HC001** on the hardcoded item ID. On an existing project, start by [checking only changed lines](#using-it-in-ci).

```csharp
int itemId = 42;
System.Console.WriteLine(itemId == 1001);
```

## Rule sets

- **AI**: habits of AI-written code that existing analyzers let through, such as placeholder comments,
  stubs, and warnings or exceptions silenced to make the build pass.
- **TEST**: tests that cannot fail.
- **ASYNC**: cancellation that is lost or treated as success.
- **DB**: database access patterns, such as queries inside loops (N+1).
- **LINQ**: LINQ calls that fail without context.
- **HC / API / CFG**: values and APIs that belong in one designated place (configuration, master data, the project's wrapper).
- **TIME**: hardcoded times, times that belong in master data, and code or tests that read the system clock.
- **PERF**: avoidable work, such as needless copies and log messages built in builds that remove the log call.
- **UNITY**: Unity-specific pitfalls.
- **DOC**: comments that are hard to read, such as escaped angle brackets and very long blocks.
- **STYLE**: the order of members.

The idea is "conventions over prompts": instead of asking an AI assistant to follow the team's rules
in a prompt, let the build tell it. The messages say what to do instead, so an assistant that reads
the build output can fix the code by itself.

## Rules

| ID | What it finds | Examples |
|---|---|---|
| AI001 | A comment that stands in for omitted code | `// ... existing code ...`, `// Add your logic here`, `// TODO: implement` |
| AI002 | A comment that excuses a shortcut | `// In a real application, ...`, `// For simplicity, ...` |
| AI003 | A stub left in place | `throw new NotImplementedException()` |
| AI004 | `#pragma warning disable` without a reason | `#pragma warning disable CS8618` with no comment on the same line or the line above |
| AI005 | `[SuppressMessage]` without a Justification | `[SuppressMessage("Usage", "CA2201")]`, `Justification = "<Pending>"` |
| AI006 | The null-forgiving operator on a value | `user!.Name`, `Find(id)!` (`= null!`, `= default!`, and test projects, helpers and fakes included, are allowed) |
| AI007 | A catch block that swallows the exception | `catch { }`, `catch (Exception) { return null; }`, `catch { continue; }` |
| AI008 | The result of a `Try*` method is ignored | `dict.TryGetValue(k, out var v);`, `int.TryParse(s, out var n);`, `_ = q.TryDequeue(out var x);` |
| AI009 | A general exception type is thrown | `throw new Exception(...)`, `ApplicationException`, `SystemException` |
| AI010 | A task thrown away with `_ =` to silence CS4014 | `_ = SendAsync();`, `_ = Task.Run(...)` |
| AI011 | `#nullable disable` without a reason | `#nullable disable` (EF Core migrations are skipped) |
| TEST001 | A test that cannot fail | no assertion, `Assert.True(true)`, `Assert.Equal(1, 1)`, only `Assert.NotNull(result)` (Shouldly's `Should.Throw` / `NotThrow` count as assertions) |
| TEST002 | A test disabled without a link to the issue that tracks it | `[Fact(Skip = "flaky")]`, `[Ignore("later")]` (a reason with `#123`, `ABC-123` or a URL is accepted) |
| TEST003 | A test that waits for a fixed time | `Thread.Sleep(500)`, `await Task.Delay(1000)` in a test |
| ASYNC001 | Cancellation treated as normal completion | `if (ct.IsCancellationRequested) return;`, `catch (OperationCanceledException) { return; }`, UniTask `SuppressCancellationThrow()` |
| ASYNC002 | An async method that cannot be cancelled | `async Task SaveAsync(Order o)` with no `CancellationToken` parameter and no token used inside |
| ASYNC003 | A token is available but not passed on | `CancellationToken.None` or `default` passed, or an optional token left out, inside a method that has a `CancellationToken` |
| ASYNC004 | An async lambda that runs as `async void` | `items.ForEach(async x => await SaveAsync(x))`, `Parallel.ForEach(items, async x => ...)`, `new Timer(async _ => ...)`, `Action a = async () => ...` (`+=` to an event or a delegate-typed field or property such as `EditorApplication.delayCall` is skipped; with UniTask, UNITY003 reports it) |
| ASYNC005 | An `async void` method that is not an event handler | `async void SaveAsync()`, `static async void Run()` (skipped: methods subscribed with `+=` in the same type to an event or a delegate-typed field or property such as `EditorApplication.delayCall` (a subscription from another type is not seen), `(object sender, EventArgs e)` handlers, overrides, interface implementations, partial method implementations, `MonoBehaviour` methods, Unity messages such as `OnEnable` on `ScriptableObject` subclasses (`EditorWindow`, `Editor`) and `OnWizardCreate` on `ScriptableWizard` subclasses; with UniTask, UNITY003 reports it) |
| DB001 | A database call inside a loop (N+1) | `foreach (...) db.Users.First(...)`, `ids.Select(id => db.Users.Find(id))`, `SaveChanges` in a loop, ADO.NET `Execute*`, Dapper `Query*` |
| LINQ001 | `First`/`Single`/`Last` that fail with "Sequence contains no elements" | `items.First(x => x.Id == id)`, `db.Users.SingleAsync(...)` (use `FirstOrDefault() ?? throw ...`) |
| API001 | Random numbers outside the project's random class | `new Random()`, `Random.Shared`, `UnityEngine.Random.Range(...)` |
| API002 | `Guid.NewGuid()` outside the project's ID generator | `Guid.NewGuid()`, `Guid.CreateVersion7()` |
| CFG001 | Environment variables read outside configuration classes | `Environment.GetEnvironmentVariable("API_KEY")` |
| HC001 | A master data ID compared with a number | `item.ItemId == 1001`, `RoleId != AdminRoleId` (a const), `case 10:` on `StageId`, `QuestId is 5 or 6` |
| HC002 | A URL written in code | `"https://api.example.com"`, `new Uri("wss://...")` (XML/schema namespaces and test code are skipped) |
| TIME001 | A date/time type built from constants | `new DateTime(2022, 2, 2)`, `static readonly DateTime X = new(2025, 1, 1)`, `new TimeOnly(OpenHour, 0)`, `DateTimeOffset.FromUnixTimeSeconds(1735657200)` |
| TIME002 | The hour, minute or day of week of a time compared with a constant | `now.Hour >= 10`, `now.TimeOfDay < new TimeSpan(18, 0, 0)`, `now.DayOfWeek == DayOfWeek.Sunday`, `now.Hour is >= 10 and < 18`, `switch (now.Hour)` |
| TIME003 | A string literal shaped like a date or time | `const string X = "18:00"`, `"2025/1/1"`, `"2025-01-01T10:00:00-05:00"` |
| TIME004 | A time of day built by adding constants to midnight | `DateTime.Today.AddHours(18)`, `now.Date.Add(TimeSpan.FromHours(9))`, `DateTime.Today + new TimeSpan(18, 0, 0)` |
| TIME005 | The system clock read directly in production code (use `TimeProvider`) | `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.UtcNow` |
| TIME006 | A test that depends on the current time (use `FakeTimeProvider`) | `DateTime.Now` or `TimeProvider.System` in a test project or a `[Fact]`/`[Test]`/`[TestMethod]` |
| TIME007 | A time unit converted by hand | `AutoRecoveryMinutes * 60`, `timeoutSec * 1000`, `elapsedMs / 1000` (use `TimeSpan.FromMinutes(x).TotalSeconds`) |
| TIME008 | A date format written where it is used | `now.ToString("yyyy-MM-dd")`, `ParseExact(s, "yyyy/MM/dd HH:mm", ...)`, `$"{now:yyyy-MM-dd}"` (a `const` or `static readonly` field that defines it once is allowed) |
| TIME009 | A DateTime whose Kind is left unspecified | `new DateTime(y, m, d)`, `DateTime.Parse(s)` without `DateTimeStyles`, `SpecifyKind(v, DateTimeKind.Unspecified)` |
| TIME010 | A hardcoded time zone or offset | `FindSystemTimeZoneById("Eastern Standard Time")`, `new DateTimeOffset(d, TimeSpan.FromHours(-5))`, `ToOffset(...)`, `DateTime.UtcNow.AddHours(-5)` (only for the hours in `ritsu.time010.utc_offsets`) |
| TIME011 | A well-known duration written as a plain number | `elapsed > 86400`, `3600`, `36000`, `60 * 60 * 1000` (a `const` definition is allowed) |
| PERF001 | An argument of a `[Conditional]` method built in a local before the call | `var msg = $"..."; GameLog.Warning(msg);` where `Warning` is `[Conditional("DEVELOPMENT_BUILD")]` |
| PERF002 | A string copied to a character array just for iteration | `foreach (var c in text.ToCharArray())` → `foreach (var c in text)` |
| UNITY001 | A `UnityEngine.Object` checked with a form that skips Unity's `==` | `obj is null`, `obj is not null`, `obj?.M()`, `obj ?? x`, `obj ??= x` |
| UNITY002 | `UnityEngine.Debug.Log*` outside the project's log wrapper | `Debug.Log(...)`, `Debug.LogWarning(...)` |
| UNITY003 | `async void` in a project that references UniTask | `async void Start()`, `AddListener(async () => ...)` (use `UniTask` / `UniTaskVoid` + `Forget()`) |
| UNITY004 | A lookup that runs every frame in `Update`, `LateUpdate`, `FixedUpdate` or `OnGUI` | `GetComponent<Rigidbody>()` on this object, `GameObject.Find("Player")`, `FindObjectOfType<T>()`, `Camera.main` (look it up in `Awake`/`Start` and keep it in a field) |
| DOC001 | `&lt;` or `&gt;` in a comment | `/// Returns a List&lt;T&gt;.` (use `<see cref="List{T}"/>`), `/// x =&gt; x.Name` (`>` needs no escaping), `// a &lt; b` |
| DOC002 | A comment block longer than the limit (10 lines by default) | consecutive `//` lines, a `/* */` comment or an XML doc comment; a header on the first line of the file is skipped |
| STYLE001 | Members out of order: constants, then fields, then everything else | a `const` after a field, a field after a method |

One rule is for code bases with Japanese text. It looks for kana and Chinese characters, so it also reports Chinese text.
It reports nothing in code without these characters:

| ID | What it finds | Examples |
|---|---|---|
| HC003 | Japanese display text written in code | any string with kana or Chinese characters (log calls, attribute arguments and allowed types are skipped) |

DB001 knows EF Core (any `IQueryable` that is run: `ToList`, `First`, `Any`, `Find`, ... and `SaveChanges`),
ADO.NET commands and Dapper. A loop is the body or condition of `for`/`foreach`/`while`/`do`, or a lambda passed to
LINQ to Objects, `List.ForEach` or `Parallel.ForEach`. A query inside an `IQueryable` lambda is not reported,
because it is translated into the same SQL query.

Rules for "one designated place" take the allowed types from `.editorconfig` (full or simple type names,
comma separated; nested types are included):

```ini
[*.cs]
ritsu.api001.allowed_types = MyGame.GameRandom
ritsu.api002.allowed_types = MyApp.IdGenerator
ritsu.cfg001.allowed_types = MyApp.AppSettings    # default: *Settings, *Options, *Config, *Configuration, Program
ritsu.hc002.allowed_types = MyApp.Endpoints
ritsu.hc003.allowed_types = MyGame.Texts
ritsu.unity002.allowed_types = MyGame.GameLog
```

Other options:

```ini
ritsu.time010.utc_offsets = -5, -8           # hours that mean a time zone in UtcNow.AddHours(n) (default: 9, -9)
ritsu.hc001.excluded_names = LegacyId        # more names that are not master IDs (StatusCode, ExitCode, ... are built in)
ritsu.test001.assertion_methods = CheckSnapshot   # assertion helpers whose names do not start with Assert/Verify/Should/Expect
ritsu.test002.reason_pattern = TICKET:\d+          # regex a skip reason must match (default: #123, ABC-123 or a URL)
```

Set `ritsu.time010.utc_offsets` to the UTC offsets your team works with. By default TIME010 reports
`UtcNow.AddHours(n)` only for 9 and -9 (Japan), because other values often mean "n hours later" instead of a
time zone. Your list replaces the default. The option does not affect fixed offsets in `DateTimeOffset` or time zone IDs: these are reported for any zone.

Set the DOC002 limit in `.editorconfig`:

```ini
[*.cs]
ritsu.doc002.max_lines = 20
```

TIME005 allows `TimeProvider.System` (that is how the real clock is registered). Test code is a project that
references xUnit, NUnit, MSTest or TUnit, or a method or class with a test attribute; there TIME006 applies instead.

TIME rules do not report these, on purpose, to avoid false positives:

- Durations such as `TimeSpan.FromSeconds(30)` (timeouts, retry intervals)
- Offsets from the current time such as `DateTime.Now.AddHours(1)`
- Format strings such as `now.ToString("yyyy/MM/dd HH:mm")` (TIME008 reports these instead)
- Strings that are not a time as a whole: `"16:9"`, `"25:00"`, `"localhost:8080"`, `"Opens at 18:00"`

To ignore an exception on purpose (AI007), suppress the warning with a reason:
`#pragma warning disable AI007 // cleanup is best effort`. AI004 accepts it because the reason is written.

### Built-in rules to turn on as well

Some conventions are already covered by the .NET analyzers, so Ritsu does not duplicate them.
They are off or only suggestions by default; turn them on next to Ritsu:

```ini
[*.cs]
dotnet_diagnostic.CA2201.severity = warning   # reserved exception types beyond AI009 (NullReferenceException, ...)
dotnet_diagnostic.CA1031.severity = warning   # do not catch general exceptions
dotnet_diagnostic.CA2016.severity = warning   # forward the CancellationToken parameter
```

## Installation

```xml
<!-- For example in Directory.Build.props, to cover every project -->
<ItemGroup>
  <PackageReference Include="Ritsu.Analyzers" Version="0.10.0" PrivateAssets="all" />
</ItemGroup>
```

Set the severity of each rule in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.TIME001.severity = error
dotnet_diagnostic.TIME003.severity = warning
dotnet_diagnostic.AI006.severity = suggestion

# Allow constant times in tests and seed data
[{tests/**.cs,**/Seed/**.cs}]
dotnet_diagnostic.TIME001.severity = none
dotnet_diagnostic.TIME003.severity = none
```

## Using it in CI

Adding Ritsu to existing code produces many warnings at first. In CI it can be adopted in two stages.

### Stage 1: check only the lines a pull request changed

Fail a pull request only for warnings on the lines it changed, without fixing every old warning first.
The analyzers cannot see Git, so `diff-action/` filters the build output with `git diff <base>...HEAD`.

```yaml
# .github/workflows/ritsu.yml
name: Ritsu
on: pull_request

jobs:
  ritsu:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0            # git diff needs the base branch
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 8.0.x
      - uses: ryuchan00/Ritsu/diff-action@v0.10.0
        with:
          build-command: dotnet build MyApp.sln --no-incremental
```

Warnings on changed lines become annotations on the pull request, and the step fails when there are any.

To start without failing, set `fail-on: error`. Warnings are then only annotated, and only the rules
set to error in `.editorconfig` stop the pull request. A rule set to error also fails the build itself, so an
old error on an unchanged line stops it too. Set a rule to error only after its old hits are fixed.

```yaml
      - uses: ryuchan00/Ritsu/diff-action@v0.10.0
        with:
          build-command: dotnet build MyApp.sln --no-incremental
          fail-on: error
```

When the build fails, the changed lines are still checked, the build errors are annotated, and the step then fails.
Projects that depend on the failed one are not built, so their diagnostics appear only after the error is fixed.

`actions/setup-dotnet` annotates every compiler warning, which would bury the ones on changed lines.
The action turns that off, also for the later steps of the job. The warnings remain in the build log.

Inputs:

| Input | Default | Meaning |
|---|---|---|
| `base` | the pull request's base branch | what to compare with |
| `build-command` | `dotnet build --no-incremental` | command that builds the code with the analyzers |
| `prefixes` | all Ritsu prefixes | diagnostic ID prefixes to check, comma separated; `*` for every warning |
| `fail-on` | `warning` | minimum severity that fails the step (`warning` or `error`). It does not change what is annotated |
| `annotate` | `warning` | minimum severity to annotate (`warning` or `error`). The log lists every match either way |
| `fail` | `true` | `false` never fails on diagnostics. A failing build still fails the job |

Outside GitHub Actions, run the script directly (add `--fail-on error` to fail on errors only):

```bash
dotnet build --no-incremental 2>&1 | tee build.log
python3 diff-action/ritsu_diff.py --base origin/main --log build.log
```

### Stage 2: fail the whole build for rules already cleaned up

Once the existing warnings of a rule are fixed, fail the whole build for it, changed lines or not.
Listing IDs after `-warnaserror` turns only those rules into errors.

```yaml
      - name: Build
        run: dotnet build MyApp.sln --no-incremental -warnaserror:AI007,AI010,TEST002
```

Both stages can run in the same workflow: stage 2 for the rules the whole code base already follows,
stage 1 for new code under the rules that still have old warnings.

## Using it in Unity

Unity does not restore NuGet packages, so add the analyzer DLL to the project by hand:

1. Download `Ritsu.Analyzers.<version>.nupkg` from the [releases](https://github.com/ryuchan00/Ritsu/releases)
   (a .nupkg is a zip file) and take `analyzers/dotnet/cs/Ritsu.Analyzers.dll`
   (and `ja/Ritsu.Analyzers.resources.dll` for Japanese messages).
2. Put it under `Assets/` (for example `Assets/Analyzers/`), outside folders that have an assembly definition
   if it should apply to the whole project.
3. In the DLL's import settings, turn off every platform (Any Platform, Editor and Standalone).
4. Give the DLL the asset label `RoslynAnalyzer` (exact, case sensitive).

Ritsu is built against Microsoft.CodeAnalysis 3.8, the version older Unity versions require
([Unity manual](https://docs.unity3d.com/2021.2/Documentation/Manual/roslyn-analyzers.html)); newer Unity
versions accept it as well. Put the `.editorconfig` options in the project root as usual.

## Message language

Diagnostic messages are available in English and Japanese. They follow the UI culture of the IDE
or the build (`VSLANG`, `DOTNET_CLI_UI_LANGUAGE`, and so on), and fall back to English.
The texts are in `src/Ritsu.Analyzers/Resources.resx` (English) and `Resources.ja.resx` (Japanese).

```bash
DOTNET_CLI_UI_LANGUAGE=ja dotnet build   # see the Japanese messages
```

## Repository layout

```
src/Ritsu.Analyzers/           the analyzers (netstandard2.0)
  DiagnosticIds.cs             all diagnostic IDs
  Resources.resx / .ja.resx    diagnostic texts (English / Japanese)
  TimeSymbols.cs               type symbols and checks shared by the TIME rules
  Rules/                       one class per rule
  AnalyzerReleases.*.md        release tracking for the rules
tests/Ritsu.Analyzers.Tests/   xUnit + Microsoft.CodeAnalysis.Testing
samples/SampleApp/             a small app that shows the warnings in a real build
```

## Development

See [benchmark and OSS quality checks](benchmarks/README.md) for the CI comparison and downloadable reports.

Run `DOTNET_TieredCompilation=0 dotnet run -c Release --project benchmarks/AllRules` from the repository root. Open `ritsu.html` to rank analyzers by allocated bytes or elapsed time. Raw medians are in `ritsu.csv`. Each analyzer runs alone against Ritsu source files, including shared Roslyn costs. The ALL row measures all analyzers together.

```bash
dotnet test                         # run the rule tests
dotnet build samples/SampleApp      # see the warnings in a real build
dotnet pack src/Ritsu.Analyzers -c Release -o ./nupkg
```

## Adding a rule

1. Add the ID to `DiagnosticIds.cs` (for example `TIME005` or `AI008`).
2. Add an analyzer class under `src/Ritsu.Analyzers/Rules/`, and add its texts to both `Resources.resx` and `Resources.ja.resx`.
3. Add a line to `AnalyzerReleases.Unshipped.md` (the build warns with RS2000 if you forget).
4. Write tests under `tests/` for code that must be reported and code that must not.
   Code wrapped in `{|TIME005:...|}` must get the diagnostic, and nothing else may.
5. Update the rule table in both READMEs.
6. On release, bump `Version` and move the Unshipped entries to Shipped.

## Releasing

Pushing a tag such as `v0.1.0` makes GitHub Actions (`.github/workflows/release.yml`) test, pack
and publish the package to nuget.org. No API key is stored: nuget.org Trusted Publishing issues
a short-lived key for each run.

```bash
# after bumping <Version> in Ritsu.Analyzers.csproj and committing
git tag v0.1.0
git push origin v0.1.0
```

This needs a Trusted Publishing policy on nuget.org that allows `release.yml` in `ryuchan00/Ritsu`,
and the repository secret `NUGET_USER` set to the nuget.org user name.

## Rule ideas

| Idea | Example | Note |
|---|---|---|
| Constants assigned to master data properties | `campaign.StartAt = <constant>` | Report assignments to properties marked `[MasterData]` |
| Times inside attributes | `[Schedule("0 18 * * *")]`, `[Range(typeof(DateTime), "2025/1/1", ...)]` | Needs cron expression parsing |
| Integers that look like Unix times | `1735657200` | Noisy; narrow by digit count and range |
| Day and month compared with constants | `now.Day == 1`, `now.Month is 12` | Consider adding Day / Month to TIME002 |
| Tests weakened to pass | tests with no assertion, `Assert.True(true)`, `[Fact(Skip = ...)]` | AI series |
| Special cases for specific inputs | `if (id == 12345) return ...;` | AI series; often added to make a test pass |
| Hardcoded URLs, paths and environment names | `"https://api.example.com"`, `@"C:\data"`, `env == "Production"` | Belong in configuration |
| Business numbers and role strings | `price * 1.1m`, `role == "admin"` | Belong in master data |
| Project-specific conventions | a `ritsu.json` that lists banned APIs or types whose values come from master data | Read through AdditionalFiles |

## License

[MIT](LICENSE)
