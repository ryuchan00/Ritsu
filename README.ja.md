# Ritsu（律）

[English](README.md) | 日本語

[![NuGet](https://img.shields.io/nuget/v/Ritsu.Analyzers.svg)](https://www.nuget.org/packages/Ritsu.Analyzers)
[![NuGet downloads](https://img.shields.io/nuget/dt/Ritsu.Analyzers.svg)](https://www.nuget.org/packages/Ritsu.Analyzers)
[![CI](https://github.com/ryuchan00/Ritsu/actions/workflows/ci.yml/badge.svg)](https://github.com/ryuchan00/Ritsu/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

解説記事: [AI がやりがちな書き方を警告する C# の Roslyn Analyzer を作った](https://leokun0210.hatenablog.com/entry/2026/12/23/AI_%E3%81%8C%E3%82%84%E3%82%8A%E3%81%8C%E3%81%A1%E3%81%AA%E6%9B%B8%E3%81%8D%E6%96%B9%E3%82%92%E8%AD%A6%E5%91%8A%E3%81%99%E3%82%8B_C%23_%E3%81%AE_Roslyn_Analyzer_%E3%82%92%E4%BD%9C%E3%81%A3%E3%81%9F)

Ritsu（律）は **Unity クライアントと .NET ゲームサーバー** の開発向けに作った C# のリンターです。Roslyn アナライザーがビルド時に問題を検出し、日本語または英語で修正方法を示します。

| 場所 | 検出例 | 診断 ID |
|---|---|---|
| Unity クライアント | `Update()` で毎フレーム `GameObject.Find("Player")` を呼ぶ | UNITY004 |
| ゲームサーバー | デイリー更新の時刻を `now.Hour == 5` と直書きする | TIME002 |
| 共通ロジック | マスターデータを参照せず `item.ItemId == 1001` と比較する | HC001 |

一般の C# プロジェクトでも使えます。AI が生成したコードのレビューでは、仮実装の放置、例外の握りつぶし、失敗しないテストなどを検出できます。

[Unity への導入](#unity-で使う) · [.NET 向けパッケージ](https://www.nuget.org/packages/Ritsu.Analyzers/) · [ルール一覧](#ルール一覧)

## まず試す

新しいコンソールプロジェクトで [Ritsu.Analyzers](https://www.nuget.org/packages/Ritsu.Analyzers/) を試せます。

```sh
dotnet new console -n TryRitsu
cd TryRitsu
dotnet add package Ritsu.Analyzers --version 0.10.0
```

作成した `Program.cs` の中身を次のコードに置き換えて `dotnet build` を実行します。ビルドは成功し、アイテム ID の直書きに **HC001** が出ます。既存プロジェクトでは [PR で変更した行だけを検査](#ci-で使う) できます。

```csharp
int itemId = 42;
System.Console.WriteLine(itemId == 1001);
```

## ルール群

- **TIME**: 時刻のハードコード、マスタデータで持つべき時刻、システム時計を直接読むコードやテスト
- **DB**: データベースアクセスのパターン（ループの中のクエリ、いわゆる N+1）
- **DOC**: 読みにくいコメント（エスケープされた山かっこ、長すぎるコメント）
- **ASYNC**: 失われたり成功扱いされたりするキャンセル
- **UNITY**: Unity 固有の落とし穴
- **PERF**: 省ける処理（不要なコピー、ログ呼び出しが消えるビルドにも残るメッセージの組み立て）
- **HC / API / CFG**: 決めた 1 か所（設定、マスタデータ、プロジェクトのラッパー）に置くべき値や API
- **LINQ**: 手がかりなしに失敗する LINQ の呼び出し
- **STYLE**: メンバーの順序
- **TEST**: 失敗しないテスト
- **AI**: 既存の linter が見逃す、AI が書いたコードのクセ（省略の目印コメント、仮実装、ビルドを通すための警告や例外の握りつぶし）

考え方は「プロンプトより規約」である。チームの規約をプロンプトで AI に頼むのではなく、ビルドが AI に伝える。
メッセージには代わりに何をすべきかを書いてあるので、ビルド出力を読んだ AI がそのまま直せる。

## ルール一覧

| ID | 内容 | 検出例 |
|---|---|---|
| TIME001 | 時刻型を定数で生成している | `new DateTime(2022, 2, 2)`、`static readonly DateTime X = new(2025, 1, 1)`、`new TimeOnly(OpenHour, 0)`、`DateTimeOffset.FromUnixTimeSeconds(1735657200)` |
| TIME002 | 現在時刻の時・分・曜日などを定数と比較している | `now.Hour >= 10`、`now.TimeOfDay < new TimeSpan(18, 0, 0)`、`now.DayOfWeek == DayOfWeek.Sunday`、`now.Hour is >= 10 and < 18`、`switch (now.Hour)` |
| TIME003 | 時刻・日付の形をした文字列リテラル | `const string X = "18:00"`、`"2025/1/1"`、`"2025-01-01T10:00:00+09:00"`、`"2025年1月1日"`、`"18時30分"` |
| TIME004 | 「その日の◯時」を定数で組み立てている | `DateTime.Today.AddHours(18)`、`now.Date.Add(TimeSpan.FromHours(9))`、`DateTime.Today + new TimeSpan(18, 0, 0)` |
| TIME005 | 本体コードでシステム時計を直接読んでいる（`TimeProvider` を使う） | `DateTime.Now`、`DateTime.UtcNow`、`DateTime.Today`、`DateTimeOffset.UtcNow` |
| TIME006 | テストが現在時刻に依存している（`FakeTimeProvider` を使う） | テストプロジェクトや `[Fact]`/`[Test]`/`[TestMethod]` の中の `DateTime.Now`、`TimeProvider.System` |
| TIME007 | 時間の単位を手で換算している | `AutoRecoveryMinutes * 60`、`timeoutSec * 1000`、`elapsedMs / 1000`（`TimeSpan.FromMinutes(x).TotalSeconds` を使う） |
| TIME008 | 日付の書式を使う場所に直書きしている | `now.ToString("yyyy-MM-dd")`、`ParseExact(s, "yyyy/MM/dd HH:mm", ...)`、`$"{now:yyyy-MM-dd}"`（1 か所で定義する `const` や `static readonly` フィールドは許可） |
| TIME009 | Kind を指定していない DateTime | `new DateTime(y, m, d)`、`DateTimeStyles` なしの `DateTime.Parse(s)`、`SpecifyKind(v, DateTimeKind.Unspecified)` |
| TIME010 | タイムゾーンや時差の直書き | `FindSystemTimeZoneById("Tokyo Standard Time")`、`new DateTimeOffset(d, TimeSpan.FromHours(9))`、`ToOffset(...)`、`DateTime.UtcNow.AddHours(9)` |
| TIME011 | 時間の長さをただの数値で書いている | `elapsed > 86400`、`3600`、`36000`、`60 * 60 * 1000`（`const` での定義は許可） |
| HC001 | マスタの ID を数値と比較している | `item.ItemId == 1001`、`RoleId != AdminRoleId`（const）、`StageId` の `case 10:`、`QuestId is 5 or 6` |
| HC002 | URL をコードに書いている | `"https://api.example.com"`、`new Uri("wss://...")`（XML やスキーマの名前空間、テストコードは対象外） |
| API001 | プロジェクトの乱数クラスの外で乱数を作っている | `new Random()`、`Random.Shared`、`UnityEngine.Random.Range(...)` |
| API002 | プロジェクトの ID 生成クラスの外で `Guid.NewGuid()` を呼んでいる | `Guid.NewGuid()`、`Guid.CreateVersion7()` |
| CFG001 | 設定クラスの外で環境変数を読んでいる | `Environment.GetEnvironmentVariable("API_KEY")` |
| UNITY002 | プロジェクトのログラッパーの外で `UnityEngine.Debug.Log*` を呼んでいる | `Debug.Log(...)`、`Debug.LogWarning(...)` |
| HC003 | 日本語の表示用テキストをコードに書いている | `label.text = "ゲームオーバー"`、`$"{n}個獲得"`（ログの呼び出し、属性の引数、許可した型は対象外） |
| UNITY003 | UniTask を参照するプロジェクトでの `async void` | `async void Start()`、`AddListener(async () => ...)`（`UniTask` か `UniTaskVoid` と `Forget()` を使う） |
| UNITY004 | `Update`、`LateUpdate`、`FixedUpdate`、`OnGUI` の中で毎フレーム検索している | 自分のオブジェクトへの `GetComponent<Rigidbody>()`、`GameObject.Find("Player")`、`FindObjectOfType<T>()`、`Camera.main`（`Awake` か `Start` で取得してフィールドに持つ） |
| TEST001 | 失敗しないテスト | Assert が無い、`Assert.True(true)`、`Assert.Equal(1, 1)`、`Assert.NotNull(result)` だけ（Shouldly の `Should.Throw` や `NotThrow` は Assert とみなす） |
| TEST002 | 追跡する issue を書かずにテストを無効にしている | `[Fact(Skip = "flaky")]`、`[Ignore("later")]`（理由に `#123`、`ABC-123`、URL があればよい） |
| TEST003 | テストが決まった時間だけ待っている | テストの中の `Thread.Sleep(500)`、`await Task.Delay(1000)` |
| STYLE001 | メンバーの順序が「定数 → フィールド → それ以外」になっていない | フィールドの後ろの `const`、メソッドの後ろのフィールド |
| LINQ001 | 「Sequence contains no elements」で失敗する `First`/`Single`/`Last` | `items.First(x => x.Id == id)`、`db.Users.SingleAsync(...)`（`FirstOrDefault() ?? throw ...` を使う） |
| DB001 | ループの中のデータベースアクセス（N+1） | `foreach (...) db.Users.First(...)`、`ids.Select(id => db.Users.Find(id))`、ループ内の `SaveChanges`、ADO.NET の `Execute*`、Dapper の `Query*` |
| ASYNC001 | キャンセルを正常終了として扱っている | `if (ct.IsCancellationRequested) return;`、`catch (OperationCanceledException) { return; }`、UniTask の `SuppressCancellationThrow()` |
| UNITY001 | Unity の `==` を通らない形で `UnityEngine.Object` を null チェックしている | `obj is null`、`obj is not null`、`obj?.M()`、`obj ?? x`、`obj ??= x` |
| PERF001 | `[Conditional]` メソッドの引数を呼び出し前にローカル変数で組み立てている | `Warning` が `[Conditional("DEVELOPMENT_BUILD")]` のときの `var msg = $"..."; GameLog.Warning(msg);` |
| PERF002 | foreach のためだけに文字列を文字配列にコピーしている | `foreach (var c in text.ToCharArray())` → `foreach (var c in text)` |
| DOC001 | コメント中の `&lt;` や `&gt;` | `/// Returns a List&lt;T&gt;.`（`<see cref="List{T}"/>` を使う）、`/// x =&gt; x.Name`（`>` はエスケープ不要）、`// a &lt; b` |
| DOC002 | 上限（既定 10 行）を超えるコメントのかたまり | 連続する `//` の行、`/* */`、XML ドキュメントコメント。ファイル先頭行から始まるヘッダーは対象外 |
| AI001 | 省略したコードの代わりに置かれたコメント | `// ... existing code ...`、`// Add your logic here`、`// TODO: implement`、`// 以下省略`、`// ここに処理を書く` |
| AI002 | 手抜きを認めるコメント | `// In a real application, ...`、`// For simplicity, ...`、`// 本番では〜`、`// 簡略化のため` |
| AI003 | 残された仮実装 | `throw new NotImplementedException()` |
| AI004 | 理由の無い `#pragma warning disable` | 同じ行にも直前の行にもコメントが無い `#pragma warning disable CS8618` |
| AI005 | Justification の無い `[SuppressMessage]` | `[SuppressMessage("Usage", "CA2201")]`、`Justification = "<Pending>"` |
| AI006 | 値に付けた null 免除演算子 | `user!.Name`、`Find(id)!`（`= null!`、`= default!`、テストのプロジェクト全体（ヘルパーやフェイクを含む）は除外） |
| AI007 | 例外を握りつぶす catch | `catch { }`、`catch (Exception) { return null; }`、`catch { continue; }` |
| AI009 | 汎用の例外を投げている | `throw new Exception(...)`、`ApplicationException`、`SystemException` |
| AI010 | CS4014 を消すために `_ =` で Task を捨てている | `_ = SendAsync();`、`_ = Task.Run(...)` |
| AI011 | 理由の無い `#nullable disable` | `#nullable disable`（EF Core のマイグレーションは対象外） |
| AI008 | `Try*` メソッドの結果を無視している | `dict.TryGetValue(k, out var v);`、`int.TryParse(s, out var n);`、`_ = q.TryDequeue(out var x);` |
| ASYNC002 | キャンセルできない非同期メソッド | `CancellationToken` の引数が無く、中でもトークンを使っていない `async Task SaveAsync(Order o)` |
| ASYNC003 | トークンがあるのに渡していない | `CancellationToken` を持つメソッドの中で、`CancellationToken.None` や `default` を渡す、または省略可能なトークンを省く |
| ASYNC004 | `async void` になる async ラムダ | `items.ForEach(async x => await SaveAsync(x))`、`Parallel.ForEach(items, async x => ...)`、`new Timer(async _ => ...)`、`Action a = async () => ...`（イベント、または `EditorApplication.delayCall` のようなデリゲート型のフィールドやプロパティへの `+=` は対象外。UniTask を参照していれば UNITY003 が報告する） |
| ASYNC005 | イベントハンドラー以外の `async void` メソッド | `async void SaveAsync()`、`static async void Run()`（同じ型の中で `+=` でイベント、または `EditorApplication.delayCall` のようなデリゲート型のフィールドやプロパティに登録したメソッド（別の型からの登録は見えない）、`(object sender, EventArgs e)` のハンドラー、override、インターフェイスの実装、partial メソッドの実装、`MonoBehaviour` のメソッド、`ScriptableObject` 派生型（`EditorWindow`、`Editor`）の `OnEnable` などの Unity メッセージ、`ScriptableWizard` 派生型の `OnWizardCreate` などは対象外。UniTask を参照していれば UNITY003 が報告する） |

DB001 は EF Core（実行される `IQueryable` の `ToList`、`First`、`Any`、`Find` など、および `SaveChanges`）、
ADO.NET のコマンド、Dapper を認識する。ループとみなすのは `for`/`foreach`/`while`/`do` の本体と条件式、
LINQ to Objects・`List.ForEach`・`Parallel.ForEach` に渡したラムダである。`IQueryable` のラムダ内のクエリは
同じ SQL に変換されるので報告しない。

「決めた 1 か所でだけ使う」ルールは、許可する型を `.editorconfig` で指定する（完全名か単純名をカンマ区切りで。入れ子の型も含む）。

```ini
[*.cs]
ritsu.api001.allowed_types = MyGame.GameRandom
ritsu.api002.allowed_types = MyApp.IdGenerator
ritsu.cfg001.allowed_types = MyApp.AppSettings    # 既定: *Settings、*Options、*Config、*Configuration、Program
ritsu.hc002.allowed_types = MyApp.Endpoints
ritsu.hc003.allowed_types = MyGame.Texts
ritsu.unity002.allowed_types = MyGame.GameLog
```

ほかの設定:

```ini
ritsu.time010.utc_offsets = 9, -9            # UtcNow.AddHours(n) でタイムゾーンとみなす時間（既定: 9, -9）
ritsu.hc001.excluded_names = LegacyId        # マスタ ID ではない名前を追加する（StatusCode、ExitCode などは組み込み済み）
ritsu.test001.assertion_methods = CheckSnapshot   # 名前が Assert/Verify/Should/Expect で始まらない Assert ヘルパー
ritsu.test002.reason_pattern = TICKET:\d+          # スキップの理由が満たすべき正規表現（既定: #123、ABC-123、URL）
```

DOC002 の上限は `.editorconfig` で設定する。

```ini
[*.cs]
ritsu.doc002.max_lines = 20
```

TIME005 は `TimeProvider.System` を許可する（本物の時計を登録する方法だから）。xUnit・NUnit・MSTest・TUnit を
参照するプロジェクト、またはテスト属性の付いたメソッドやクラスはテストコードとみなし、代わりに TIME006 を適用する。

TIME ルールが意図的に検出しないもの（誤検知を避けるため）:

- `TimeSpan.FromSeconds(30)` などの期間（タイムアウト・リトライ間隔）
- `DateTime.Now.AddHours(1)` などの現在時刻からの相対計算
- `now.ToString("yyyy/MM/dd HH:mm")` などの書式文字列（こちらは TIME008 が報告する）
- `"16:9"`、`"25:00"`、`"localhost:8080"`、`"開始は 18:00 です"`（文全体が時刻ではない）

意図して例外を無視する場合（AI007）は、理由付きで警告を抑制する。
`#pragma warning disable AI007 // 後片付けなので失敗してもよい` のように理由が書いてあれば、AI004 も報告しない。

### あわせて有効にする .NET 標準のルール

.NET 標準のアナライザーで足りる規約は、Ritsu では重複して作らない。既定では無効か提案止まりなので、Ritsu と一緒に有効にする。

```ini
[*.cs]
dotnet_diagnostic.CA2201.severity = warning   # AI009 以外の予約済みの例外（NullReferenceException など）
dotnet_diagnostic.CA1031.severity = warning   # 汎用の例外を catch しない
dotnet_diagnostic.CA2016.severity = warning   # CancellationToken を転送する
```

## CI で使う

既存のコードに Ritsu を入れると、最初に大量の警告が出る。
CI では、次の 2 段階で導入できる。

### 段階 1: PR で変更した行だけを判定する

古い警告をすべて直さなくても、PR で変更した行の警告だけで失敗させられる。
アナライザー自体は Git を見られないので、`diff-action/` がビルド出力を `git diff <base>...HEAD` で絞り込む。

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
          fetch-depth: 0            # git diff にベースブランチが必要
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 8.0.x
      - uses: ryuchan00/Ritsu/diff-action@v0.10.0
        with:
          build-command: dotnet build MyApp.sln --no-incremental
```

変更した行の警告は PR に注釈として付き、1 件でもあればステップが失敗する。

最初から失敗させたくなければ、`fail-on: error` を指定する。
warning は注釈を付けるだけになり、`.editorconfig` で error にしたルールだけが PR を止める。
error にしたルールはビルド自体も失敗させるので、変更していない行に残る違反でも PR が止まる。
error にするのは、既存の違反を直し終えてからにする。

```yaml
      - uses: ryuchan00/Ritsu/diff-action@v0.10.0
        with:
          build-command: dotnet build MyApp.sln --no-incremental
          fail-on: error
```

ビルドが失敗しても、変更した行を判定し、ビルドエラーに注釈を付けてから、ステップを失敗させる。
失敗したプロジェクトに依存するプロジェクトはビルドされないので、その診断はエラーを直した後に出る。

`actions/setup-dotnet` はコンパイラの警告すべてに注釈を付けるので、変更した行の注釈が埋もれてしまう。
この action はその注釈を止める。同じジョブの後続のステップでも止まったままになる。警告はビルドのログに残る。

入力は次のとおり。

| 入力 | 既定値 | 意味 |
|---|---|---|
| `base` | PR のベースブランチ | 比較の基準 |
| `build-command` | `dotnet build --no-incremental` | アナライザー付きでビルドするコマンド |
| `prefixes` | Ritsu の接頭辞すべて | 判定する ID の接頭辞（カンマ区切り）。`*` ですべての警告 |
| `fail-on` | `warning` | 失敗させる最低の重大度（`warning` か `error`）。注釈を付ける範囲は変わらない |
| `annotate` | `warning` | 注釈を付ける最低の重大度（`warning` か `error`）。どちらでも、該当した診断はすべてログに出る |
| `fail` | `true` | `false` にすると、診断では失敗させない。ビルド自体の失敗は引き続きジョブを失敗させる |

GitHub Actions 以外では、スクリプトを直接実行する。error だけで失敗させる場合は `--fail-on error` を追加する。

```bash
dotnet build --no-incremental 2>&1 | tee build.log
python3 diff-action/ritsu_diff.py --base origin/main --log build.log
```

### 段階 2: 直し終えたルールを全体で失敗させる

既存の警告を直し終えたルールは、差分に関係なくビルド全体で失敗させる。
`dotnet build` の `-warnaserror` に ID を並べると、指定したルールだけがエラーになる。

```yaml
      - name: Build
        run: dotnet build MyApp.sln --no-incremental -warnaserror:AI007,AI010,TEST002
```

段階 1 と段階 2 は、1 つのワークフローの中で併用できる。
全体で守れているルールは段階 2 で止め、まだ既存の警告が残るルールは段階 1 で新しいコードだけを止める。

## Unity で使う

Unity は NuGet パッケージを復元しないので、アナライザーの DLL を手で追加する。

1. [Releases](https://github.com/ryuchan00/Ritsu/releases) から `Ritsu.Analyzers.<version>.nupkg` を取得し（中身は zip）、
   `analyzers/dotnet/cs/Ritsu.Analyzers.dll` を取り出す。日本語のメッセージには `ja/Ritsu.Analyzers.resources.dll` も使う。
2. `Assets/` の下（例: `Assets/Analyzers/`）に置く。プロジェクト全体に効かせるなら、アセンブリ定義のあるフォルダーの外に置く。
3. DLL のインポート設定で、すべてのプラットフォーム（Any Platform、Editor、Standalone）を外す。
4. DLL にアセットラベル `RoslynAnalyzer` を付ける（大文字小文字も一致させる）。

Ritsu は、古い Unity が求める Microsoft.CodeAnalysis 3.8 でビルドしている
（[Unity マニュアル](https://docs.unity3d.com/2021.2/Documentation/Manual/roslyn-analyzers.html)）。新しい Unity でも読み込める。
`.editorconfig` の設定は、ふだんどおりプロジェクトのルートに置く。

## 診断メッセージの言語

メッセージは英語と日本語を用意している。IDE やビルドの UI 言語（`VSLANG`、`DOTNET_CLI_UI_LANGUAGE` など）が日本語なら日本語で表示される。
文言は `src/Ritsu.Analyzers/Resources.resx`（英語）と `Resources.ja.resx`（日本語）にある。

```bash
DOTNET_CLI_UI_LANGUAGE=ja dotnet build   # 日本語のメッセージで確認する
```

## 構成

```
src/Ritsu.Analyzers/        アナライザー本体（netstandard2.0）
  DiagnosticIds.cs           診断 ID の一覧
  Resources.resx / .ja.resx  診断メッセージ（英語 / 日本語）
  TimeSymbols.cs             時刻ルール共通の型シンボルと判定
  Rules/                     1 ルール 1 クラス
  AnalyzerReleases.*.md      ルールのリリース管理
tests/Ritsu.Analyzers.Tests/  xUnit + Microsoft.CodeAnalysis.Testing
samples/SampleApp/           警告が出ることを目で確認するためのサンプル
```

## 開発

CI での性能比較、実在 OSS の診断差分、成果物の読み方は [ベンチマークと品質評価](benchmarks/README.md) にまとめています。

リポジトリのルートで `DOTNET_TieredCompilation=0 dotnet run -c Release --project benchmarks/AllRules` を実行し、`ritsu.html` を開くと、割り当て量と実行時間の順位を切り替えられます。中央値は `ritsu.csv` にも出力します。Ritsu 自身のソースを対象に各アナライザーを単独で測るため、各行に Roslyn の共通処理が含まれます。ALL 行は全アナライザーを同時に実行した実測値です。

```bash
dotnet test                         # ルールのテスト
dotnet build samples/SampleApp      # サンプルで実際の警告を確認
dotnet pack src/Ritsu.Analyzers -c Release -o ./nupkg
```

## リリース

`v0.1.0` のようなタグを push すると、GitHub Actions（`.github/workflows/release.yml`）がテスト・pack を行い、nuget.org に公開する。
API キーは保存せず、nuget.org の Trusted Publishing で実行ごとに一時キーを発行する。

```bash
# Ritsu.Analyzers.csproj の <Version> を上げてコミットしてから
git tag v0.1.0
git push origin v0.1.0
```

前提: nuget.org に `ryuchan00/Ritsu` の `release.yml` を許可する Trusted Publishing ポリシーがあり、
リポジトリシークレット `NUGET_USER` に nuget.org のユーザー名が入っていること。

## ルールの追加手順

1. `DiagnosticIds.cs` に ID を追加する（例: `TIME005`、`AI008`）。
2. `src/Ritsu.Analyzers/Rules/` にアナライザーのクラスを追加し、文言を `Resources.resx` と `Resources.ja.resx` の両方に足す。
3. `AnalyzerReleases.Unshipped.md` に 1 行追記する（忘れるとビルドで RS2000 の警告が出る）。
4. `tests/` に「検出するケース」と「検出しないケース」のテストを書く。
   `{|TIME005:...|}` で囲んだ範囲に診断が出ること、囲んでいない場所に出ないことを検証する。
5. README（英語・日本語の両方）のルール一覧を更新する。
6. リリース時は `Version` を上げ、Unshipped の内容を Shipped に移す。

## 利用側での設定

```xml
<!-- Directory.Build.props などで全プロジェクトに入れる -->
<ItemGroup>
  <PackageReference Include="Ritsu.Analyzers" Version="0.10.0" PrivateAssets="all" />
</ItemGroup>
```

```ini
# .editorconfig
[*.cs]
dotnet_diagnostic.TIME001.severity = error
dotnet_diagnostic.TIME003.severity = warning

# テストやシードデータでは時刻の定数を許可する
[{tests/**.cs,**/Seed/**.cs}]
dotnet_diagnostic.TIME001.severity = none
dotnet_diagnostic.TIME003.severity = none
```

## 今後の候補ルール

| 候補 | 例 | メモ |
|---|---|---|
| マスタ項目への定数代入 | `campaign.StartAt = ...定数...` | `[MasterData]` 属性を付けたプロパティへの代入を検出 |
| 属性内の時刻 | `[Schedule("0 18 * * *")]`、`[Range(typeof(DateTime), "2025/1/1", ...)]` | cron 式の判定が必要 |
| Unix 時刻らしき整数 | `1735657200` | 誤検知が多いので桁数と範囲で絞る |
| 日数・月の定数比較 | `now.Day == 1`、`now.Month is 12` | TIME002 に Day / Month を足すかを検討 |
| 通すために弱められたテスト | アサーションの無いテスト、`Assert.True(true)`、`[Fact(Skip = ...)]` | AI 系 |
| 特定の入力だけの特別扱い | `if (id == 12345) return ...;` | AI 系。テストを通すために足されがち |
| URL・パス・環境名の直書き | `"https://api.example.com"`、`@"C:\data"`、`env == "Production"` | 設定に置くべき値 |
| 業務上の数値・権限の文字列 | `price * 1.1m`、`role == "admin"` | マスタデータに置くべき値 |
| プロジェクト固有の規約 | 禁止 API やマスタ由来の型を列挙した `ritsu.json` | AdditionalFiles で読み込む |

## ライセンス

[MIT](LICENSE)
