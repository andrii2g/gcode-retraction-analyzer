using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class ShortTravelRetractionRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        long total = context.Result.Retractions.CompletedCount;
        double ratio = context.ShortTravelRatio;
        if (total == 0 || ratio < context.Options.ShortTravelFindingRatio)
        {
            return null;
        }

        Aggregation.LayerMetrics? affected = context.Result.Layers
            .OrderByDescending(layer => layer.ShortTravelRetractions)
            .ThenBy(layer => layer.LayerIndex)
            .FirstOrDefault();

        return new Finding(
            FindingCode.Ret001,
            ratio >= 0.5 ? FindingSeverity.Warning : FindingSeverity.Information,
            "High ratio of short-travel retractions",
            FindingEvidence.Create(
                ("shortTravelCount", context.PrimaryShortTravelCount),
                ("completedRetractionCount", total),
                ("shortTravelRatio", ratio),
                ("thresholdMillimeters", context.Options.ShortTravelThreshold)),
            affected is null
                ? null
                : new FindingRegion(
                    affected.LayerIndex,
                    affected.LayerIndex,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null),
            "The generated toolpath contains frequent retract/recover cycles around very short travel moves.",
            "This describes the current toolpath only; re-slicing can change travel routing.",
            ["REC001"]);
    }
}
