using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Cli.Configuration;
using GCode.RetractionAnalyzer.Cli.Output;
using GCode.RetractionAnalyzer.Compare;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Comparison;
using GCode.RetractionAnalyzer.Reporting.Console;
using GCode.RetractionAnalyzer.Reporting.Html;
using GCode.RetractionAnalyzer.Reporting.Json;

namespace GCode.RetractionAnalyzer.Cli.Commands;

public sealed class CompareCommand
{
    private const string ComparisonSchemaVersion = "1.0";
    private readonly Analyzer _analyzer;
    private readonly ComparisonEngine _engine;
    private readonly IComparisonReportWriter _consoleWriter;
    private readonly IComparisonReportWriter _jsonWriter;
    private readonly IComparisonReportWriter _htmlWriter;
    private readonly string _toolVersion;

    public CompareCommand(
        Analyzer? analyzer = null,
        ComparisonEngine? engine = null,
        IComparisonReportWriter? consoleWriter = null,
        IComparisonReportWriter? jsonWriter = null,
        IComparisonReportWriter? htmlWriter = null,
        string? toolVersion = null)
    {
        _analyzer = analyzer ?? new Analyzer();
        _engine = engine ?? new ComparisonEngine();
        _consoleWriter = consoleWriter ?? new ConsoleComparisonReportWriter();
        _jsonWriter = jsonWriter ?? new JsonComparisonReportWriter();
        _htmlWriter = htmlWriter ?? new HtmlComparisonReportWriter();
        _toolVersion = toolVersion ?? GetToolVersion();
    }

    public async Task<int> ExecuteAsync(
        CompareOptions options,
        Stream standardOutput,
        Stream standardError,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        string beforePath;
        string afterPath;
        try
        {
            beforePath = Path.GetFullPath(options.BeforePath);
            afterPath = Path.GetFullPath(options.AfterPath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            await WriteErrorAsync(standardError, $"Invalid comparison input path: {exception.Message}").ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        bool beforeJson = IsJsonPath(beforePath);
        bool afterJson = IsJsonPath(afterPath);
        if (beforeJson != afterJson)
        {
            await WriteErrorAsync(
                standardError,
                "Comparison inputs must both be G-code files or both be saved analysis JSON files.").ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        string? htmlPath = ResolveHtmlPath(options, beforePath, afterPath);
        string? validationError = ValidateOutputPaths(options, beforePath, afterPath, htmlPath);
        if (validationError is not null)
        {
            await WriteErrorAsync(standardError, validationError).ConfigureAwait(false);
            return ExitCodes.ReportFailure;
        }

        ComparisonSnapshot before;
        ComparisonSnapshot after;
        try
        {
            if (beforeJson)
            {
                before = await LoadSnapshotAsync(beforePath, cancellationToken).ConfigureAwait(false);
                after = await LoadSnapshotAsync(afterPath, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                AnalysisOptions normalizedOptions = CreateAnalysisOptions(options);
                before = await AnalyzeSnapshotAsync(
                    beforePath, normalizedOptions, options.Quiet, standardError, cancellationToken).ConfigureAwait(false);
                after = await AnalyzeSnapshotAsync(
                    afterPath, normalizedOptions, options.Quiet, standardError, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (
            exception is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or
                IOException or JsonException or NotSupportedException or ArgumentException or InvalidDataException)
        {
            await WriteErrorAsync(standardError, $"Unable to read comparison input: {exception.Message}").ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        ComparisonResult result;
        try
        {
            result = _engine.Compare(before, after);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            await WriteErrorAsync(standardError, $"Incompatible comparison inputs: {exception.Message}").ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        ComparisonReportModel report = CreateReport(result);
        try
        {
            if (!options.DisableConsole)
            {
                await _consoleWriter.WriteAsync(report, standardOutput, cancellationToken).ConfigureAwait(false);
            }

            if (options.JsonPath is not null)
            {
                await WriteReportFileAsync(
                    _jsonWriter, report, options.JsonPath, options.Overwrite, cancellationToken).ConfigureAwait(false);
            }

            if (htmlPath is not null)
            {
                await WriteReportFileAsync(
                    _htmlWriter, report, htmlPath, options.Overwrite, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            await WriteErrorAsync(standardError, $"Unable to generate comparison report: {exception.Message}").ConfigureAwait(false);
            return ExitCodes.ReportFailure;
        }

        return ExitCodes.Success;
    }

    private async Task<ComparisonSnapshot> AnalyzeSnapshotAsync(
        string path,
        AnalysisOptions options,
        bool quiet,
        Stream standardError,
        CancellationToken cancellationToken)
    {
        await using FileStream input = new(
            path,
            new FileStreamOptions
            {
                Access = FileAccess.Read,
                Mode = FileMode.Open,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            });
        using ProgressRenderer? progress = quiet ? null : new ProgressRenderer(standardError);
        AnalysisResult result = await _analyzer.AnalyzeAsync(
            input, options, progress, cancellationToken).ConfigureAwait(false);
        return ComparisonSnapshot.FromAnalysisResult(Path.GetFileName(path), result);
    }

    private static async Task<ComparisonSnapshot> LoadSnapshotAsync(
        string path,
        CancellationToken cancellationToken)
    {
        await using FileStream input = new(
            path,
            new FileStreamOptions
            {
                Access = FileAccess.Read,
                Mode = FileMode.Open,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            });
        JsonReport? report = await JsonSerializer.DeserializeAsync(
            input, ReportJsonContext.Default.JsonReport, cancellationToken).ConfigureAwait(false);
        if (report is null)
        {
            throw new InvalidDataException("Saved analysis JSON is empty.");
        }

        if (!string.Equals(report.SchemaVersion, JsonReportWriter.SchemaVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported analysis schema '{report.SchemaVersion}'; expected '{JsonReportWriter.SchemaVersion}'.");
        }

        JsonComparisonMetrics metrics = report.Metrics ??
            throw new InvalidDataException("Saved analysis JSON does not contain the comparison metrics required by Phase 7.");
        ValidateMetricContract(metrics);
        ImmutableArray<ComparisonRecommendation> recommendations = report.Recommendations
            .Select(recommendation => new ComparisonRecommendation(
                recommendation.Id,
                recommendation.ExpectedDirection,
                recommendation.IsSuppressed))
            .OrderBy(recommendation => recommendation.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        return new ComparisonSnapshot(
            report.Source.Name,
            report.AnalysisOptions,
            metrics.CompletedRetractions,
            metrics.IncompleteRetractions,
            metrics.MeanRetractionDistance,
            metrics.MeanProtectedTravel,
            metrics.RetractionsPerPrintedMeter,
            metrics.ShortTravelRatio,
            metrics.PeakFrequency,
            metrics.LargestBurstCount,
            metrics.RetractionDistanceOutlierRatio,
            metrics.MeanRecoveryDelta,
            metrics.LayerConcentration,
            metrics.LongUnretractedTravelRatio,
            metrics.ReciprocationRatio,
            metrics.EstimatedPrintTimeSeconds,
            recommendations);
    }

    private static void ValidateMetricContract(JsonComparisonMetrics metrics)
    {
        JsonComparisonMetricUnits units = metrics.Units ??
            throw new InvalidDataException("Saved analysis JSON does not declare comparison metric units.");
        if (units.Counts != "events" || units.Distances != "mm" ||
            units.RetractionsPerPrintedMeter != "events/m" || units.Ratios != "ratio" ||
            units.PeakFrequency != "events/s" || units.Duration != "seconds")
        {
            throw new InvalidDataException("Saved analysis JSON uses unsupported comparison metric units.");
        }

        RequireFiniteNonNegative(metrics.CompletedRetractions, nameof(metrics.CompletedRetractions));
        RequireFiniteNonNegative(metrics.IncompleteRetractions, nameof(metrics.IncompleteRetractions));
        RequireRatio(metrics.ShortTravelRatio, nameof(metrics.ShortTravelRatio));
        RequireFiniteNonNegative(metrics.PeakFrequency, nameof(metrics.PeakFrequency));
        RequireFiniteNonNegative(metrics.LargestBurstCount, nameof(metrics.LargestBurstCount));
        RequireRatio(metrics.LongUnretractedTravelRatio, nameof(metrics.LongUnretractedTravelRatio));
        RequireFiniteNonNegative(metrics.EstimatedPrintTimeSeconds, nameof(metrics.EstimatedPrintTimeSeconds));
    }

    private static void RequireFiniteNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new InvalidDataException($"Saved comparison metric '{name}' is invalid.");
        }
    }

    private static void RequireRatio(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0 || value > 1)
        {
            throw new InvalidDataException($"Saved comparison ratio '{name}' is invalid.");
        }
    }
    private ComparisonReportModel CreateReport(ComparisonResult result) =>
        new(
            ComparisonSchemaVersion,
            _toolVersion,
            result.BeforeSource,
            result.AfterSource,
            result.Deltas.Select(delta => new ComparisonMetricReport(
                delta.Key,
                delta.Label,
                delta.Unit,
                delta.Kind.ToString(),
                delta.Before,
                delta.After,
                delta.AbsoluteDelta,
                delta.RelativeChangePercent,
                delta.PercentagePointDelta)).ToImmutableArray(),
            result.RecommendationVerifications.Select(verification => new ComparisonVerificationReport(
                verification.RecommendationId,
                verification.MetricKey,
                verification.VerificationMetric,
                verification.ExpectedDirection.ToString(),
                verification.Outcome.ToString(),
                verification.Interpretation)).ToImmutableArray(),
            result.TradeOffs);

    private static AnalysisOptions CreateAnalysisOptions(CompareOptions options)
    {
        AnalysisOptions defaults = new();
        return defaults with
        {
            ShortTravelThreshold = options.ShortTravelThreshold ?? defaults.ShortTravelThreshold,
            HighFrequencyThreshold = options.MaximumFrequency ?? defaults.HighFrequencyThreshold,
            HighFrequencyWindowSeconds = options.FrequencyWindowSeconds,
            BurstGap = options.BurstGapMilliseconds is int milliseconds
                ? TimeSpan.FromMilliseconds(milliseconds)
                : defaults.BurstGap,
        };
    }

    private static bool IsJsonPath(string path) =>
        string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase);

    private static string? ResolveHtmlPath(CompareOptions options, string beforePath, string afterPath)
    {
        if (options.DisableHtml)
        {
            return null;
        }

        if (options.HtmlPath is not null)
        {
            return options.HtmlPath;
        }

        string directory = Path.GetDirectoryName(afterPath) ?? string.Empty;
        string fileName = Path.GetFileNameWithoutExtension(beforePath) + "-vs-" +
            Path.GetFileNameWithoutExtension(afterPath) + ".retraction-comparison.html";
        return Path.Combine(directory, fileName);
    }

    private static string? ValidateOutputPaths(
        CompareOptions options,
        string beforePath,
        string afterPath,
        string? htmlPath)
    {
        HashSet<string> outputs = new(StringComparer.OrdinalIgnoreCase);
        foreach (string path in EnumerateOutputPaths(options, htmlPath))
        {
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                return $"Invalid comparison report path '{path}': {exception.Message}";
            }

            if (string.Equals(fullPath, beforePath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fullPath, afterPath, StringComparison.OrdinalIgnoreCase))
            {
                return $"Comparison report path must not overwrite an input file: '{path}'.";
            }

            if (!outputs.Add(fullPath))
            {
                return "Comparison HTML and JSON report paths must be different.";
            }

            if (!options.Overwrite && File.Exists(fullPath))
            {
                return $"Comparison report already exists: '{path}'. Use '--overwrite' to replace it.";
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateOutputPaths(CompareOptions options, string? htmlPath)
    {
        if (options.JsonPath is not null)
        {
            yield return options.JsonPath;
        }

        if (htmlPath is not null)
        {
            yield return htmlPath;
        }
    }

    private static async Task WriteReportFileAsync(
        IComparisonReportWriter writer,
        ComparisonReportModel report,
        string path,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        await using FileStream destination = new(
            Path.GetFullPath(path),
            new FileStreamOptions
            {
                Access = FileAccess.Write,
                Mode = overwrite ? FileMode.Create : FileMode.CreateNew,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous,
            });
        await writer.WriteAsync(report, destination, cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteErrorAsync(Stream destination, string message)
    {
        using StreamWriter writer = new(destination, leaveOpen: true);
        await writer.WriteLineAsync(message).ConfigureAwait(false);
        await writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static string GetToolVersion()
    {
        Version? version = typeof(CompareCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>() is { } informational
                ? Version.TryParse(informational.InformationalVersion.Split('+')[0], out Version? parsed) ? parsed : null
                : typeof(CompareCommand).Assembly.GetName().Version;
        return version?.ToString(3) ?? "0.0.0";
    }
}
