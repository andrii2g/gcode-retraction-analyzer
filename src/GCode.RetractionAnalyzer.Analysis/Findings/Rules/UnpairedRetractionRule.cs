using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class UnpairedRetractionRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        long count = context.Result.Retractions.IncompleteCount;
        if (count == 0)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret009,
            FindingSeverity.Warning,
            "Incomplete retraction episode",
            FindingEvidence.Create(("incompleteRetractionCount", count)),
            null,
            "Outstanding retraction debt remained at end of input.",
            "End-of-print behavior may be legitimate, or unsupported firmware semantics may be involved.",
            ["REC009"]);
    }
}
