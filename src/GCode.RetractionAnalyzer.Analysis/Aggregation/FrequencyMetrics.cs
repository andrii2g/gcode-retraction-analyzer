using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record BurstSummary(
    int Count,
    TimeSpan Start,
    TimeSpan End,
    double TotalRetractDistance,
    double MeanProtectedTravel,
    int MinimumLayer,
    int MaximumLayer);

public sealed record FrequencyMetrics(
    double PeakOneSecond,
    double PeakFiveSeconds,
    double PeakThirtySeconds,
    ImmutableArray<BurstSummary> Bursts,
    long DroppedBurstSummaries);
