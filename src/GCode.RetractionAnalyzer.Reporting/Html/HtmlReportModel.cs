using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Aggregation;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Reporting.Html.Charts;

namespace GCode.RetractionAnalyzer.Reporting.Html;

public sealed record HtmlReportSource(
    string Name,
    long? SizeBytes,
    string ToolVersion,
    string SchemaVersion,
    int LayerCount,
    double EstimatedPrintTimeSeconds,
    string Status);

public sealed record HtmlKpis(
    long CompletedRetractions,
    double? RetractionsPerPrintedMeter,
    long ShortTravelRetractions,
    double ShortTravelRatio,
    double PeakOneSecondFrequency,
    double? MedianRetractionDistance,
    double? MedianProtectedTravel,
    double? ReciprocatingMovementRatio,
    int? WorstLayer,
    long WorstLayerRetractions);

public sealed record HtmlEvidenceModel(string Name, double Value);

public sealed record HtmlFindingModel(
    string Code,
    string Severity,
    string Title,
    ImmutableArray<HtmlEvidenceModel> Evidence,
    FindingRegion? Region,
    string Interpretation,
    string ConfidenceAndCaveats,
    ImmutableArray<string> RecommendationIds);

public sealed record HtmlRecommendationModel(
    string Id,
    ImmutableArray<string> FindingCodes,
    string Observation,
    string Action,
    string Reason,
    string VerificationMetric,
    string VerificationUnit,
    string ExpectedDirection,
    string TradeOffsAndCaveats,
    bool IsSuppressed,
    string? SuppressionReason);

public sealed record HtmlReportModel(
    HtmlReportSource Source,
    HtmlKpis Kpis,
    ImmutableArray<HtmlFindingModel> Findings,
    ImmutableArray<HtmlRecommendationModel> Recommendations,
    RetractionsPerLayerChartModel RetractionsPerLayer,
    FrequencyTimelineChartModel FrequencyTimeline,
    HistogramChartModel ProtectedTravelHistogram,
    HistogramChartModel RetractionDistanceHistogram,
    RetractionScatterChartModel RetractionScatter,
    SpatialRetractionChartModel SpatialRetractions,
    ThresholdSimulation ThresholdSimulation,
    long ObservedCompletedEpisodes,
    ImmutableArray<string> MethodologyAndLimitations)
{
    public static HtmlReportModel Create(
        AnalysisResult result,
        ReportMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(metadata);

        long shortTravelCount = result.Retractions.ShortTravelCounts.TryGetValue(
            result.Options.ShortTravelThreshold,
            out long count)
                ? count
                : 0;
        double shortTravelRatio = result.Retractions.CompletedCount == 0
            ? 0
            : (double)shortTravelCount / result.Retractions.CompletedCount;
        LayerMetrics? worstLayer = result.Layers
            .OrderByDescending(layer => layer.CompletedRetractions)
            .ThenBy(layer => layer.LayerIndex)
            .FirstOrDefault();
        string status = result.Findings.Any(
            finding => finding.Severity == FindingSeverity.Critical)
                ? "Critical"
                : result.Findings.Any(finding => finding.Severity == FindingSeverity.Warning)
                    ? "Warnings"
                    : "No warnings";

        ImmutableArray<HtmlFindingModel> findings = result.Findings
            .Select(finding => new HtmlFindingModel(
                finding.CodeText,
                finding.Severity.ToString(),
                finding.Title,
                finding.Evidence
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => new HtmlEvidenceModel(pair.Key, pair.Value))
                    .ToImmutableArray(),
                finding.Region,
                finding.Interpretation,
                finding.ConfidenceAndCaveats,
                finding.RecommendationIds))
            .ToImmutableArray();
        ImmutableArray<HtmlRecommendationModel> recommendations = result.Recommendations
            .Select(recommendation => new HtmlRecommendationModel(
                recommendation.Id,
                recommendation.FindingCodes
                    .Select(code => code.ToString().ToUpperInvariant())
                    .ToImmutableArray(),
                recommendation.Observation,
                recommendation.Experiment.Action,
                recommendation.Experiment.Reason,
                recommendation.VerificationMetric.Name,
                recommendation.VerificationMetric.Unit,
                recommendation.ExpectedDirection.ToString(),
                recommendation.TradeOffsAndCaveats,
                recommendation.IsSuppressed,
                recommendation.SuppressionReason))
            .ToImmutableArray();

        return new HtmlReportModel(
            new HtmlReportSource(
                metadata.SourceName,
                metadata.SourceLength,
                metadata.ToolVersion,
                Json.JsonReportWriter.SchemaVersion,
                result.Layers.Length,
                result.Timing.EstimatedPrintTime.TotalSeconds,
                status),
            new HtmlKpis(
                result.Retractions.CompletedCount,
                result.Retractions.RetractionsPerPrintedMeter,
                shortTravelCount,
                shortTravelRatio,
                result.Frequency.PeakOneSecond,
                result.Retractions.RetractDistanceQuantiles.Median,
                result.Retractions.ProtectedTravelQuantiles.Median,
                result.Extrusion.ReciprocationRatio,
                worstLayer?.LayerIndex,
                worstLayer?.CompletedRetractions ?? 0),
            findings,
            recommendations,
            RetractionsPerLayerChart.Create(result),
            FrequencyTimelineChart.Create(result),
            TravelHistogramChart.Create(result),
            RetractionHistogramChart.Create(result),
            RetractionScatterChart.Create(result),
            SpatialRetractionChart.Create(result),
            result.ThresholdSimulation,
            result.Visualization.ObservedCompletedEpisodes,
            [
                "Exact KPIs, findings, histograms, and threshold counts use the full streamed input.",
                "Timeline, scatter, and spatial charts use bounded deterministic samples when event counts exceed configured caps.",
                "Print time and frequency are feedrate-based estimates and do not model acceleration, firmware planning, or machine behavior.",
                "The report describes G-code intent; it cannot observe actual stringing, wear, material condition, or print quality.",
                result.ThresholdSimulation.Caveat,
            ]);
    }
}
