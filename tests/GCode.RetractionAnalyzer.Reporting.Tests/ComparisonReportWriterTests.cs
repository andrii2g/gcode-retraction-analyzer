using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Comparison;
using GCode.RetractionAnalyzer.Reporting.Console;
using GCode.RetractionAnalyzer.Reporting.Html;
using GCode.RetractionAnalyzer.Reporting.Json;
using Xunit;

namespace GCode.RetractionAnalyzer.Reporting.Tests;

public sealed class ComparisonReportWriterTests
{
    [Fact]
    public async Task Console_separates_objective_deltas_from_interpretation()
    {
        string output = await WriteAsync(new ConsoleComparisonReportWriter(), CreateReport());

        Assert.Contains("Objective metric deltas", output, StringComparison.Ordinal);
        Assert.Contains("Recommendation interpretation", output, StringComparison.Ordinal);
        Assert.Contains("-11.8 percentage points", output, StringComparison.Ordinal);
        Assert.True(
            output.IndexOf("Objective metric deltas", StringComparison.Ordinal) <
            output.IndexOf("Recommendation interpretation", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Json_is_deterministic_and_round_trips()
    {
        ComparisonReportModel report = CreateReport();
        string first = await WriteAsync(new JsonComparisonReportWriter(), report);
        string second = await WriteAsync(new JsonComparisonReportWriter(), report);

        Assert.Equal(first, second);
        ComparisonReportModel? roundTrip = JsonSerializer.Deserialize(
            first, ReportJsonContext.Default.ComparisonReportModel);
        Assert.NotNull(roundTrip);
        Assert.Equal(report.SchemaVersion, roundTrip.SchemaVersion);
        Assert.Equal(report.ToolVersion, roundTrip.ToolVersion);
        Assert.Equal(report.BeforeSource, roundTrip.BeforeSource);
        Assert.Equal(report.AfterSource, roundTrip.AfterSource);
        Assert.Equal(report.ObjectiveDeltas, roundTrip.ObjectiveDeltas);
        Assert.Equal(report.RecommendationInterpretation, roundTrip.RecommendationInterpretation);
        Assert.Equal(report.TradeOffs, roundTrip.TradeOffs);
    }

    [Fact]
    public async Task Html_is_standalone_encoded_and_separates_sections()
    {
        ComparisonReportModel report = CreateReport() with
        {
            BeforeSource = "<script>alert(1)</script>.gcode",
        };
        string html = await WriteAsync(new HtmlComparisonReportWriter(), report);

        Assert.Contains("<!doctype html>", html, StringComparison.Ordinal);
        Assert.Contains("Objective metric deltas", html, StringComparison.Ordinal);
        Assert.Contains("Recommendation interpretation", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("src=\"http", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"http", html, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string> WriteAsync(
        IComparisonReportWriter writer,
        ComparisonReportModel report)
    {
        await using MemoryStream stream = new();
        await writer.WriteAsync(report, stream, TestContext.Current.CancellationToken);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static ComparisonReportModel CreateReport() =>
        new(
            "1.0",
            "1.0.0",
            "before.gcode",
            "after.gcode",
            [
                new ComparisonMetricReport(
                    "shortTravelRatio", "Short-travel retraction ratio", "ratio", "Ratio",
                    0.207, 0.089, -0.118, -57.005, -11.8),
            ],
            [
                new ComparisonVerificationReport(
                    "REC001", "shortTravelRatio", "Short-travel retraction ratio",
                    "Lower", "Improved", "Moved in the expected direction."),
            ],
            ImmutableArray<string>.Empty);
}
