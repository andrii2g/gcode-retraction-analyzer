using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public static class RetractionHistogramChart
{
    public static HistogramChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return TravelHistogramChart.Create(
            result.Retractions.RetractDistanceHistogram,
            "mm");
    }
}
