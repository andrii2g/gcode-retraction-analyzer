using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Cli;
using GCode.RetractionAnalyzer.Reporting.Comparison;
using GCode.RetractionAnalyzer.Reporting.Json;
using Xunit;

namespace GCode.RetractionAnalyzer.IntegrationTests;

public sealed class CompareCliIntegrationTests
{
    [Fact]
    public async Task Equivalent_gcode_with_special_names_has_zero_deltas_and_standalone_html()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode compare ");
        try
        {
            string before = Path.Combine(directory.FullName, "béfore #1.gcode");
            string after = Path.Combine(directory.FullName, "after copy.gcode");
            string json = Path.Combine(directory.FullName, "comparison.json");
            string html = Path.Combine(directory.FullName, "comparison.html");
            await File.WriteAllTextAsync(before, SampleGCode, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(after, SampleGCode, TestContext.Current.CancellationToken);

            CliRun run = await RunAsync([
                "compare", before, after, "--json", json, "--html", html,
                "--no-console", "--quiet",
            ]);

            Assert.Equal(ExitCodes.Success, run.ExitCode);
            Assert.Equal(string.Empty, run.StandardError);
            ComparisonReportModel report = await ReadComparisonAsync(json);
            Assert.All(report.ObjectiveDeltas, delta =>
            {
                if (delta.Before is null && delta.After is null)
                {
                    Assert.Null(delta.AbsoluteDelta);
                }
                else
                {
                    Assert.Equal(0, delta.AbsoluteDelta);
                }

                if (delta.PercentagePointDelta is not null)
                {
                    Assert.Equal(0, delta.PercentagePointDelta);
                }
            });
            string htmlText = await File.ReadAllTextAsync(html, TestContext.Current.CancellationToken);
            Assert.Contains("Objective metric deltas", htmlText, StringComparison.Ordinal);
            Assert.Contains("Recommendation interpretation", htmlText, StringComparison.Ordinal);
            Assert.DoesNotContain("src=\"http", htmlText, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Saved_analysis_json_inputs_compare_successfully()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-saved-compare-");
        try
        {
            string beforeGCode = Path.Combine(directory.FullName, "before.gcode");
            string afterGCode = Path.Combine(directory.FullName, "after.gcode");
            string beforeJson = Path.Combine(directory.FullName, "before.analysis.json");
            string afterJson = Path.Combine(directory.FullName, "after.analysis.json");
            string comparisonJson = Path.Combine(directory.FullName, "result.json");
            await File.WriteAllTextAsync(beforeGCode, SampleGCode, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(afterGCode, ChangedGCode, TestContext.Current.CancellationToken);
            Assert.Equal(ExitCodes.Success, (await RunAsync([
                "analyze", beforeGCode, "--json", beforeJson, "--no-html", "--no-console", "--quiet",
            ])).ExitCode);
            Assert.Equal(ExitCodes.Success, (await RunAsync([
                "analyze", afterGCode, "--json", afterJson, "--no-html", "--no-console", "--quiet",
            ])).ExitCode);

            CliRun run = await RunAsync([
                "compare", beforeJson, afterJson, "--json", comparisonJson,
                "--no-html", "--no-console", "--quiet",
            ]);

            Assert.Equal(ExitCodes.Success, run.ExitCode);
            ComparisonReportModel comparison = await ReadComparisonAsync(comparisonJson);
            Assert.Equal("before.gcode", comparison.BeforeSource);
            Assert.Equal("after.gcode", comparison.AfterSource);
            Assert.NotEmpty(comparison.ObjectiveDeltas);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Unsupported_saved_schema_is_an_input_failure()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-schema-compare-");
        try
        {
            string gcode = Path.Combine(directory.FullName, "model.gcode");
            string validJson = Path.Combine(directory.FullName, "valid.analysis.json");
            string invalidJson = Path.Combine(directory.FullName, "invalid.analysis.json");
            await File.WriteAllTextAsync(gcode, SampleGCode, TestContext.Current.CancellationToken);
            Assert.Equal(ExitCodes.Success, (await RunAsync([
                "analyze", gcode, "--json", validJson, "--no-html", "--no-console", "--quiet",
            ])).ExitCode);
            string json = await File.ReadAllTextAsync(validJson, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(
                invalidJson,
                json.Replace("\"schemaVersion\": \"1.0\"", "\"schemaVersion\": \"2.0\"", StringComparison.Ordinal),
                TestContext.Current.CancellationToken);

            CliRun run = await RunAsync([
                "compare", validJson, invalidJson, "--no-html", "--quiet",
            ]);

            Assert.Equal(ExitCodes.InputFailure, run.ExitCode);
            Assert.Contains("Unsupported analysis schema", run.StandardError, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Mixed_gcode_and_json_inputs_are_rejected()
    {
        CliRun run = await RunAsync(["compare", "before.gcode", "after.json", "--no-html", "--quiet"]);

        Assert.Equal(ExitCodes.InputFailure, run.ExitCode);
        Assert.Contains("must both be", run.StandardError, StringComparison.Ordinal);
    }

    private static async Task<ComparisonReportModel> ReadComparisonAsync(string path)
    {
        await using FileStream stream = File.OpenRead(path);
        return (await JsonSerializer.DeserializeAsync(
            stream,
            ReportJsonContext.Default.ComparisonReportModel,
            TestContext.Current.CancellationToken))!;
    }

    private static async Task<CliRun> RunAsync(IReadOnlyList<string> arguments)
    {
        await using MemoryStream output = new();
        await using MemoryStream error = new();
        int exitCode = await new CliApplication().RunAsync(
            arguments, output, error, TestContext.Current.CancellationToken);
        return new CliRun(
            exitCode,
            Encoding.UTF8.GetString(output.ToArray()),
            Encoding.UTF8.GetString(error.ToArray()));
    }

    private const string SampleGCode = """
        G90
        M83
        G1 X0 Y0 Z0.2 E1 F1800
        G1 E-0.8 F2400
        G0 X0.2 F9000
        G1 E0.8 F2400
        G1 E-0.8 F2400
        G0 X0.9 F9000
        G1 E0.8 F2400
        """;

    private const string ChangedGCode = """
        G90
        M83
        G1 X0 Y0 Z0.2 E1 F1800
        G1 E-0.8 F2400
        G0 X5 F9000
        G1 E0.8 F2400
        """;

    private sealed record CliRun(int ExitCode, string StandardOutput, string StandardError);
}
