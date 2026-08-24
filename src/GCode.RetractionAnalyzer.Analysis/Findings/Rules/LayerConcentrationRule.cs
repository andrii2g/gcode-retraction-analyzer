namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class LayerConcentrationRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        double? concentration = context.Result.Retractions.TopTenPercentLayerConcentration;
        if (concentration is not double value ||
            value < context.Options.LayerConcentrationThreshold)
        {
            return null;
        }

        Aggregation.LayerMetrics? layer = context.Result.Layers
            .OrderByDescending(candidate => candidate.CompletedRetractions)
            .ThenBy(candidate => candidate.LayerIndex)
            .FirstOrDefault();

        return new Finding(
            FindingCode.Ret006,
            FindingSeverity.Information,
            "Retractions concentrated in a small layer region",
            FindingEvidence.Create(
                ("topTenPercentLayerConcentration", value),
                ("configuredThreshold", context.Options.LayerConcentrationThreshold),
                ("maximumRetractionsPerLayer", context.Result.Retractions.MaximumRetractionsPerLayer),
                ("layerCount", context.Result.Layers.Length)),
            layer is null
                ? null
                : new FindingRegion(layer.LayerIndex, layer.LayerIndex, null, null, null, null, null, null),
            "A large share of completed retractions is concentrated in the busiest ten percent of observed layers.",
            "Concentration can be expected around detailed geometry, supports, text, or many isolated features.",
            ["REC006"]);
    }
}
