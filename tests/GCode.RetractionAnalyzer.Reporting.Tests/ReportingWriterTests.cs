using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Console;
using GCode.RetractionAnalyzer.Reporting.Json;
using Xunit;

namespace GCode.RetractionAnalyzer.Reporting.Tests;

public sealed class ReportingWriterTests
{
    [Fact]
    public async Task Json_report_is_deterministic_source_generated_and_round_trips()
    {
        AnalysisResult result = await AnalyzeShortTravels();
        ReportMetadata metadata = new("model ü with spaces.gcode", 321, "1.2.3");
        JsonReportWriter writer = new();
        await using MemoryStream first = new();
        await using MemoryStream second = new();

        await writer.WriteAsync(
            result,
            metadata,
            first,
            TestContext.Current.CancellationToken);
        await writer.WriteAsync(
            result,
            metadata,
            second,
            TestContext.Current.CancellationToken);

        Assert.Equal(first.ToArray(), second.ToArray());
        JsonReport? report = JsonSerializer.Deserialize(
            first.ToArray(),
            ReportJsonContext.Default.JsonReport);
        Assert.NotNull(report);
        Assert.Equal("1.0", report.SchemaVersion);
        Assert.Equal("1.2.3", report.ToolVersion);
        Assert.Equal(metadata.SourceName, report.Source.Name);
        Assert.Equal(4, report.Summary.CompletedRetractions);
        Assert.Equal(result.Layers.Length, report.Layers.Length);
        Assert.Equal(result.Frequency.Bursts.Length, report.Bursts.Length);
        Assert.Equal(result.Visualization.Scatter.Length, report.Visualization.Scatter.Length);
        Assert.All(report.Findings, finding =>
            Assert.Equal(
                finding.Evidence.OrderBy(item => item.Name, StringComparer.Ordinal),
                finding.Evidence));
    }

    [Fact]
    public async Task Console_report_is_deterministic_and_includes_findings()
    {
        AnalysisResult result = await AnalyzeShortTravels();
        ReportMetadata metadata = new("special model #1.gcode", null, "1.0.0");
        ConsoleReportWriter writer = new();
        await using MemoryStream first = new();
        await using MemoryStream second = new();

        await writer.WriteAsync(result, metadata, first, TestContext.Current.CancellationToken);
        await writer.WriteAsync(result, metadata, second, TestContext.Current.CancellationToken);

        string firstText = Encoding.UTF8.GetString(first.ToArray());
        Assert.Equal(first.ToArray(), second.ToArray());
        Assert.Contains(metadata.SourceName, firstText, StringComparison.Ordinal);
        Assert.Contains("Completed retractions: 4", firstText, StringComparison.Ordinal);
        Assert.Contains("Findings", firstText, StringComparison.Ordinal);
        Assert.DoesNotContain("\r\n", firstText, StringComparison.Ordinal);
    }

    private static Task<AnalysisResult> AnalyzeShortTravels()
    {
        const string gcode = """
            G90
            M83
            G1 X0 Y0 Z0.2 E1 F1800
            G1 E-0.8 F2400
            G0 X0.2 F9000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X0.9 F9000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X2.2 F9000
            G1 E0.8 F2400
            G1 E-0.8 F2400
            G0 X6.2 F9000
            G1 E0.8 F2400
            """;
        return new Analyzer().AnalyzeAsync(
            new StringReader(gcode),
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
