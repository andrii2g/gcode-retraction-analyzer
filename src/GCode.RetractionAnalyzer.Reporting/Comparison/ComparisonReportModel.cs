using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Reporting.Comparison;

public sealed record ComparisonMetricReport(
    string Key, string Label, string Unit, string Kind, double? Before, double? After,
    double? AbsoluteDelta, double? RelativeChangePercent, double? PercentagePointDelta);

public sealed record ComparisonVerificationReport(
    string RecommendationId, string? MetricKey, string VerificationMetric,
    string ExpectedDirection, string Outcome, string Interpretation);

public sealed record ComparisonReportModel(
    string SchemaVersion, string ToolVersion, string BeforeSource, string AfterSource,
    ImmutableArray<ComparisonMetricReport> ObjectiveDeltas,
    ImmutableArray<ComparisonVerificationReport> RecommendationInterpretation,
    ImmutableArray<string> TradeOffs);
