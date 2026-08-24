using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Recommendations;

namespace GCode.RetractionAnalyzer.Compare;

public sealed class ComparisonEngine
{
    private const double Epsilon = 1e-12;

    public ComparisonResult Compare(
        ComparisonSnapshot before,
        ComparisonSnapshot after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ValidateCompatibility(before.Options, after.Options);

        ImmutableArray<MetricDelta> deltas =
        [
            MetricDelta.Create("completedRetractions", "Completed retractions", "events", MetricDeltaKind.Count, before.CompletedRetractions, after.CompletedRetractions),
            MetricDelta.Create("incompleteRetractions", "Incomplete retractions", "events", MetricDeltaKind.Count, before.IncompleteRetractions, after.IncompleteRetractions),
            MetricDelta.Create("meanRetractionDistance", "Mean retraction distance", "mm", MetricDeltaKind.Distance, before.MeanRetractionDistance, after.MeanRetractionDistance),
            MetricDelta.Create("meanProtectedTravel", "Mean protected travel", "mm", MetricDeltaKind.Distance, before.MeanProtectedTravel, after.MeanProtectedTravel),
            MetricDelta.Create("retractionsPerPrintedMeter", "Retractions per printed meter", "events/m", MetricDeltaKind.Rate, before.RetractionsPerPrintedMeter, after.RetractionsPerPrintedMeter),
            MetricDelta.Create("shortTravelRatio", "Short-travel retraction ratio", "ratio", MetricDeltaKind.Ratio, before.ShortTravelRatio, after.ShortTravelRatio),
            MetricDelta.Create("peakFrequency", $"Peak {before.Options.HighFrequencyWindowSeconds}-second frequency", "events/s", MetricDeltaKind.Rate, before.PeakFrequency, after.PeakFrequency),
            MetricDelta.Create("largestBurstCount", "Largest burst", "events", MetricDeltaKind.Count, before.LargestBurstCount, after.LargestBurstCount),
            MetricDelta.Create("retractionDistanceOutlierRatio", "Maximum-to-mean retraction distance ratio", "ratio", MetricDeltaKind.Ratio, before.RetractionDistanceOutlierRatio, after.RetractionDistanceOutlierRatio),
            MetricDelta.Create("meanRecoveryDelta", "Mean recovery delta", "mm", MetricDeltaKind.Distance, before.MeanRecoveryDelta, after.MeanRecoveryDelta),
            MetricDelta.Create("layerConcentration", "Top-layer concentration", "ratio", MetricDeltaKind.Ratio, before.LayerConcentration, after.LayerConcentration),
            MetricDelta.Create("longUnretractedTravelRatio", "Long unretracted travel ratio", "ratio", MetricDeltaKind.Ratio, before.LongUnretractedTravelRatio, after.LongUnretractedTravelRatio),
            MetricDelta.Create("reciprocationRatio", "Retraction reciprocation ratio", "ratio", MetricDeltaKind.Ratio, before.ReciprocationRatio, after.ReciprocationRatio),
            MetricDelta.Create("estimatedPrintTime", "Estimated print time", "seconds", MetricDeltaKind.Duration, before.EstimatedPrintTimeSeconds, after.EstimatedPrintTimeSeconds),
        ];

        ImmutableArray<RecommendationVerification> verifications = before.Recommendations
            .OrderBy(recommendation => recommendation.Id, StringComparer.Ordinal)
            .Select(recommendation => Verify(recommendation, deltas))
            .ToImmutableArray();
        ImmutableArray<string> tradeOffs = DetectTradeOffs(deltas);
        return new ComparisonResult(
            before.SourceName,
            after.SourceName,
            deltas,
            verifications,
            tradeOffs);
    }

    private static RecommendationVerification Verify(
        ComparisonRecommendation recommendation,
        ImmutableArray<MetricDelta> deltas)
    {
        string? metricKey = RecommendationMetric(recommendation.Id);
        MetricDelta? delta = metricKey is null
            ? null
            : deltas.FirstOrDefault(candidate => candidate.Key == metricKey);
        VerificationOutcome outcome = recommendation.IsSuppressed ||
            recommendation.ExpectedDirection == MetricDirection.NoDefinedDirection ||
            delta?.Before is null ||
            delta.After is null
                ? VerificationOutcome.Indeterminate
                : Evaluate(delta, recommendation.ExpectedDirection);
        string metricLabel = delta?.Label ?? "Coordinated trade-off review";
        string interpretation = outcome switch
        {
            VerificationOutcome.Improved => $"{metricLabel} moved in the expected direction.",
            VerificationOutcome.Worsened => $"{metricLabel} moved opposite the expected direction.",
            VerificationOutcome.Unchanged => $"{metricLabel} was unchanged within comparison tolerance.",
            _ when recommendation.IsSuppressed => "The original recommendation was suppressed by a conflict rule; inspect objective trade-offs instead.",
            _ => "No single desired direction is defined; inspect the objective deltas and trade-offs.",
        };
        return new RecommendationVerification(
            recommendation.Id,
            metricKey,
            metricLabel,
            recommendation.ExpectedDirection,
            outcome,
            interpretation);
    }

    private static VerificationOutcome Evaluate(
        MetricDelta delta,
        MetricDirection direction)
    {
        double before = delta.Before!.Value;
        double after = delta.After!.Value;
        double change = direction == MetricDirection.CloserToZero
            ? Math.Abs(after) - Math.Abs(before)
            : after - before;
        if (Math.Abs(change) <= Epsilon)
        {
            return VerificationOutcome.Unchanged;
        }

        bool improved = direction switch
        {
            MetricDirection.Lower => change < 0,
            MetricDirection.Higher => change > 0,
            MetricDirection.CloserToZero => change < 0,
            MetricDirection.NoDefinedDirection => false,
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        return improved
            ? VerificationOutcome.Improved
            : VerificationOutcome.Worsened;
    }

    private static string? RecommendationMetric(string recommendationId)
    {
        return recommendationId switch
        {
            "REC001" => "shortTravelRatio",
            "REC002" => "peakFrequency",
            "REC003" => "largestBurstCount",
            "REC004" => "retractionDistanceOutlierRatio",
            "REC005" => "meanRecoveryDelta",
            "REC006" => "layerConcentration",
            "REC007" => "longUnretractedTravelRatio",
            "REC008" => "reciprocationRatio",
            "REC009" => "incompleteRetractions",
            "REC010" => "peakFrequency",
            "REC-TRAVEL-POLICY" => null,
            _ => null,
        };
    }

    private static ImmutableArray<string> DetectTradeOffs(
        ImmutableArray<MetricDelta> deltas)
    {
        MetricDelta shortTravel = deltas.Single(delta => delta.Key == "shortTravelRatio");
        MetricDelta longTravel = deltas.Single(delta => delta.Key == "longUnretractedTravelRatio");
        ImmutableArray<string>.Builder messages = ImmutableArray.CreateBuilder<string>();
        if (shortTravel.PercentagePointDelta is double shortPoints &&
            longTravel.PercentagePointDelta is double longPoints &&
            shortPoints < -Epsilon &&
            longPoints > Epsilon)
        {
            messages.Add(
                $"Short-travel retractions decreased by {Math.Abs(shortPoints):0.###} percentage points, " +
                $"while long unretracted travels increased by {longPoints:0.###} percentage points.");
        }
        else if (shortTravel.PercentagePointDelta is double increasedShort &&
            longTravel.PercentagePointDelta is double reducedLong &&
            increasedShort > Epsilon &&
            reducedLong < -Epsilon)
        {
            messages.Add(
                $"Long unretracted travels decreased by {Math.Abs(reducedLong):0.###} percentage points, " +
                $"while short-travel retractions increased by {increasedShort:0.###} percentage points.");
        }

        return messages.ToImmutable();
    }

    private static void ValidateCompatibility(
        Analysis.AnalysisOptions before,
        Analysis.AnalysisOptions after)
    {
        RequireEqual(before.ShortTravelThreshold, after.ShortTravelThreshold, "short-travel threshold");
        RequireEqual(before.LongUnretractedTravelThreshold, after.LongUnretractedTravelThreshold, "long-unretracted-travel threshold");
        RequireEqual(before.BurstGap.TotalMilliseconds, after.BurstGap.TotalMilliseconds, "burst gap");
        if (before.HighFrequencyWindowSeconds != after.HighFrequencyWindowSeconds)
        {
            throw new InvalidOperationException(
                "Comparison requires matching high-frequency windows.");
        }
    }

    private static void RequireEqual(double before, double after, string name)
    {
        if (Math.Abs(before - after) > Epsilon)
        {
            throw new InvalidOperationException(
                $"Comparison requires matching {name} values.");
        }
    }
}
