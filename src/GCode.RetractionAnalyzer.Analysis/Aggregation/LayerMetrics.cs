using GCode.RetractionAnalyzer.Core.Statistics;

namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record LayerMetrics(
    int LayerIndex,
    double PrintableZ,
    long CompletedRetractions,
    long IncompleteRetractions,
    long ShortTravelRetractions,
    StatisticsSummary RetractDistance,
    StatisticsSummary ProtectedTravel);
