using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Core.Statistics;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public sealed record HistogramChartBar(
    double? LowerBound,
    double? UpperBound,
    long Count,
    string Label);

public sealed record HistogramChartModel(
    string Unit,
    ImmutableArray<HistogramChartBar> Bars);

public static class TravelHistogramChart
{
    public static HistogramChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return Create(result.Retractions.ProtectedTravelHistogram, "mm");
    }

    internal static HistogramChartModel Create(HistogramSnapshot histogram, string unit)
    {
        ImmutableArray<HistogramChartBar>.Builder bars =
            ImmutableArray.CreateBuilder<HistogramChartBar>(histogram.Counts.Length);
        for (int index = 0; index < histogram.Counts.Length; index++)
        {
            double? lower = index == 0 ? null : histogram.UpperBounds[index - 1];
            double? upper = index < histogram.UpperBounds.Length
                ? histogram.UpperBounds[index]
                : null;
            string label = (lower, upper) switch
            {
                (null, double maximum) => $"≤ {maximum:g}",
                (double minimum, double maximum) => $"{minimum:g}–{maximum:g}",
                (double minimum, null) => $"> {minimum:g}",
                _ => "all",
            };
            bars.Add(new HistogramChartBar(lower, upper, histogram.Counts[index], label));
        }

        return new HistogramChartModel(unit, bars.ToImmutable());
    }
}
