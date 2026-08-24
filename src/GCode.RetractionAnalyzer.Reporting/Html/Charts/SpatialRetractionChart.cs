using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public sealed record SpatialRetractionPoint(
    long SequenceId,
    double X,
    double Y,
    int Layer,
    double ProtectedTravel,
    bool IsShortTravel,
    bool IsBurst,
    bool IsDistanceOutlier);

public sealed record SpatialRetractionChartModel(
    ImmutableArray<SpatialRetractionPoint> Points,
    bool IsSampled);

public static class SpatialRetractionChart
{
    public static SpatialRetractionChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        Dictionary<long, Analysis.Visualization.TimelinePoint> timeline =
            result.Visualization.Timeline.ToDictionary(point => point.SequenceId);
        Dictionary<long, Analysis.Visualization.ScatterPoint> scatter =
            result.Visualization.Scatter.ToDictionary(point => point.SequenceId);
        double outlierThreshold =
            (result.Retractions.RetractDistance.Mean ?? double.PositiveInfinity) *
            result.Options.RetractionDistanceOutlierMultiplier;

        ImmutableArray<SpatialRetractionPoint> points = result.Visualization.Spatial
            .Select(point => new SpatialRetractionPoint(
                point.SequenceId,
                point.X,
                point.Y,
                point.LayerIndex,
                point.ProtectedTravel,
                point.ProtectedTravel < result.Options.ShortTravelThreshold,
                IsBurst(point.SequenceId, timeline, result),
                scatter.TryGetValue(point.SequenceId, out Analysis.Visualization.ScatterPoint? value) &&
                    value.RetractDistance >= outlierThreshold))
            .ToImmutableArray();
        return new SpatialRetractionChartModel(
            points,
            result.Visualization.Spatial.Length < result.Visualization.ObservedCompletedEpisodes);
    }

    private static bool IsBurst(
        long sequenceId,
        IReadOnlyDictionary<long, Analysis.Visualization.TimelinePoint> timeline,
        AnalysisResult result)
    {
        if (!timeline.TryGetValue(sequenceId, out Analysis.Visualization.TimelinePoint? point))
        {
            return false;
        }

        return result.Frequency.Bursts.Any(burst =>
            point.EstimatedSeconds >= burst.Start.TotalSeconds &&
            point.EstimatedSeconds <= burst.End.TotalSeconds);
    }
}
