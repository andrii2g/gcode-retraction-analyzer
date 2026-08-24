using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Core.Statistics;

namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record QuantileSummary(
    double? Median,
    double? P90,
    double? P95,
    double? P99,
    long SourceCount,
    int SampleCount);

public sealed record RetractionMetrics(
    long CompletedCount,
    long IncompleteCount,
    StatisticsSummary RetractDistance,
    StatisticsSummary RecoveryDistance,
    StatisticsSummary RecoveryDelta,
    StatisticsSummary ProtectedTravel,
    QuantileSummary RetractDistanceQuantiles,
    QuantileSummary ProtectedTravelQuantiles,
    HistogramSnapshot RetractDistanceHistogram,
    HistogramSnapshot ProtectedTravelHistogram,
    ImmutableDictionary<double, long> ShortTravelCounts,
    double? RetractionsPerPrintedMeter,
    long MaximumRetractionsPerLayer,
    double? TopTenPercentLayerConcentration);
