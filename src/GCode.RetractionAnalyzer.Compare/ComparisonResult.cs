using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Recommendations;

namespace GCode.RetractionAnalyzer.Compare;

public sealed record ComparisonSnapshot(
    string SourceName,
    AnalysisOptions Options,
    double CompletedRetractions,
    double IncompleteRetractions,
    double? MeanRetractionDistance,
    double? MeanProtectedTravel,
    double? RetractionsPerPrintedMeter,
    double ShortTravelRatio,
    double PeakFrequency,
    double LargestBurstCount,
    double? RetractionDistanceOutlierRatio,
    double? MeanRecoveryDelta,
    double? LayerConcentration,
    double LongUnretractedTravelRatio,
    double? ReciprocationRatio,
    double EstimatedPrintTimeSeconds,
    ImmutableArray<ComparisonRecommendation> Recommendations)
{
    public static ComparisonSnapshot FromAnalysisResult(
        string sourceName,
        AnalysisResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(result);

        long shortCount = result.Retractions.ShortTravelCounts.TryGetValue(
            result.Options.ShortTravelThreshold,
            out long count)
                ? count
                : 0;
        double shortRatio = result.Retractions.CompletedCount == 0
            ? 0
            : (double)shortCount / result.Retractions.CompletedCount;
        double longRatio = result.Travel.TravelMoveCount == 0
            ? 0
            : (double)result.Travel.LongUnretractedTravelCount /
                result.Travel.TravelMoveCount;
        double peak = result.Options.HighFrequencyWindowSeconds switch
        {
            1 => result.Frequency.PeakOneSecond,
            5 => result.Frequency.PeakFiveSeconds,
            30 => result.Frequency.PeakThirtySeconds,
            _ => throw new InvalidOperationException("Validated frequency window is unsupported."),
        };

        return new ComparisonSnapshot(
            sourceName,
            result.Options,
            result.Retractions.CompletedCount,
            result.Retractions.IncompleteCount,
            result.Retractions.RetractDistance.Mean,
            result.Retractions.ProtectedTravel.Mean,
            result.Retractions.RetractionsPerPrintedMeter,
            shortRatio,
            peak,
            result.Frequency.Bursts.Length == 0
                ? 0
                : result.Frequency.Bursts.Max(burst => burst.Count),
            result.Retractions.RetractDistance.Mean is double mean && mean != 0 &&
                result.Retractions.RetractDistance.Maximum is double maximum
                    ? maximum / mean
                    : null,
            result.Retractions.RecoveryDelta.Mean,
            result.Retractions.TopTenPercentLayerConcentration,
            longRatio,
            result.Extrusion.ReciprocationRatio,
            result.Timing.EstimatedPrintTime.TotalSeconds,
            result.Recommendations
                .Select(recommendation => new ComparisonRecommendation(
                    recommendation.Id,
                    recommendation.ExpectedDirection,
                    recommendation.IsSuppressed))
                .OrderBy(recommendation => recommendation.Id, StringComparer.Ordinal)
                .ToImmutableArray());
    }
}

public sealed record ComparisonResult(
    string BeforeSource,
    string AfterSource,
    ImmutableArray<MetricDelta> Deltas,
    ImmutableArray<RecommendationVerification> RecommendationVerifications,
    ImmutableArray<string> TradeOffs);
