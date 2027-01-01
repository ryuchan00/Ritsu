using System.Globalization;
using Microsoft.CodeAnalysis;
using Ritsu.Analyzers.Rules;

namespace Ritsu.Analyzers.Tests;

/// <summary>
/// Every rule must have its title, message and description in both English (default) and Japanese.
/// </summary>
public class LocalizationTests
{
    public static TheoryData<DiagnosticDescriptor> Rules() => new()
    {
        HardcodedTimeAnalyzer.Rule,
        TimeCompareWithLiteralAnalyzer.Rule,
        TimeStringLiteralAnalyzer.Rule,
        TimeOfDayFromConstantAnalyzer.Rule,
        CurrentTimeAnalyzer.DirectRule,
        CurrentTimeAnalyzer.TestRule,
        ManualTimeUnitConversionAnalyzer.Rule,
        InlineDateFormatAnalyzer.Rule,
        DateTimeKindAnalyzer.Rule,
        HardcodedTimeZoneAnalyzer.Rule,
        CancellationTreatedAsSuccessAnalyzer.Rule,
        UnityObjectNullCheckAnalyzer.Rule,
        ConditionalArgumentAnalyzer.Rule,
        QueryInLoopAnalyzer.Rule,
        GeneralExceptionThrownAnalyzer.Rule,
        DurationNumberAnalyzer.Rule,
        MasterIdLiteralAnalyzer.Rule,
        UrlLiteralAnalyzer.Rule,
        WrappedApiAnalyzer.RandomRule,
        WrappedApiAnalyzer.GuidRule,
        WrappedApiAnalyzer.EnvironmentRule,
        WrappedApiAnalyzer.UnityLogRule,
        FirstWithoutContextAnalyzer.Rule,
        AsyncVoidUniTaskAnalyzer.Rule,
        LookupInUpdateAnalyzer.Rule,
        WeakTestAnalyzer.Rule,
        DisabledTestAnalyzer.Rule,
        SleepInTestAnalyzer.Rule,
        DiscardedTaskAnalyzer.Rule,
        NullableDisableAnalyzer.Rule,
        JapaneseTextLiteralAnalyzer.Rule,
        DeclarationOrderAnalyzer.Rule,
        CommentEscapeAnalyzer.Rule,
        CommentLengthAnalyzer.Rule,
        AICommentAnalyzer.PlaceholderRule,
        AICommentAnalyzer.ExcuseRule,
        NotImplementedStubAnalyzer.Rule,
        PragmaWithoutReasonAnalyzer.Rule,
        SuppressMessageWithoutJustificationAnalyzer.Rule,
        NullForgivingAnalyzer.Rule,
        SwallowedExceptionAnalyzer.Rule,
        IgnoredTryResultAnalyzer.Rule,
        CancellationTokenAnalyzer.MissingRule,
        CancellationTokenAnalyzer.NotForwardedRule,
        AsyncVoidLambdaAnalyzer.Rule,
        AsyncVoidMethodAnalyzer.Rule,
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public void Has_English_texts(DiagnosticDescriptor rule)
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        Assert.Matches("^[\\x20-\\x7E]+$", rule.Title.ToString(en));
        Assert.Matches("^[\\x20-\\x7E]+$", rule.MessageFormat.ToString(en));
        Assert.Matches("^[\\x20-\\x7E]+$", rule.Description.ToString(en));
    }

    [Theory]
    [MemberData(nameof(Rules))]
    public void Has_Japanese_texts(DiagnosticDescriptor rule)
    {
        var ja = CultureInfo.GetCultureInfo("ja-JP");
        var en = CultureInfo.GetCultureInfo("en-US");
        Assert.NotEqual(rule.Title.ToString(en), rule.Title.ToString(ja));
        Assert.NotEqual(rule.MessageFormat.ToString(en), rule.MessageFormat.ToString(ja));
        Assert.NotEqual(rule.Description.ToString(en), rule.Description.ToString(ja));
        Assert.EndsWith("。", rule.MessageFormat.ToString(ja));
    }
}
