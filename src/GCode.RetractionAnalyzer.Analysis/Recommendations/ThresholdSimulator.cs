using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Recommendations;

public sealed record ThresholdSimulationPoint(
    double CandidateThreshold,
    long ExistingRetractionsBelowThreshold,
    double Share);

public sealed record ThresholdSimulation(
    ImmutableArray<ThresholdSimulationPoint> Points,
    string Caveat);

public sealed class ThresholdSimulator
{
    public const string RequiredCaveat =
        "This is a counterfactual analysis of the current toolpath. " +
        "Re-slicing can change travel routing and event placement, so it is not " +
        "an exact prediction of the next G-code.";

    public ThresholdSimulation Simulate(
        AnalysisResult result,
        IEnumerable<double> candidateThresholds)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(candidateThresholds);

        ImmutableArray<ThresholdSimulationPoint>.Builder points =
            ImmutableArray.CreateBuilder<ThresholdSimulationPoint>();

        foreach (double threshold in candidateThresholds.Distinct().Order())
        {
            if (!double.IsFinite(threshold) || threshold < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(candidateThresholds),
                    threshold,
                    "Candidate thresholds must be finite and non-negative.");
            }

            if (!result.Retractions.ShortTravelCounts.TryGetValue(
                threshold,
                out long count))
            {
                throw new InvalidOperationException(
                    $"Threshold {threshold} mm was not counted during analysis. " +
                    "Include it in AnalysisOptions.ShortTravelThresholds and re-analyze.");
            }

            double share = result.Retractions.CompletedCount == 0
                ? 0
                : (double)count / result.Retractions.CompletedCount;
            points.Add(new ThresholdSimulationPoint(threshold, count, share));
        }

        return new ThresholdSimulation(points.ToImmutable(), RequiredCaveat);
    }
}
