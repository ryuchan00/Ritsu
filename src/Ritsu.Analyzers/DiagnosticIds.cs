namespace Ritsu.Analyzers;

/// <summary>
/// All diagnostic IDs. Add new rules here.
/// The prefix groups rules by category:
///   TIME = hardcoded dates and times
///   AI   = habits of AI-written code that existing analyzers let through
///   DB   = database access patterns
///   DOC  = comments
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

    /// <summary>A general exception type is thrown (Exception, ApplicationException, SystemException).</summary>
    public const string GeneralExceptionThrown = "AI008";

    /// <summary>catch (Exception) or a bare catch that does not rethrow.</summary>
    public const string GeneralExceptionCaught = "AI009";

    /// <summary>The bool result of a Try* method (TryGetValue, TryParse, ...) is ignored.</summary>
    public const string IgnoredTryResult = "AI010";

    /// <summary>An async method that cannot be cancelled: no CancellationToken parameter or token in use.</summary>
    public const string AsyncWithoutCancellationToken = "AI011";

    /// <summary>CancellationToken.None or default is passed although a token is available.</summary>
    public const string CancellationTokenNotForwarded = "AI012";

    /// <summary>A database query or save inside a loop (N+1).</summary>
    public const string QueryInLoop = "DB001";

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
