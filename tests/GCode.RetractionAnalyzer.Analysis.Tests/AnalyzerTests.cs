using System.Collections.Immutable;
using System.Text;
using GCode.RetractionAnalyzer.Analysis.Visualization;
using Xunit;

namespace GCode.RetractionAnalyzer.Analysis.Tests;

public sealed class AnalyzerTests
{
    [Fact]
    public async Task Hand_calculated_short_travels_produce_exact_metrics()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F600
            G1 E-0.8 F2400
            G0 X0.2 Y0 F6000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X0.9 Y0 F6000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X2.2 Y0 F6000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X6.2 Y0 F6000
            G1 E0.8 F2400
            """;
        Analyzer analyzer = new();

        AnalysisResult result = await analyzer.AnalyzeAsync(
            new StringReader(gcode),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(15, result.ParsedLines);
        Assert.Equal(15, result.RecognizedCommands);
        Assert.Equal(4, result.Retractions.CompletedCount);
        Assert.Equal(0, result.Retractions.IncompleteCount);
        AssertClose(3.2, result.Retractions.RetractDistance.Sum);
        AssertClose(0.8, result.Retractions.RetractDistance.Mean!.Value);
        AssertClose(6.2, result.Retractions.ProtectedTravel.Sum);
        AssertClose(1.55, result.Retractions.ProtectedTravel.Mean!.Value);
        Assert.Equal(2, result.Retractions.ShortTravelCounts[1]);
        Assert.Equal([1L, 1L, 1L, 1L, 0L, 0L, 0L, 0L],
            result.Retractions.ProtectedTravelHistogram.Counts);
        AssertClose(1, result.Extrusion.PositiveExtrudedFilament);
        AssertClose(3.2, result.Extrusion.BackwardRetractionMovement);
        AssertClose(3.2, result.Extrusion.RecoveryMovement);
        AssertClose(6.4, result.Extrusion.ReciprocatingMovement);
        AssertClose(6.2, result.Travel.TravelXYDistance);
        Assert.Null(result.Retractions.RetractionsPerPrintedMeter);
        Assert.Single(result.Layers);
        Assert.Equal(4, result.Layers[0].CompletedRetractions);
        Assert.Equal(2, result.Layers[0].ShortTravelRetractions);
        AssertClose(1, result.Options.ShortTravelThreshold);
        Assert.Equal(4, result.Visualization.Scatter.Length);
        Assert.Equal(4, result.Visualization.Spatial.Length);
    }

    [Fact]
    public async Task Parse_diagnostic_retention_is_capped_without_changing_exact_count()
    {
        StringBuilder input = new();
        for (int index = 0; index < 10; index++)
        {
            input.AppendLine("G1 Xnot-a-number");
        }

        AnalysisOptions options = new() { MaximumParseIssues = 2 };
        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            new StringReader(input.ToString()),
            options,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.ParseIssueCount > result.ParseIssues.Length);
        Assert.Equal(2, result.ParseIssues.Length);
    }

    [Fact]
    public async Task Visualization_sampling_is_capped_deterministic_and_metric_independent()
    {
        string gcode = CreateRetractionCycles(100);
        AnalysisOptions options = new()
        {
            ScatterPointCap = 5,
            SpatialPointCap = 7,
            TimelinePointCap = 6,
            QuantileSampleCapacity = 16,
        };
        Analyzer analyzer = new();

        AnalysisResult first = await analyzer.AnalyzeAsync(
            new StringReader(gcode),
            options,
            cancellationToken: TestContext.Current.CancellationToken);
        AnalysisResult second = await analyzer.AnalyzeAsync(
            new StringReader(gcode),
            options,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(100, first.Retractions.CompletedCount);
        Assert.Equal(5, first.Visualization.Scatter.Length);
        Assert.Equal(7, first.Visualization.Spatial.Length);
        Assert.Equal(6, first.Visualization.Timeline.Length);
        Assert.Equal(
            first.Visualization.Scatter.Select(point => point.SequenceId),
            second.Visualization.Scatter.Select(point => point.SequenceId));
        Assert.Equal(1, first.Visualization.Scatter[0].SequenceId);
        Assert.Equal(100, first.Visualization.Scatter[^1].SequenceId);
        Assert.Equal(100, first.Retractions.RetractDistance.Count);
        Assert.Equal(16, first.Retractions.RetractDistanceQuantiles.SampleCount);
    }

    [Fact]
    public async Task Frequency_windows_and_bursts_use_estimated_timestamps()
    {
        string gcode = CreateRetractionCycles(3);
        AnalysisOptions options = new()
        {
            BurstGap = TimeSpan.FromMilliseconds(250),
        };

        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            new StringReader(gcode),
            options,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertClose(3, result.Frequency.PeakOneSecond);
        Assert.Single(result.Frequency.Bursts);
        Assert.Equal(3, result.Frequency.Bursts[0].Count);
    }

    [Fact]
    public async Task Outstanding_debt_at_eof_is_reported()
    {
        const string gcode = """
            M83
            G1 E-0.8 F2400
            G0 X10 F6000
            """;

        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            new StringReader(gcode),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, result.Retractions.CompletedCount);
        Assert.Equal(1, result.Retractions.IncompleteCount);
        AssertClose(0.8, result.Extrusion.BackwardRetractionMovement);
    }

    [Fact]
    public async Task Retractions_per_printed_meter_uses_positive_extrusion_xy_path()
    {
        StringBuilder input = new("G91\nM83\n");
        for (int index = 0; index < 1000; index++)
        {
            input.AppendLine("G1 X1 E0.01 F6000");
        }

        input.AppendLine("G1 E-0.8 F2400");
        input.AppendLine("G1 E0.8 F2400");

        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            new StringReader(input.ToString()),
            cancellationToken: TestContext.Current.CancellationToken);

        AssertClose(1000, result.Travel.PrintingXYDistance);
        AssertClose(1, result.Retractions.RetractionsPerPrintedMeter!.Value);
    }

    [Fact]
    public async Task Progress_reports_without_a_second_pass()
    {
        CaptureProgress progress = new();
        AnalysisOptions options = new() { ProgressIntervalLines = 2 };

        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            new StringReader("G90\nM83\nG1 X1 E1 F600\n"),
            options,
            progress,
            TestContext.Current.CancellationToken);

        Assert.Equal(3, result.ParsedLines);
        Assert.True(progress.Values.Count >= 2);
        Assert.Equal(3, progress.Values[^1].ParsedLines);
        Assert.Null(progress.Values[^1].FractionComplete);
    }

    private static string CreateRetractionCycles(int count)
    {
        StringBuilder input = new("G90\nM83\nG1 X0 Y0 Z0.2 E1 F6000\n");
        for (int index = 0; index < count; index++)
        {
            input.AppendLine("G1 E-0.8 F6000");
            input.AppendLine($"G0 X{index + 1} F6000");
            input.AppendLine("G1 E0.8 F6000");
        }

        return input.ToString();
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-8, expected + 1e-8);
    }

    private sealed class CaptureProgress : IProgress<AnalysisProgress>
    {
        public List<AnalysisProgress> Values { get; } = [];

        public void Report(AnalysisProgress value)
        {
            Values.Add(value);
        }
    }
}
