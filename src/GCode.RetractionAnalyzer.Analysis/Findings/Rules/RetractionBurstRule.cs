using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class RetractionBurstRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        Aggregation.BurstSummary? burst = context.Result.Frequency.Bursts
            .Where(candidate => candidate.Count >= context.Options.BurstFindingMinimumCount)
            .OrderByDescending(candidate => candidate.Count)
            .ThenBy(candidate => candidate.Start)
            .FirstOrDefault();
        if (burst is null)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret003,
            FindingSeverity.Warning,
            "Retraction burst detected",
            FindingEvidence.Create(
                ("burstRetractionCount", burst.Count),
                ("startSeconds", burst.Start.TotalSeconds),
                ("endSeconds", burst.End.TotalSeconds),
                ("totalRetractDistance", burst.TotalRetractDistance),
                ("meanProtectedTravel", burst.MeanProtectedTravel)),
            new FindingRegion(
                burst.MinimumLayer,
                burst.MaximumLayer,
                burst.Start.TotalSeconds,
                burst.End.TotalSeconds,
                burst.MinimumX,
                burst.MinimumY,
                burst.MaximumX,
                burst.MaximumY),
            "A concentrated sequence of retractions occurs within a short estimated time range.",
            "Bursts often correspond to local geometry such as small islands, text, supports, or fragmented perimeters.",
            ["REC003"]);
    }
}
