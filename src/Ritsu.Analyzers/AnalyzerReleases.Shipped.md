; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TIME001 | Maintainability | Warning | HardcodedTimeAnalyzer
TIME002 | Maintainability | Warning | TimeCompareWithLiteralAnalyzer
TIME003 | Maintainability | Warning | TimeStringLiteralAnalyzer
TIME004 | Maintainability | Warning | TimeOfDayFromConstantAnalyzer

## Release 0.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TIME005 | Maintainability | Warning | CurrentTimeAnalyzer
TIME006 | Reliability | Warning | CurrentTimeAnalyzer
AI001 | Maintainability | Warning | AICommentAnalyzer
AI002 | Maintainability | Warning | AICommentAnalyzer
AI003 | Maintainability | Warning | NotImplementedStubAnalyzer
AI004 | Reliability | Warning | PragmaWithoutReasonAnalyzer
AI005 | Reliability | Warning | SuppressMessageWithoutJustificationAnalyzer
AI006 | Reliability | Warning | NullForgivingAnalyzer
AI007 | Reliability | Warning | SwallowedExceptionAnalyzer
DB001 | Performance | Warning | QueryInLoopAnalyzer
DOC001 | Maintainability | Warning | CommentEscapeAnalyzer
DOC002 | Maintainability | Warning | CommentLengthAnalyzer

## Release 0.3.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TIME007 | Maintainability | Warning | ManualTimeUnitConversionAnalyzer
TIME008 | Maintainability | Warning | InlineDateFormatAnalyzer
AI008 | Reliability | Warning | IgnoredTryResultAnalyzer
ASYNC002 | Reliability | Warning | CancellationTokenAnalyzer
ASYNC003 | Reliability | Warning | CancellationTokenAnalyzer
TIME009 | Reliability | Warning | DateTimeKindAnalyzer
TIME010 | Maintainability | Warning | HardcodedTimeZoneAnalyzer
ASYNC001 | Reliability | Warning | CancellationTreatedAsSuccessAnalyzer
UNITY001 | Reliability | Warning | UnityObjectNullCheckAnalyzer
PERF001 | Performance | Warning | ConditionalArgumentAnalyzer
AI009 | Reliability | Warning | GeneralExceptionThrownAnalyzer
TIME011 | Maintainability | Warning | DurationNumberAnalyzer
HC001 | Maintainability | Warning | MasterIdLiteralAnalyzer
HC002 | Maintainability | Warning | UrlLiteralAnalyzer
API001 | Maintainability | Warning | WrappedApiAnalyzer
API002 | Maintainability | Warning | WrappedApiAnalyzer
CFG001 | Maintainability | Warning | WrappedApiAnalyzer
UNITY002 | Maintainability | Warning | WrappedApiAnalyzer
LINQ001 | Reliability | Warning | FirstWithoutContextAnalyzer

## Release 0.4.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
UNITY003 | Reliability | Warning | AsyncVoidUniTaskAnalyzer
HC003 | Maintainability | Warning | JapaneseTextLiteralAnalyzer
STYLE001 | Maintainability | Warning | DeclarationOrderAnalyzer

## Release 0.5.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
UNITY004 | Performance | Warning | LookupInUpdateAnalyzer
TEST001 | Reliability | Warning | WeakTestAnalyzer

## Release 0.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
AI010 | Reliability | Warning | DiscardedTaskAnalyzer
AI011 | Reliability | Warning | NullableDisableAnalyzer
TEST002 | Reliability | Warning | DisabledTestAnalyzer
TEST003 | Reliability | Warning | SleepInTestAnalyzer

## Release 0.8.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
PERF002 | Performance | Warning | ForEachCharArrayAnalyzer

## Release 0.9.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
ASYNC004 | Reliability | Warning | AsyncVoidLambdaAnalyzer

## Release 0.10.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
ASYNC005 | Reliability | Warning | AsyncVoidMethodAnalyzer
