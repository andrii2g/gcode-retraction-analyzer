using System.Collections.Immutable;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Aggregation;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Analysis.Visualization;
using GCode.RetractionAnalyzer.Core.Statistics;

namespace GCode.RetractionAnalyzer.Reporting.Json;

public sealed record JsonReportSource(string Name, long? Length);

public sealed record JsonReportSummary(
    long ParsedLines,
    long RecognizedCommands,
    long UnknownCommands,
    long ParseIssueCount,
    long CompletedRetractions,
    long IncompleteRetractions,
    double? MeanRetractionDistance,
    double? MeanProtectedTravel,
    double? RetractionsPerPrintedMeter,
    double EstimatedPrintTimeSeconds,
    bool HasCompleteTimeline);

public sealed record JsonComparisonMetricUnits(
    string Counts,
    string Distances,
    string RetractionsPerPrintedMeter,
    string Ratios,
    string PeakFrequency,
    string Duration);

public sealed record JsonComparisonMetrics(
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
    JsonComparisonMetricUnits Units);

public sealed record JsonReportHistograms(
    HistogramSnapshot RetractionDistance,
    HistogramSnapshot ProtectedTravel);

public sealed record JsonFindingEvidence(string Name, double Value);

public sealed record JsonFinding(
    string Code,
    FindingSeverity Severity,
    string Title,
    ImmutableArray<JsonFindingEvidence> Evidence,
    FindingRegion? Region,
    string Interpretation,
    string ConfidenceAndCaveats,
    ImmutableArray<string> RecommendationIds);

public sealed record JsonRecommendation(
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

public sealed record JsonReport(
    string SchemaVersion,
    string ToolVersion,
    JsonReportSource Source,
    AnalysisOptions AnalysisOptions,
    JsonReportSummary Summary,
    JsonComparisonMetrics? Metrics,
    ImmutableArray<LayerMetrics> Layers,
    JsonReportHistograms Histograms,
    FrequencyMetrics Frequency,
    ImmutableArray<BurstSummary> Bursts,
    ImmutableArray<JsonFinding> Findings,
    ImmutableArray<JsonRecommendation> Recommendations,
    VisualizationDataset Visualization);

public sealed class JsonReportWriter : IReportWriter
{
    public const string SchemaVersion = "1.0";

    public async ValueTask WriteAsync(
        AnalysisResult result,
        ReportMetadata metadata,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(destination);

        JsonReport report = CreateReport(result, metadata);
        await JsonSerializer.SerializeAsync(
            destination,
            report,
            ReportJsonContext.Default.JsonReport,
            cancellationToken).ConfigureAwait(false);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public JsonReport CreateReport(AnalysisResult result, ReportMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(metadata);

        ImmutableArray<JsonFinding> findings = result.Findings
            .Select(finding => new JsonFinding(
                finding.CodeText,
                finding.Severity,
                finding.Title,
                finding.Evidence
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => new JsonFindingEvidence(pair.Key, pair.Value))
                    .ToImmutableArray(),
                finding.Region,
                finding.Interpretation,
                finding.ConfidenceAndCaveats,
                finding.RecommendationIds))
            .ToImmutableArray();
        ImmutableArray<JsonRecommendation> recommendations = result.Recommendations
            .Select(recommendation => new JsonRecommendation(
                recommendation.Id,
                recommendation.FindingCodes,
                recommendation.Observation,
                recommendation.Experiment,
                recommendation.VerificationMetric,
                recommendation.ExpectedDirection,
                recommendation.TradeOffsAndCaveats,
                recommendation.ConflictKey,
                recommendation.IsSuppressed,
                recommendation.SuppressionReason))
            .ToImmutableArray();

        return new JsonReport(
            SchemaVersion,
            metadata.ToolVersion,
            new JsonReportSource(metadata.SourceName, metadata.SourceLength),
            result.Options,
            new JsonReportSummary(
                result.ParsedLines,
                result.RecognizedCommands,
                result.UnknownCommands,
                result.ParseIssueCount,
                result.Retractions.CompletedCount,
                result.Retractions.IncompleteCount,
                result.Retractions.RetractDistance.Mean,
                result.Retractions.ProtectedTravel.Mean,
                result.Retractions.RetractionsPerPrintedMeter,
                result.Timing.EstimatedPrintTime.TotalSeconds,
                result.Timing.HasCompleteTimeline),
            CreateComparisonMetrics(result),
            result.Layers,
            new JsonReportHistograms(
                result.Retractions.RetractDistanceHistogram,
                result.Retractions.ProtectedTravelHistogram),
            result.Frequency,
            result.Frequency.Bursts,
            findings,
            recommendations,
            result.Visualization);
    }

    private static JsonComparisonMetrics CreateComparisonMetrics(AnalysisResult result)
    {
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
            : (double)result.Travel.LongUnretractedTravelCount / result.Travel.TravelMoveCount;
        double peak = result.Options.HighFrequencyWindowSeconds switch
        {
            1 => result.Frequency.PeakOneSecond,
            5 => result.Frequency.PeakFiveSeconds,
            30 => result.Frequency.PeakThirtySeconds,
            _ => throw new InvalidOperationException("Validated frequency window is unsupported."),
        };
        return new JsonComparisonMetrics(
            result.Retractions.CompletedCount,
            result.Retractions.IncompleteCount,
            result.Retractions.RetractDistance.Mean,
            result.Retractions.ProtectedTravel.Mean,
            result.Retractions.RetractionsPerPrintedMeter,
            shortRatio,
            peak,
            result.Frequency.Bursts.IsEmpty ? 0 : result.Frequency.Bursts.Max(burst => burst.Count),
            result.Retractions.RetractDistance.Mean is double mean && mean != 0 &&
                result.Retractions.RetractDistance.Maximum is double maximum ? maximum / mean : null,
            result.Retractions.RecoveryDelta.Mean,
            result.Retractions.TopTenPercentLayerConcentration,
            longRatio,
            result.Extrusion.ReciprocationRatio,
            result.Timing.EstimatedPrintTime.TotalSeconds,
            new JsonComparisonMetricUnits(
                "events",
                "mm",
                "events/m",
                "ratio",
                "events/s",
                "seconds"));
    }
}
