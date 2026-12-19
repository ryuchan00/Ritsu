# Ritsu (律)

English | [日本語](README.ja.md)

Ritsu is a set of custom Roslyn analyzers for C#, distributed as the NuGet package `Ritsu.Analyzers`.
"Ritsu" (律) is Japanese for "rule" or "discipline". It enforces team conventions on code
written by people and AI alike, so that the rules hold without relying on review.

The first rule set finds hardcoded times, and times that belong in master data but are embedded in code.

## Rules

| ID | What it finds | Examples |
|---|---|---|
| TIME001 | A date/time type built from constants | `new DateTime(2022, 2, 2)`, `static readonly DateTime X = new(2025, 1, 1)`, `new TimeOnly(OpenHour, 0)`, `DateTimeOffset.FromUnixTimeSeconds(1735657200)` |
| TIME002 | The hour, minute or day of week of a time compared with a constant | `now.Hour >= 10`, `now.TimeOfDay < new TimeSpan(18, 0, 0)`, `now.DayOfWeek == DayOfWeek.Sunday`, `now.Hour is >= 10 and < 18`, `switch (now.Hour)` |
| TIME003 | A string literal shaped like a date or time | `const string X = "18:00"`, `"2025/1/1"`, `"2025-01-01T10:00:00+09:00"`, `"2025年1月1日"`, `"18時30分"` |
| TIME004 | A time of day built by adding constants to midnight | `DateTime.Today.AddHours(18)`, `now.Date.Add(TimeSpan.FromHours(9))`, `DateTime.Today + new TimeSpan(18, 0, 0)` |

Not reported, on purpose, to avoid false positives:

- Durations such as `TimeSpan.FromSeconds(30)` (timeouts, retry intervals)
- Offsets from the current time such as `DateTime.Now.AddHours(1)`
- Format strings such as `now.ToString("yyyy/MM/dd HH:mm")`
- Strings that are not a time as a whole: `"16:9"`, `"25:00"`, `"localhost:8080"`, `"Opens at 18:00"`

## Installation

```xml
<!-- For example in Directory.Build.props, to cover every project -->
<ItemGroup>
  <PackageReference Include="Ritsu.Analyzers" Version="0.1.0" PrivateAssets="all" />
</ItemGroup>
```

Set the severity of each rule in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.TIME001.severity = error
dotnet_diagnostic.TIME003.severity = warning

# Allow constant times in tests and seed data
[{tests/**.cs,**/Seed/**.cs}]
dotnet_diagnostic.TIME001.severity = none
dotnet_diagnostic.TIME003.severity = none
```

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

```bash
dotnet test                         # run the rule tests
dotnet build samples/SampleApp      # see the warnings in a real build
dotnet pack src/Ritsu.Analyzers -c Release -o ./nupkg
```

## Adding a rule

1. Add the ID to `DiagnosticIds.cs` (for example `TIME005`).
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
| Direct use of `DateTime.Now` | `DateTime.Now` | Require `TimeProvider` for testability |

## License

[MIT](LICENSE)
