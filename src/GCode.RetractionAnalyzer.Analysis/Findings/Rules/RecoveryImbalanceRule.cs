namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class RecoveryImbalanceRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        Core.Statistics.StatisticsSummary statistics =
            context.Result.Retractions.RecoveryDelta;
        if (statistics.Mean is not double mean ||
            Math.Abs(mean) < context.Options.RecoveryImbalanceTolerance)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret005,
            FindingSeverity.Warning,
            "Systematic recovery imbalance",
            FindingEvidence.Create(
                ("meanRecoveryDelta", mean),
                ("absoluteMeanRecoveryDelta", Math.Abs(mean)),
                ("configuredTolerance", context.Options.RecoveryImbalanceTolerance),
                ("completedRetractionCount", statistics.Count)),
            null,
            "Recovery movement differs systematically from the preceding retraction distance.",
            "A non-zero delta may be an intentional restart or prime adjustment; its intended value depends on the slicer and material.",
            ["REC005"]);
    }
}
