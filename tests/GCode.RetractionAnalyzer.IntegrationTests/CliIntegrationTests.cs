using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Cli;
using GCode.RetractionAnalyzer.Cli.Commands;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Json;
using Xunit;

namespace GCode.RetractionAnalyzer.IntegrationTests;

public sealed class CliIntegrationTests
{
    [Fact]
    public async Task Analyze_writes_deterministic_json_for_special_filename()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode analyzer ");
        try
        {
            string input = Path.Combine(directory.FullName, "mødél #1.gcode");
            string firstJson = Path.Combine(directory.FullName, "first report.json");
            string secondJson = Path.Combine(directory.FullName, "second report.json");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);
            CliApplication application = new();

            CliRun first = await RunCurrent(
                application,
                ["analyze", input, "--json", firstJson, "--quiet", "--no-html"]);
            CliRun second = await RunCurrent(
                application,
                ["analyze", input, "--json", secondJson, "--quiet", "--no-html"]);

            Assert.Equal(ExitCodes.Success, first.ExitCode);
            Assert.Equal(ExitCodes.Success, second.ExitCode);
            Assert.Equal(
                await File.ReadAllBytesAsync(firstJson, TestContext.Current.CancellationToken),
                await File.ReadAllBytesAsync(secondJson, TestContext.Current.CancellationToken));
            Assert.Contains("Completed retractions: 2", first.StandardOutput, StringComparison.Ordinal);
            Assert.Equal(string.Empty, first.StandardError);

            await using FileStream jsonStream = File.OpenRead(firstJson);
            JsonReport? report = await JsonSerializer.DeserializeAsync(
                jsonStream,
                ReportJsonContext.Default.JsonReport,
                TestContext.Current.CancellationToken);
            Assert.NotNull(report);
            Assert.Equal("mødél #1.gcode", report.Source.Name);
            Assert.Equal(1, report.AnalysisOptions.ShortTravelThreshold);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Analyze_command_writes_html_for_every_committed_sample()
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string[] samples = Directory.GetFiles(Path.Combine(repositoryRoot, "samples"), "*.gcode");
        Assert.NotEmpty(samples);
        CliApplication application = new();
        DirectoryInfo outputDirectory = Directory.CreateTempSubdirectory("gcode-html-samples-");

        try
        {
            foreach (string sample in samples)
            {
                string htmlPath = Path.Combine(
                    outputDirectory.FullName,
                    Path.GetFileNameWithoutExtension(sample) + ".html");
                CliRun run = await RunCurrent(
                    application,
                    ["analyze", sample, "--html", htmlPath, "--quiet", "--no-console"]);
                Assert.True(
                    run.ExitCode == ExitCodes.Success,
                    $"Sample '{Path.GetFileName(sample)}' failed: {run.StandardError}");
                Assert.True(File.Exists(htmlPath));
            }
        }
        finally
        {
            Directory.Delete(outputDirectory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Analyze_writes_default_standalone_html_next_to_input()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-cli-default-html-");
        try
        {
            string input = Path.Combine(directory.FullName, "model.gcode");
            string expectedHtml = Path.Combine(directory.FullName, "model.retraction-analysis.html");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);

            CliRun run = await RunCurrent(
                new CliApplication(),
                ["analyze", input, "--quiet", "--no-console"]);

            Assert.Equal(ExitCodes.Success, run.ExitCode);
            Assert.True(File.Exists(expectedHtml));
            string html = await File.ReadAllTextAsync(
                expectedHtml,
                TestContext.Current.CancellationToken);
            Assert.Contains("<!doctype html>", html, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }
    [Fact]
    public async Task Invalid_input_report_and_policy_conditions_have_distinct_exit_codes()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-cli-exits-");
        try
        {
            string input = Path.Combine(directory.FullName, "model.gcode");
            string existing = Path.Combine(directory.FullName, "existing.json");
            string htmlPath = Path.Combine(directory.FullName, "interactive report.html");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(existing, "keep", TestContext.Current.CancellationToken);
            CliApplication application = new();

            CliRun invalid = await RunCurrent(application, ["analyze", input, "--frequency-window", "2"]);
            CliRun missing = await RunCurrent(application, ["analyze", Path.Combine(directory.FullName, "missing.gcode")]);
            CliRun report = await RunCurrent(application, ["analyze", input, "--json", existing, "--quiet"]);
            CliRun policy = await RunCurrent(application,
                ["analyze", input, "--max-frequency", "0", "--quiet", "--no-console", "--no-html"]);
            CliRun severity = await RunCurrent(application,
                ["analyze", input, "--fail-on", "warning", "--quiet", "--no-console", "--no-html"]);
            CliRun collision = await RunCurrent(application,
                ["analyze", input, "--json", input, "--overwrite", "--quiet"]);
            CliRun html = await RunCurrent(application, ["analyze", input, "--html", htmlPath, "--quiet", "--no-console"]);

            Assert.Equal(ExitCodes.InvalidArguments, invalid.ExitCode);
            Assert.Equal(ExitCodes.InputFailure, missing.ExitCode);
            Assert.Equal(ExitCodes.ReportFailure, report.ExitCode);
            Assert.Equal("keep", await File.ReadAllTextAsync(existing, TestContext.Current.CancellationToken));
            Assert.Equal(ExitCodes.PolicyFailure, policy.ExitCode);
            Assert.Equal(ExitCodes.PolicyFailure, severity.ExitCode);
            Assert.Equal(ExitCodes.ReportFailure, collision.ExitCode);
            Assert.Equal(SampleGCode, await File.ReadAllTextAsync(
                input,
                TestContext.Current.CancellationToken));
            Assert.Equal(ExitCodes.Success, html.ExitCode);
            Assert.Equal(string.Empty, html.StandardError);
            string htmlText = await File.ReadAllTextAsync(
                htmlPath,
                TestContext.Current.CancellationToken);
            Assert.Contains("<!doctype html>", htmlText, StringComparison.Ordinal);
            Assert.Contains("id=\"spatial-chart\"", htmlText, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Overwrite_and_full_option_mapping_are_supported()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-cli-options-");
        try
        {
            string input = Path.Combine(directory.FullName, "model.gcode");
            string json = Path.Combine(directory.FullName, "report.json");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(json, "old", TestContext.Current.CancellationToken);

            CliRun run = await RunCurrent(
                new CliApplication(),
                [
                    "analyze", input,
                    "--json", json,
                    "--overwrite",
                    "--no-console",
                    "--quiet",
                    "--short-travel", "0.25",
                    "--max-frequency", "100",
                    "--frequency-window", "5",
                    "--burst-gap-ms", "125",
                    "--fail-on", "critical",
                    "--no-html",
                ]);

            Assert.Equal(ExitCodes.Success, run.ExitCode);
            await using FileStream jsonStream = File.OpenRead(json);
            JsonReport? report = await JsonSerializer.DeserializeAsync(
                jsonStream,
                ReportJsonContext.Default.JsonReport,
                TestContext.Current.CancellationToken);
            Assert.NotNull(report);
            Assert.Equal(0.25, report.AnalysisOptions.ShortTravelThreshold);
            Assert.Equal(100, report.AnalysisOptions.HighFrequencyThreshold);
            Assert.Equal(5, report.AnalysisOptions.HighFrequencyWindowSeconds);
            Assert.Equal(TimeSpan.FromMilliseconds(125), report.AnalysisOptions.BurstGap);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Pre_cancelled_analysis_is_graceful()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-cli-cancel-");
        try
        {
            string input = Path.Combine(directory.FullName, "model.gcode");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();

            CliRun run = await Run(
                new CliApplication(),
                ["analyze", input, "--quiet", "--no-html"],
                cancellation.Token);

            Assert.Equal(ExitCodes.InputFailure, run.ExitCode);
            Assert.Contains("cancelled", run.StandardError, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Exception", run.StandardError, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task Help_and_missing_command_are_handled_without_exceptions()
    {
        CliRun help = await RunCurrent(new CliApplication(), ["--help"]);
        CliRun commandHelp = await RunCurrent(new CliApplication(), ["analyze", "-h"]);
        CliRun missing = await RunCurrent(new CliApplication(), []);

        Assert.Equal(ExitCodes.Success, help.ExitCode);
        Assert.Contains("Usage:", help.StandardOutput, StringComparison.Ordinal);
        Assert.Equal(ExitCodes.Success, commandHelp.ExitCode);
        Assert.Contains("Usage:", commandHelp.StandardOutput, StringComparison.Ordinal);
        Assert.Equal(ExitCodes.InvalidArguments, missing.ExitCode);
        Assert.Contains("Missing command", missing.StandardError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unexpected_writer_defect_uses_internal_failure_exit_code()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("gcode-cli-internal-");
        try
        {
            string input = Path.Combine(directory.FullName, "model.gcode");
            await File.WriteAllTextAsync(input, SampleGCode, TestContext.Current.CancellationToken);
            AnalyzeCommand command = new(consoleWriter: new ThrowingReportWriter());

            CliRun run = await RunCurrent(
                new CliApplication(command),
                ["analyze", input, "--quiet"]);

            Assert.Equal(ExitCodes.UnexpectedFailure, run.ExitCode);
            Assert.Contains("Unexpected internal failure", run.StandardError, StringComparison.Ordinal);
            Assert.DoesNotContain("stack", run.StandardError, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory.FullName, recursive: true);
        }
    }
    private static Task<CliRun> RunCurrent(
        CliApplication application,
        IReadOnlyList<string> arguments)
    {
        return Run(application, arguments, TestContext.Current.CancellationToken);
    }

    private static async Task<CliRun> Run(
        CliApplication application,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        await using MemoryStream standardOutput = new();
        await using MemoryStream standardError = new();
        int exitCode = await application.RunAsync(
            arguments,
            standardOutput,
            standardError,
            cancellationToken);
        return new CliRun(
            exitCode,
            Encoding.UTF8.GetString(standardOutput.ToArray()),
            Encoding.UTF8.GetString(standardError.ToArray()));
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

    private sealed record CliRun(
        int ExitCode,
        string StandardOutput,
        string StandardError);

    private sealed class ThrowingReportWriter : IReportWriter
    {
        public ValueTask WriteAsync(
            AnalysisResult result,
            ReportMetadata metadata,
            Stream destination,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Synthetic writer defect.");
        }
    }
}
