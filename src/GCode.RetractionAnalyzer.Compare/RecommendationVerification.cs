using GCode.RetractionAnalyzer.Analysis.Recommendations;

namespace GCode.RetractionAnalyzer.Compare;

public enum VerificationOutcome
{
    Improved,
    Worsened,
    Unchanged,
    Indeterminate,
}

public sealed record ComparisonRecommendation(
    string Id,
    MetricDirection ExpectedDirection,
    bool IsSuppressed);

public sealed record RecommendationVerification(
    string RecommendationId,
    string? MetricKey,
    string VerificationMetric,
    MetricDirection ExpectedDirection,
    VerificationOutcome Outcome,
    string Interpretation);
