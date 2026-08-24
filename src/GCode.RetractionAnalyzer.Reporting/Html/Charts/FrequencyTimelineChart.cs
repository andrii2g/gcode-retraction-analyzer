using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public sealed record FrequencyEventPoint(
    long SequenceId,
    double Seconds,
    int Layer);

public sealed record FrequencyTimelineChartModel(
    ImmutableArray<FrequencyEventPoint> Events,
    double PeakOneSecond,
    double PeakFiveSeconds,
    double PeakThirtySeconds,
    bool IsSampled,
    bool HasCompleteTimeline);

public static class FrequencyTimelineChart
{
    public static FrequencyTimelineChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new FrequencyTimelineChartModel(
            result.Visualization.Timeline
                .Select(point => new FrequencyEventPoint(
                    point.SequenceId,
                    point.EstimatedSeconds,
                    point.LayerIndex))
                .ToImmutableArray(),
            result.Frequency.PeakOneSecond,
            result.Frequency.PeakFiveSeconds,
            result.Frequency.PeakThirtySeconds,
            result.Visualization.Timeline.Length < result.Visualization.ObservedCompletedEpisodes,
            result.Timing.HasCompleteTimeline);
    }
}
