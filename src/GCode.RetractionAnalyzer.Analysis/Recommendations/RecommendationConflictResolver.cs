using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Findings;

namespace GCode.RetractionAnalyzer.Analysis.Recommendations;

internal static class RecommendationConflictResolver
{
    public static void Resolve(
        ImmutableArray<Finding> findings,
        List<Recommendation> recommendations)
    {
        bool hasShortTravel = findings.Any(finding => finding.Code == FindingCode.Ret001);
        bool hasLongUnretracted = findings.Any(finding => finding.Code == FindingCode.Ret007);
        if (!hasShortTravel || !hasLongUnretracted)
        {
            return;
        }

        const string reason =
            "Suppressed because short retracted travels and long unretracted travels coexist; a one-direction global threshold change could worsen the other condition.";
        for (int index = 0; index < recommendations.Count; index++)
        {
            if (recommendations[index].Id is "REC001" or "REC007")
            {
                recommendations[index] = recommendations[index] with
                {
                    IsSuppressed = true,
                    SuppressionReason = reason,
                };
            }
        }

        recommendations.Add(new Recommendation(
            "REC-TRAVEL-POLICY",
            [FindingCode.Ret001, FindingCode.Ret007],
            "The toolpath combines many short retracted travels with long unretracted travels.",
            new SuggestedExperiment(
                "Review combined travel routing, combing, avoid-crossing, and minimum-travel policy, then test one coordinated policy change on a representative model.",
                "A coordinated review avoids assuming that a single global threshold should move in one direction."),
            new VerificationMetric("short-cycle and long-unretracted travel balance", "paired metrics"),
            MetricDirection.NoDefinedDirection,
            "Evaluate both metrics and printed stringing or seams; re-slicing may change route placement.",
            "minimum-travel-policy",
            false,
            null));
    }
}
