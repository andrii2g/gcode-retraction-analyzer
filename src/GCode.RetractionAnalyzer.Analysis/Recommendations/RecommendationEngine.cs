using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Findings;

namespace GCode.RetractionAnalyzer.Analysis.Recommendations;

public sealed class RecommendationEngine
{
    public ImmutableArray<Recommendation> Create(
        AnalysisResult result,
        IEnumerable<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(findings);

        ImmutableArray<Finding> orderedFindings = findings
            .OrderBy(finding => finding.Code)
            .ToImmutableArray();
        List<Recommendation> recommendations = orderedFindings
            .Select(CreateForFinding)
            .ToList();

        RecommendationConflictResolver.Resolve(orderedFindings, recommendations);
        return recommendations
            .OrderBy(recommendation => recommendation.Id, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    private static Recommendation CreateForFinding(Finding finding)
    {
        return finding.Code switch
        {
            FindingCode.Ret001 => Create(
                "REC001", finding.Code,
                "Short protected travels account for a notable share of completed retractions.",
                "Consider testing a somewhat higher minimum-travel-before-retraction threshold on a representative model.",
                "This tests whether the slicer can avoid some short cycles while preserving acceptable surface quality.",
                "short-travel retraction ratio", "ratio", MetricDirection.Lower,
                "A higher threshold can increase stringing or seams; compare a small controlled change and re-slice.",
                "minimum-travel-policy"),
            FindingCode.Ret002 => Create(
                "REC002", finding.Code,
                "The estimated timeline contains a high local retraction frequency.",
                "Inspect the busiest layer region and test slicer travel or island-ordering options on that geometry.",
                "Local routing changes may reduce repeated actuator reversals without changing the global retraction distance.",
                "peak one-second retraction frequency", "retractions/second", MetricDirection.Lower,
                "Timing is estimated from feedrates and acceleration is not modeled.",
                "local-routing"),
            FindingCode.Ret003 => Create(
                "REC003", finding.Code,
                "A dense burst of retract/recover events appears in a short estimated interval.",
                "Inspect the reported burst layers for small islands, supports, text, or fragmented perimeters and test a local routing change.",
                "The experiment targets the geometry responsible for the burst rather than applying a broad setting change.",
                "largest burst retraction count", "retractions", MetricDirection.Lower,
                "The local geometry may require the existing behavior for print quality.",
                "local-routing"),
            FindingCode.Ret004 => Create(
                "REC004", finding.Code,
                "Some retraction distances are substantially above the file's mean behavior.",
                "Inspect commands around the largest retraction distances and compare them with slicer special-operation settings.",
                "This distinguishes intentional tool-change, wipe, or special-feature behavior from an accidental secondary policy.",
                "maximum-to-mean retraction-distance ratio", "ratio", MetricDirection.Lower,
                "Multiple distances can be intentional; retain them when their operation requires them.",
                "retraction-distance"),
            FindingCode.Ret005 => Create(
                "REC005", finding.Code,
                "Recovery distances have a systematic non-zero delta from their paired retractions.",
                "Review restart, extra-prime, and recovery settings, then test a small controlled adjustment if the observed delta is unintended.",
                "The comparison can show whether paired retract/recover motion moves toward the intended balance.",
                "mean recovery delta", "millimeters", MetricDirection.CloserToZero,
                "Some materials and hot ends intentionally use a non-zero restart delta; verify against print quality.",
                "recovery-balance"),
            FindingCode.Ret006 => Create(
                "REC006", finding.Code,
                "Retraction activity is concentrated in a small subset of layers.",
                "Inspect the busiest reported layer and test geometry-specific seam, travel, support, or ordering options.",
                "A layer-focused experiment can identify the cause without changing unaffected regions.",
                "top-ten-percent layer concentration", "ratio", MetricDirection.Lower,
                "Detailed layers may legitimately remain more retraction-heavy than simple layers.",
                "local-routing"),
            FindingCode.Ret007 => Create(
                "REC007", finding.Code,
                "The toolpath contains long XY travels without active retraction debt.",
                "If the print shows stringing, inspect combing, avoid-crossing, wipe, and travel-retraction policy on a representative model.",
                "This checks whether the long travel routes are intentional and safe for the specific geometry.",
                "long unretracted travel count", "travels", MetricDirection.Lower,
                "Do not add retractions solely from this metric; unretracted travel may be routed over safe regions.",
                "minimum-travel-policy"),
            FindingCode.Ret008 => Create(
                "REC008", finding.Code,
                "Reciprocating retract/recover movement is high relative to positive printing extrusion.",
                "Test a routing or minimum-travel policy change that targets unnecessary cycles, keeping retraction distance changes separate.",
                "Reducing avoidable event count may lower reciprocating motion while preserving the established recovery behavior.",
                "retraction reciprocation ratio", "ratio", MetricDirection.Lower,
                "A lower ratio is not automatically better; verify stringing, seams, and extrusion stability.",
                "minimum-travel-policy"),
            FindingCode.Ret009 => Create(
                "REC009", finding.Code,
                "One or more retractions remain unpaired at end of input.",
                "Inspect the end-of-file commands and confirm whether shutdown behavior or unsupported firmware semantics explain the open debt.",
                "This separates intentional end behavior from a truncated or semantically unsupported sequence.",
                "incomplete retraction count", "episodes", MetricDirection.Lower,
                "An end-of-print retraction can be intentional and may remain unchanged after review.",
                "pairing"),
            FindingCode.Ret010 => Create(
                "REC010", finding.Code,
                "High local frequency and a high short-travel share occur together.",
                "Inspect the reported layers and test one travel-policy change at a time on the same model.",
                "A controlled comparison can identify whether tiny travel cycles are driving the rapid reversals.",
                "rapid short-cycle frequency", "retractions/second", MetricDirection.Lower,
                "Estimated timing and current-toolpath counts cannot predict the exact re-sliced route.",
                "local-routing"),
            _ => throw new ArgumentOutOfRangeException(nameof(finding)),
        };
    }

    private static Recommendation Create(
        string id,
        FindingCode code,
        string observation,
        string action,
        string reason,
        string metricName,
        string metricUnit,
        MetricDirection direction,
        string caveats,
        string conflictKey)
    {
        return new Recommendation(
            id,
            [code],
            observation,
            new SuggestedExperiment(action, reason),
            new VerificationMetric(metricName, metricUnit),
            direction,
            caveats,
            conflictKey,
            false,
            null);
    }
}
