using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public sealed record RetractionScatterPoint(
    long SequenceId,
    int Layer,
    double ProtectedTravel,
    double RetractDistance);

public sealed record RetractionScatterChartModel(
    ImmutableArray<RetractionScatterPoint> Points,
    bool IsSampled);

public static class RetractionScatterChart
{
    public static RetractionScatterChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new RetractionScatterChartModel(
            result.Visualization.Scatter
                .Select(point => new RetractionScatterPoint(
                    point.SequenceId,
                    point.LayerIndex,
                    point.ProtectedTravel,
                    point.RetractDistance))
                .ToImmutableArray(),
            result.Visualization.Scatter.Length < result.Visualization.ObservedCompletedEpisodes);
    }
}
