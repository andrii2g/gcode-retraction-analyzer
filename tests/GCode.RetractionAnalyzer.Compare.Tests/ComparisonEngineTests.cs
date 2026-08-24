using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using Xunit;

namespace GCode.RetractionAnalyzer.Compare.Tests;

public sealed class ComparisonEngineTests
{
    [Fact]
    public void Equivalent_snapshot_produces_zero_objective_deltas()
    {
        ComparisonSnapshot snapshot = CreateSnapshot();

        ComparisonResult result = new ComparisonEngine().Compare(snapshot, snapshot);

        Assert.NotEmpty(result.Deltas);
        Assert.All(result.Deltas, delta =>
        {
            Assert.Equal(0, delta.AbsoluteDelta);
            if (delta.Kind == MetricDeltaKind.Ratio)
            {
                Assert.Equal(0, delta.PercentagePointDelta);
            }
        });
        Assert.Empty(result.TradeOffs);
    }

    [Fact]
    public void Ratio_delta_uses_percentage_points_not_ambiguous_percent()
    {
        ComparisonSnapshot before = CreateSnapshot(shortTravelRatio: 0.207);
        ComparisonSnapshot after = CreateSnapshot(shortTravelRatio: 0.089);

        MetricDelta delta = new ComparisonEngine()
            .Compare(before, after)
            .Deltas.Single(metric => metric.Key == "shortTravelRatio");

        Assert.InRange(delta.AbsoluteDelta!.Value, -0.1180001, -0.1179999);
        Assert.InRange(delta.PercentagePointDelta!.Value, -11.80001, -11.79999);
        Assert.NotEqual(delta.PercentagePointDelta, delta.RelativeChangePercent);
    }

    [Fact]
    public void Relative_change_is_null_when_before_denominator_is_zero()
    {
        MetricDelta delta = MetricDelta.Create(
            "count",
            "Count",
            "events",
            MetricDeltaKind.Count,
            0,
            5);

        Assert.Equal(5, delta.AbsoluteDelta);
        Assert.Null(delta.RelativeChangePercent);
    }

    [Fact]
    public void Recommendation_verification_surfaces_improvement_and_tradeoff()
    {
        ImmutableArray<ComparisonRecommendation> recommendations =
        [
            new("REC001", MetricDirection.Lower, false),
            new("REC007", MetricDirection.Lower, false),
        ];
        ComparisonSnapshot before = CreateSnapshot(
            shortTravelRatio: 0.207,
            longUnretractedRatio: 0.02,
            recommendations: recommendations);
        ComparisonSnapshot after = CreateSnapshot(
            shortTravelRatio: 0.089,
            longUnretractedRatio: 0.081);

        ComparisonResult result = new ComparisonEngine().Compare(before, after);

        Assert.Equal(
            VerificationOutcome.Improved,
            result.RecommendationVerifications.Single(item => item.RecommendationId == "REC001").Outcome);
        Assert.Equal(
            VerificationOutcome.Worsened,
            result.RecommendationVerifications.Single(item => item.RecommendationId == "REC007").Outcome);
        Assert.Single(result.TradeOffs);
        Assert.Contains("11.8 percentage points", result.TradeOffs[0], StringComparison.Ordinal);
        Assert.Contains("6.1 percentage points", result.TradeOffs[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Closer_to_zero_verification_uses_absolute_magnitude()
    {
        ImmutableArray<ComparisonRecommendation> recommendations =
        [new("REC005", MetricDirection.CloserToZero, false)];
        ComparisonSnapshot before = CreateSnapshot(
            meanRecoveryDelta: -0.1,
            recommendations: recommendations);
        ComparisonSnapshot after = CreateSnapshot(meanRecoveryDelta: 0.02);

        RecommendationVerification verification = new ComparisonEngine()
            .Compare(before, after)
            .RecommendationVerifications.Single();

        Assert.Equal(VerificationOutcome.Improved, verification.Outcome);
    }

    [Fact]
    public void Incompatible_thresholds_are_rejected()
    {
        ComparisonSnapshot before = CreateSnapshot();
        ComparisonSnapshot after = CreateSnapshot(
            options: new AnalysisOptions { ShortTravelThreshold = 2 });

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ComparisonEngine().Compare(before, after));
        Assert.Contains("matching short-travel threshold", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Verification_order_and_results_are_deterministic()
    {
        ImmutableArray<ComparisonRecommendation> recommendations =
        [
            new("REC008", MetricDirection.Lower, false),
            new("REC001", MetricDirection.Lower, false),
        ];
        ComparisonSnapshot before = CreateSnapshot(recommendations: recommendations);
        ComparisonSnapshot after = CreateSnapshot(shortTravelRatio: 0.1);
        ComparisonEngine engine = new();

        ComparisonResult first = engine.Compare(before, after);
        ComparisonResult second = engine.Compare(before, after);

        Assert.Equal(first.Deltas, second.Deltas);
        Assert.Equal(first.RecommendationVerifications, second.RecommendationVerifications);
        Assert.Equal(first.TradeOffs, second.TradeOffs);
    }

    private static ComparisonSnapshot CreateSnapshot(
        AnalysisOptions? options = null,
        double shortTravelRatio = 0.2,
        double longUnretractedRatio = 0.02,
        double meanRecoveryDelta = 0.01,
        ImmutableArray<ComparisonRecommendation> recommendations = default)
    {
        return new ComparisonSnapshot(
            "sample.gcode",
            options ?? new AnalysisOptions(),
            100,
            0,
            0.8,
            1.2,
            120,
            shortTravelRatio,
            5,
            3,
            1.2,
            meanRecoveryDelta,
            0.4,
            longUnretractedRatio,
            0.6,
            3600,
            recommendations.IsDefault ? [] : recommendations);
    }
}
