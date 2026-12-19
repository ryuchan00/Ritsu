namespace Ritsu.Analyzers;

/// <summary>
/// All diagnostic IDs. Add new rules here.
/// The prefix groups rules by category (TIME = date and time).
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
}

internal static class Categories
{
    public const string Maintainability = "Maintainability";
}
