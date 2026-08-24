using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using Xunit;

namespace GCode.RetractionAnalyzer.Analysis.Tests;

public sealed class FindingRecommendationTests
{
    [Fact]
    public async Task Findings_and_recommendations_are_deterministic_and_traceable()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F1800
            G1 E-0.8 F2400
            G0 X0.2 F9000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X0.4 F9000
            G1 E0.8 F2400
            """;
        AnalysisOptions options = new()
        {
            ShortTravelThreshold = 0.5,
            ShortTravelFindingRatio = 0.5,
            RetractionMotionRatioThreshold = 100,
        };
        Analyzer analyzer = new();

        AnalysisResult first = await Analyze(analyzer, gcode, options);
        AnalysisResult second = await Analyze(analyzer, gcode, options);

        Assert.Equal(
            first.Findings.Select(finding => finding.Code),
            second.Findings.Select(finding => finding.Code));
        Assert.Equal(
            first.Recommendations.Select(recommendation => recommendation.Id),
            second.Recommendations.Select(recommendation => recommendation.Id));

        Finding shortTravel = Assert.Single(
            first.Findings.Where(finding => finding.Code == FindingCode.Ret001));
        Assert.Equal(2, shortTravel.Evidence["shortTravelCount"]);
        Assert.Equal(2, shortTravel.Evidence["completedRetractionCount"]);
        Assert.Equal(1, shortTravel.Evidence["shortTravelRatio"]);
        Assert.Equal(0.5, shortTravel.Evidence["thresholdMillimeters"]);
        Assert.Equal("RET001", shortTravel.CodeText);
    }

    [Fact]
    public async Task Threshold_simulation_uses_exact_existing_toolpath_counts()
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        await using FileStream stream = File.OpenRead(
            Path.Combine(repositoryRoot, "samples", "short-travels.gcode"));
        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            stream,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([0.5, 1, 2, 5],
            result.ThresholdSimulation.Points.Select(point => point.CandidateThreshold));
        Assert.Equal([1L, 2L, 3L, 4L],
            result.ThresholdSimulation.Points.Select(point => point.ExistingRetractionsBelowThreshold));
        Assert.Equal([0.25, 0.5, 0.75, 1],
            result.ThresholdSimulation.Points.Select(point => point.Share));
        Assert.Equal(ThresholdSimulator.RequiredCaveat, result.ThresholdSimulation.Caveat);
        Assert.Contains("Re-slicing", result.ThresholdSimulation.Caveat, StringComparison.Ordinal);
        Assert.Contains("not an exact prediction", result.ThresholdSimulation.Caveat, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Simulator_rejects_threshold_not_counted_during_streaming_analysis()
    {
        AnalysisResult result = await Analyze(new Analyzer(), "M83\nG1 E-0.8\nG1 E0.8\n");

        Assert.Throws<InvalidOperationException>(() =>
            new ThresholdSimulator().Simulate(result, [1.25]));
    }

    [Fact]
    public async Task Conflicting_travel_evidence_suppresses_simplistic_recommendations()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F1800
            G1 E-0.8 F2400
            G0 X0.2 F9000
            G1 E0.8 F2400
            G0 X20 F9000
            """;
        AnalysisOptions options = new()
        {
            ShortTravelThreshold = 0.5,
            ShortTravelFindingRatio = 0.5,
            LongUnretractedTravelThreshold = 10,
            LongUnretractedTravelCountThreshold = 1,
            RetractionMotionRatioThreshold = 100,
        };

        AnalysisResult result = await Analyze(new Analyzer(), gcode, options);

        Assert.Contains(result.Findings, finding => finding.Code == FindingCode.Ret001);
        Finding longTravel = Assert.Single(
            result.Findings.Where(finding => finding.Code == FindingCode.Ret007));
        Assert.Equal(1, longTravel.Evidence["longUnretractedTravelCount"]);
        Assert.Equal(2, longTravel.Evidence["travelMoveCount"]);
        Assert.Equal(0.5, longTravel.Evidence["longUnretractedTravelRatio"]);
        Assert.All(
            result.Recommendations.Where(recommendation => recommendation.Id is "REC001" or "REC007"),
            recommendation =>
            {
                Assert.True(recommendation.IsSuppressed);
                Assert.NotNull(recommendation.SuppressionReason);
            });
        Recommendation policy = Assert.Single(
            result.Recommendations.Where(recommendation => recommendation.Id == "REC-TRAVEL-POLICY"));
        Assert.False(policy.IsSuppressed);
        Assert.Equal([FindingCode.Ret001, FindingCode.Ret007], policy.FindingCodes);
        Assert.Equal(MetricDirection.NoDefinedDirection, policy.ExpectedDirection);
    }

    [Fact]
    public async Task Recovery_imbalance_and_distance_outlier_rules_use_numeric_evidence()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F1800
            G1 E-0.5 F2400
            G0 X1 F9000
            G1 E0.6 F2400
            G1 E-0.5 F2400
            G0 X2 F9000
            G1 E0.6 F2400
            G1 E-2.0 F2400
            G0 X3 F9000
            G1 E2.1 F2400
            """;
        AnalysisOptions options = new()
        {
            RecoveryImbalanceTolerance = 0.05,
            RetractionDistanceOutlierMultiplier = 1.5,
            ShortTravelFindingRatio = 1,
            RetractionMotionRatioThreshold = 100,
        };

        AnalysisResult result = await Analyze(new Analyzer(), gcode, options);

        Finding imbalance = Assert.Single(
            result.Findings.Where(finding => finding.Code == FindingCode.Ret005));
        Assert.InRange(imbalance.Evidence["meanRecoveryDelta"], 0.099999, 0.100001);
        Finding outlier = Assert.Single(
            result.Findings.Where(finding => finding.Code == FindingCode.Ret004));
        Assert.Equal(2, outlier.Evidence["maximumRetractDistance"]);
        Assert.True(outlier.Evidence["maximumToMeanRatio"] >= 1.5);
    }

    [Fact]
    public async Task Frequency_burst_overhead_unpaired_and_rapid_cycle_rules_are_emitted()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F6000
            G1 E-0.8 F6000
            G0 X0.1 F6000
            G1 E0.8 F6000
            G1 E-0.8 F6000
            G0 X0.2 F6000
            G1 E0.8 F6000
            G1 E-0.8 F6000
            G0 X0.3 F6000
            G1 E0.8 F6000
            G1 E-0.8 F6000
            """;
        AnalysisOptions options = new()
        {
            HighFrequencyThreshold = 1,
            BurstFindingMinimumCount = 3,
            RapidCycleFrequencyThreshold = 1,
            RapidCycleShortTravelRatioThreshold = 0.5,
            RetractionMotionRatioThreshold = 1,
        };

        AnalysisResult result = await Analyze(new Analyzer(), gcode, options);

        FindingCode[] expected =
        [
            FindingCode.Ret002,
            FindingCode.Ret003,
            FindingCode.Ret008,
            FindingCode.Ret009,
            FindingCode.Ret010,
        ];
        Assert.All(expected, code =>
            Assert.Contains(result.Findings, finding => finding.Code == code));
        Finding burst = Assert.Single(
            result.Findings.Where(finding => finding.Code == FindingCode.Ret003));
        Assert.NotNull(burst.Region);
        Assert.Equal(0, burst.Region.MinimumX);
        Assert.Equal(0.2, burst.Region.MaximumX);
    }

    [Fact]
    public async Task Layer_concentration_has_an_affected_region()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F1800
            G1 E-0.8 F2400
            G0 X1 F9000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X2 F9000
            G1 E0.8 F2400
            G1 Z0.4 F9000
            G1 X3 E0.2 F1800
            G1 E-0.8 F2400
            G0 X4 F9000
            G1 E0.8 F2400
            """;
        AnalysisOptions options = new()
        {
            LayerConcentrationThreshold = 0.6,
            ShortTravelFindingRatio = 1,
            RetractionMotionRatioThreshold = 100,
        };

        AnalysisResult result = await Analyze(new Analyzer(), gcode, options);
        Finding concentration = Assert.Single(
            result.Findings.Where(finding => finding.Code == FindingCode.Ret006));

        Assert.NotNull(concentration.Region);
        Assert.Equal(concentration.Region.MinimumLayer, concentration.Region.MaximumLayer);
        Assert.Contains(result.Layers, layer =>
            layer.LayerIndex == concentration.Region.MinimumLayer &&
            layer.CompletedRetractions == 2);
        Assert.Equal(2, concentration.Evidence["maximumRetractionsPerLayer"]);
    }

    [Fact]
    public async Task Recommendations_are_structured_and_avoid_prescriptive_claims()
    {
        const string gcode = """
            M83
            G1 X0 E1 F1800
            G1 E-0.8 F2400
            G0 X0.2 F9000
            G1 E0.9 F2400
            """;
        AnalysisOptions options = new()
        {
            ShortTravelFindingRatio = 0,
            RecoveryImbalanceTolerance = 0,
            RetractionMotionRatioThreshold = 0,
        };
        AnalysisResult result = await Analyze(new Analyzer(), gcode, options);

        Assert.NotEmpty(result.Recommendations);
        Assert.All(result.Recommendations, recommendation =>
        {
            Assert.NotEmpty(recommendation.FindingCodes);
            Assert.False(string.IsNullOrWhiteSpace(recommendation.Observation));
            Assert.False(string.IsNullOrWhiteSpace(recommendation.Experiment.Action));
            Assert.False(string.IsNullOrWhiteSpace(recommendation.Experiment.Reason));
            Assert.False(string.IsNullOrWhiteSpace(recommendation.VerificationMetric.Name));
            string combined = string.Join(' ',
                recommendation.Observation,
                recommendation.Experiment.Action,
                recommendation.Experiment.Reason,
                recommendation.TradeOffsAndCaveats);
            Assert.DoesNotContain("set retraction to exactly", combined, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("proves", combined, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("will eliminate", combined, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static Task<AnalysisResult> Analyze(
        Analyzer analyzer,
        string gcode,
        AnalysisOptions? options = null)
    {
        return analyzer.AnalyzeAsync(
            new StringReader(gcode),
            options,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
