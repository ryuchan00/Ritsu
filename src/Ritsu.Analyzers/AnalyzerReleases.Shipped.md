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
