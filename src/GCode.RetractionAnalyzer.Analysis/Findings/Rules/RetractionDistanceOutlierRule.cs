using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class RetractionDistanceOutlierRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        Core.Statistics.StatisticsSummary statistics =
            context.Result.Retractions.RetractDistance;
        if (statistics.Count < 2 ||
            statistics.Mean is not double mean ||
            statistics.Maximum is not double maximum ||
            mean <= context.Options.Epsilon ||
            maximum < mean * context.Options.RetractionDistanceOutlierMultiplier)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret004,
            FindingSeverity.Information,
            "Secondary or outlying retraction distance",
            FindingEvidence.Create(
                ("meanRetractDistance", mean),
                ("maximumRetractDistance", maximum),
                ("maximumToMeanRatio", maximum / mean),
                ("configuredMultiplier", context.Options.RetractionDistanceOutlierMultiplier)),
            null,
            "The generated toolpath contains retraction distances substantially above its mean behavior.",
            "Different distances may be intentional for special operations; this does not establish a defect.",
            ["REC004"]);
    }
}
