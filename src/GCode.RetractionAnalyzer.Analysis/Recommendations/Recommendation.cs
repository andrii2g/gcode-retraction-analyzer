using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Findings;

namespace GCode.RetractionAnalyzer.Analysis.Recommendations;

public sealed record Recommendation(
    string Id,
    ImmutableArray<FindingCode> FindingCodes,
    string Observation,
    SuggestedExperiment Experiment,
    VerificationMetric VerificationMetric,
    MetricDirection ExpectedDirection,
    string TradeOffsAndCaveats,
    string ConflictKey,
    bool IsSuppressed,
    string? SuppressionReason);
