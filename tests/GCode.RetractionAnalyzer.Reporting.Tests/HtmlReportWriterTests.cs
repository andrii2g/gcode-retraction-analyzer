using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Reporting.Html;
using GCode.RetractionAnalyzer.Reporting.Json;
using Xunit;

namespace GCode.RetractionAnalyzer.Reporting.Tests;

public sealed class HtmlReportWriterTests
{
    [Fact]
    public async Task Report_is_standalone_deterministic_and_script_breakout_safe()
    {
        AnalysisResult result = await Analyze(CreateCycles(4));
        const string hostileName = "</script><img src=x onerror=alert(1)> model.gcode";
        ReportMetadata metadata = new(hostileName, 456, "1.2.3");
        HtmlReportWriter writer = new();
        await using MemoryStream first = new();
        await using MemoryStream second = new();

        await writer.WriteAsync(result, metadata, first, TestContext.Current.CancellationToken);
        await writer.WriteAsync(result, metadata, second, TestContext.Current.CancellationToken);

        Assert.Equal(first.ToArray(), second.ToArray());
        string html = Encoding.UTF8.GetString(first.ToArray());
        Assert.StartsWith("<!doctype html>", html, StringComparison.Ordinal);
        Assert.Contains("Content-Security-Policy", html, StringComparison.Ordinal);
        Assert.Contains("prefers-color-scheme", html, StringComparison.Ordinal);
        Assert.Contains("id=\"report-data\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script src", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link ", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(hostileName, html, StringComparison.Ordinal);
        Assert.DoesNotContain("</script><img", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;/script&gt;&lt;img", html, StringComparison.Ordinal);
        Assert.Contains("\\u003C/script\\u003E", html, StringComparison.Ordinal);

        HtmlReportModel model = DeserializeEmbeddedModel(html);
        Assert.Equal(hostileName, model.Source.Name);
        Assert.Equal(4, model.ObservedCompletedEpisodes);
        Assert.Equal(result.Findings.Length, model.Findings.Length);
        Assert.Equal(result.ThresholdSimulation.Caveat, model.ThresholdSimulation.Caveat);
    }

    [Fact]
    public async Task Zero_retraction_report_is_valid_and_has_empty_charts()
    {
        AnalysisResult result = await Analyze("G90\nM83\nG0 X10 Y10 F6000\n");
        await using MemoryStream output = new();

        await new HtmlReportWriter().WriteAsync(
            result,
            new ReportMetadata("zero.gcode", 25, "1.0.0"),
            output,
            TestContext.Current.CancellationToken);

        string html = Encoding.UTF8.GetString(output.ToArray());
        HtmlReportModel model = DeserializeEmbeddedModel(html);
        Assert.Equal(0, model.Kpis.CompletedRetractions);
        Assert.Empty(model.RetractionsPerLayer.Points);
        Assert.Empty(model.FrequencyTimeline.Events);
        Assert.Empty(model.RetractionScatter.Points);
        Assert.Empty(model.SpatialRetractions.Points);
        Assert.Contains("No data in the selected range", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Large_event_set_embeds_only_configured_bounded_chart_samples()
    {
        AnalysisOptions options = new()
        {
            TimelinePointCap = 7,
            ScatterPointCap = 5,
            SpatialPointCap = 6,
            QuantileSampleCapacity = 16,
        };
        AnalysisResult result = await Analyze(CreateCycles(250), options);
        await using MemoryStream output = new();

        await new HtmlReportWriter().WriteAsync(
            result,
            new ReportMetadata("large.gcode", 100_000, "1.0.0"),
            output,
            TestContext.Current.CancellationToken);

        HtmlReportModel model = DeserializeEmbeddedModel(
            Encoding.UTF8.GetString(output.ToArray()));
        Assert.Equal(250, model.ObservedCompletedEpisodes);
        Assert.Equal(7, model.FrequencyTimeline.Events.Length);
        Assert.Equal(5, model.RetractionScatter.Points.Length);
        Assert.Equal(6, model.SpatialRetractions.Points.Length);
        Assert.True(model.FrequencyTimeline.IsSampled);
        Assert.True(model.RetractionScatter.IsSampled);
        Assert.True(model.SpatialRetractions.IsSampled);
        Assert.InRange(output.Length, 1, 500_000);
    }

    private static HtmlReportModel DeserializeEmbeddedModel(string html)
    {
        const string opening = "<script id=\"report-data\" type=\"application/json\">";
        int start = html.IndexOf(opening, StringComparison.Ordinal);
        Assert.True(start >= 0);
        start += opening.Length;
        int end = html.IndexOf("</script>", start, StringComparison.Ordinal);
        Assert.True(end > start);
        string json = html[start..end];
        HtmlReportModel? model = JsonSerializer.Deserialize(
            json,
            ReportJsonContext.Default.HtmlReportModel);
        return Assert.IsType<HtmlReportModel>(model);
    }

    private static Task<AnalysisResult> Analyze(
        string gcode,
        AnalysisOptions? options = null)
    {
        return new Analyzer().AnalyzeAsync(
            new StringReader(gcode),
            options,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    private static string CreateCycles(int count)
    {
        StringBuilder builder = new("G90\nM83\nG1 X0 Y0 Z0.2 E1 F6000\n");
        for (int index = 0; index < count; index++)
        {
            builder.AppendLine("G1 E-0.8 F6000");
            builder.AppendLine($"G0 X{(index + 1) * 0.2:F1} F6000");
            builder.AppendLine("G1 E0.8 F6000");
        }

        return builder.ToString();
    }
}
