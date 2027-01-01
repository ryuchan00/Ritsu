namespace Ritsu.Analyzers;

/// <summary>
/// All diagnostic IDs. Add new rules here.
/// The prefix groups rules by category:
///   TIME = hardcoded dates and times
///   AI   = habits of AI-written code that existing analyzers let through
///   DB   = database access patterns
///   DOC  = comments
///   ASYNC = asynchronous code and cancellation
///   UNITY = Unity
///   PERF = performance
///   HC   = hardcoded values that belong in configuration or master data
///   API  = APIs that must go through the project's own wrapper
///   CFG  = configuration access
///   LINQ = LINQ usage
///   STYLE = layout of the code
///   TEST = tests
/// </summary>
public static class DiagnosticIds
{
    /// <summary>A date/time type is built from constants (new DateTime(2022, 2, 2) and so on).</summary>
    public const string HardcodedTime = "TIME001";

    /// <summary>The hour, minute or day of week of a time is compared with a constant.</summary>
    public const string TimeCompareWithLiteral = "TIME002";

    /// <summary>A string literal shaped like a date or time ("18:00", "2025/1/1" and so on).</summary>
    public const string TimeStringLiteral = "TIME003";

    /// <summary>A time of day is built by adding constants to midnight (DateTime.Today.AddHours(18) and so on).</summary>
    public const string TimeOfDayFromConstant = "TIME004";

    /// <summary>The system clock is read directly (DateTime.Now and so on) instead of through TimeProvider.</summary>
    public const string CurrentTimeDirect = "TIME005";

    /// <summary>A test depends on the current time.</summary>
    public const string CurrentTimeInTest = "TIME006";

    /// <summary>A time unit converted by hand (Minutes * 60 and so on) instead of with TimeSpan.</summary>
    public const string ManualTimeUnitConversion = "TIME007";

    /// <summary>A date/time format string written inline ("yyyy-MM-dd" and so on).</summary>
    public const string InlineDateFormat = "TIME008";

    /// <summary>A DateTime is created or parsed without saying which DateTimeKind it is.</summary>
    public const string DateTimeKindUnspecified = "TIME009";

    /// <summary>A time zone or UTC offset is hardcoded ("Tokyo Standard Time", TimeSpan.FromHours(9), UtcNow.AddHours(9)).</summary>
    public const string HardcodedTimeZone = "TIME010";

    /// <summary>A well-known duration number (3600, 86400, 60 * 60 * 24 ...) written as a plain number.</summary>
    public const string DurationNumber = "TIME011";

    /// <summary>A master data ID compared with a number (item.ItemId == 1001).</summary>
    public const string MasterIdLiteral = "HC001";

    /// <summary>A URL written in code instead of configuration.</summary>
    public const string UrlLiteral = "HC002";

    /// <summary>Random numbers created outside the project's random class.</summary>
    public const string DirectRandom = "API001";

    /// <summary>Guid.NewGuid() called outside the project's ID generator.</summary>
    public const string DirectNewGuid = "API002";

    /// <summary>Environment variables read outside the configuration classes.</summary>
    public const string EnvironmentVariableAccess = "CFG001";

    /// <summary>UnityEngine.Debug.Log* called outside the project's log wrapper.</summary>
    public const string DirectUnityDebugLog = "UNITY002";

    /// <summary>async void in a project that uses UniTask.</summary>
    public const string AsyncVoidInsteadOfUniTask = "UNITY003";

    /// <summary>A lookup (GetComponent, GameObject.Find, Camera.main) that runs every frame in Update.</summary>
    public const string LookupInUpdate = "UNITY004";

    /// <summary>A test that cannot fail: no assertion, constants only, or only a not-null check.</summary>
    public const string WeakTest = "TEST001";

    /// <summary>A test skipped or ignored without a link to the issue that tracks it.</summary>
    public const string DisabledTest = "TEST002";

    /// <summary>A test that waits for a fixed time (Thread.Sleep, Task.Delay).</summary>
    public const string SleepInTest = "TEST003";

    /// <summary>Japanese display text written in code instead of resources.</summary>
    public const string JapaneseTextLiteral = "HC003";

    /// <summary>Members out of order: constants, then fields, then everything else.</summary>
    public const string DeclarationOrder = "STYLE001";

    /// <summary>First/Single/Last that throws InvalidOperationException with no context when nothing matches.</summary>
    public const string FirstWithoutContext = "LINQ001";

    /// <summary>A comment that stands in for omitted code ("... existing code ...", "Add your logic here").</summary>
    public const string PlaceholderComment = "AI001";

    /// <summary>A comment that excuses a shortcut ("In a real application ...", "For simplicity ...").</summary>
    public const string ExcuseComment = "AI002";

    /// <summary>A stub left in place: throw new NotImplementedException().</summary>
    public const string NotImplementedStub = "AI003";

    /// <summary>#pragma warning disable without a reason.</summary>
    public const string PragmaWithoutReason = "AI004";

    /// <summary>[SuppressMessage] without a Justification.</summary>
    public const string SuppressMessageWithoutJustification = "AI005";

    /// <summary>The null-forgiving operator (x!) silences a nullable warning.</summary>
    public const string NullForgiving = "AI006";

    /// <summary>A catch block that swallows the exception.</summary>
    public const string SwallowedException = "AI007";


    /// <summary>The bool result of a Try* method (TryGetValue, TryParse, ...) is ignored.</summary>
    public const string IgnoredTryResult = "AI008";

    /// <summary>A general exception type is thrown (Exception, ApplicationException, SystemException).</summary>
    public const string GeneralExceptionThrown = "AI009";

    /// <summary>A Task thrown away with "_ =" to silence CS4014.</summary>
    public const string DiscardedTask = "AI010";

    /// <summary>#nullable disable without a reason.</summary>
    public const string NullableDisable = "AI011";

    /// <summary>Cancellation is treated as normal completion (return on IsCancellationRequested, catch OperationCanceledException).</summary>
    public const string CancellationTreatedAsSuccess = "ASYNC001";

    /// <summary>An async method that cannot be cancelled: no CancellationToken parameter or token in use.</summary>
    public const string AsyncWithoutCancellationToken = "ASYNC002";

    /// <summary>CancellationToken.None or default is passed although a token is available.</summary>
    public const string CancellationTokenNotForwarded = "ASYNC003";

    /// <summary>An async lambda or anonymous method passed as a void-returning delegate, so it runs as async void.</summary>
    public const string AsyncVoidLambda = "ASYNC004";

    /// <summary>An async void method that is not an event handler, override, interface implementation or MonoBehaviour method.</summary>
    public const string AsyncVoidMethod = "ASYNC005";

    /// <summary>A database query or save inside a loop (N+1).</summary>
    public const string QueryInLoop = "DB001";

    /// <summary>An argument of a [Conditional] method is built in a local beforehand, so the work stays in builds that remove the call.</summary>
    public const string ConditionalArgumentBuiltAhead = "PERF001";

    /// <summary>A string is copied to a character array only to iterate over it.</summary>
    public const string ForEachCharArray = "PERF002";

    /// <summary>A UnityEngine.Object compared with null in a way that skips Unity's destroyed-object check.</summary>
    public const string UnityObjectNullCheck = "UNITY001";

    /// <summary>An escaped angle bracket (&amp;lt; &amp;gt;) in a comment.</summary>
    public const string EscapedAngleBracket = "DOC001";

    /// <summary>A comment block longer than the configured number of lines.</summary>
    public const string CommentTooLong = "DOC002";
}

internal static class Categories
{
    public const string Maintainability = "Maintainability";
    public const string Reliability = "Reliability";
    public const string Performance = "Performance";
}
