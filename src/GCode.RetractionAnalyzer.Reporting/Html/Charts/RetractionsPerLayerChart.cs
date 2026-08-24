using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting.Html.Charts;

public sealed record LayerChartPoint(
    int Layer,
    double Z,
    long Retractions,
    long ShortTravelRetractions,
    double ShortTravelRatio);

public sealed record RetractionsPerLayerChartModel(
    ImmutableArray<LayerChartPoint> Points);

public static class RetractionsPerLayerChart
{
    public static RetractionsPerLayerChartModel Create(AnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new RetractionsPerLayerChartModel(
            result.Layers
                .Select(layer => new LayerChartPoint(
                    layer.LayerIndex,
                    layer.PrintableZ,
                    layer.CompletedRetractions,
                    layer.ShortTravelRetractions,
                    layer.CompletedRetractions == 0
                        ? 0
                        : (double)layer.ShortTravelRetractions / layer.CompletedRetractions))
                .ToImmutableArray());
    }
}
