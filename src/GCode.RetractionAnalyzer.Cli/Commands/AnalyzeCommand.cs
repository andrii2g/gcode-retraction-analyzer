using System.Reflection;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Cli.Configuration;
using GCode.RetractionAnalyzer.Cli.Output;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Console;
using GCode.RetractionAnalyzer.Reporting.Html;
using GCode.RetractionAnalyzer.Reporting.Json;
using DomainAnalysisOptions = GCode.RetractionAnalyzer.Analysis.AnalysisOptions;

namespace GCode.RetractionAnalyzer.Cli.Commands;

public sealed class AnalyzeCommand
{
    private readonly Analyzer _analyzer;
    private readonly IReportWriter _consoleWriter;
    private readonly IReportWriter _jsonWriter;
    private readonly IReportWriter _htmlWriter;
    private readonly string _toolVersion;

    public AnalyzeCommand(
        Analyzer? analyzer = null,
        IReportWriter? consoleWriter = null,
        IReportWriter? jsonWriter = null,
        IReportWriter? htmlWriter = null,
        string? toolVersion = null)
    {
        _analyzer = analyzer ?? new Analyzer();
        _consoleWriter = consoleWriter ?? new ConsoleReportWriter();
        _jsonWriter = jsonWriter ?? new JsonReportWriter();
        _htmlWriter = htmlWriter ?? new HtmlReportWriter();
        _toolVersion = toolVersion ?? GetToolVersion();
    }

    public async Task<int> ExecuteAsync(
        AnalyzeOptions options,
        Stream standardOutput,
        Stream standardError,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        string inputFullPath;
        try
        {
            inputFullPath = Path.GetFullPath(options.InputPath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            await WriteErrorAsync(standardError, $"Invalid input path: {exception.Message}").ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        string? htmlPath = ResolveHtmlPath(options, inputFullPath);
        string? outputValidationError = ValidateOutputPaths(options, inputFullPath, htmlPath);
        if (outputValidationError is not null)
        {
            await WriteErrorAsync(standardError, outputValidationError).ConfigureAwait(false);
            return ExitCodes.ReportFailure;
        }


        AnalysisResult result;
        long sourceLength;
        try
        {
            await using FileStream input = new(
                inputFullPath,
                new FileStreamOptions
                {
                    Access = FileAccess.Read,
                    Mode = FileMode.Open,
                    Share = FileShare.Read,
                    Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
                });
            sourceLength = input.Length;
            DomainAnalysisOptions analysisOptions = CreateAnalysisOptions(options);
            using ProgressRenderer? progress = options.Quiet
                ? null
                : new ProgressRenderer(standardError);
            result = await _analyzer.AnalyzeAsync(
                input,
                analysisOptions,
                progress,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (
            exception is FileNotFoundException or
                DirectoryNotFoundException or
                UnauthorizedAccessException or
                IOException or
                NotSupportedException or
                ArgumentException)
        {
            await WriteErrorAsync(
                standardError,
                $"Unable to read input '{options.InputPath}': {exception.Message}")
                .ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }

        ReportMetadata metadata = new(
            Path.GetFileName(inputFullPath),
            sourceLength,
            _toolVersion);

        try
        {
            if (!options.DisableConsole)
            {
                await _consoleWriter.WriteAsync(
                    result,
                    metadata,
                    standardOutput,
                    cancellationToken).ConfigureAwait(false);
            }

            if (options.JsonPath is not null)
            {
                await WriteReportFileAsync(
                    _jsonWriter,
                    result,
                    metadata,
                    options.JsonPath,
                    options.Overwrite,
                    cancellationToken).ConfigureAwait(false);
            }

            if (htmlPath is not null)
            {
                await WriteReportFileAsync(
                    _htmlWriter,
                    result,
                    metadata,
                    htmlPath,
                    options.Overwrite,
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                NotSupportedException or
                ArgumentException)
        {
            await WriteErrorAsync(
                standardError,
                $"Unable to generate report: {exception.Message}")
                .ConfigureAwait(false);
            return ExitCodes.ReportFailure;
        }

        return PolicyFailed(result, options)
            ? ExitCodes.PolicyFailure
            : ExitCodes.Success;
    }

    private static DomainAnalysisOptions CreateAnalysisOptions(AnalyzeOptions options)
    {
        DomainAnalysisOptions defaults = new();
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

    private static bool PolicyFailed(AnalysisResult result, AnalyzeOptions options)
    {
        if (options.MaximumFrequency is double maximum &&
            SelectFrequency(result, options.FrequencyWindowSeconds) > maximum)
        {
            return true;
        }

        return options.FailOn switch
        {
            FailOnPolicy.Never => false,
            FailOnPolicy.Warning => result.Findings.Any(
                finding => finding.Severity >= FindingSeverity.Warning),
            FailOnPolicy.Critical => result.Findings.Any(
                finding => finding.Severity >= FindingSeverity.Critical),
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };
    }

    private static double SelectFrequency(AnalysisResult result, int windowSeconds)
    {
        return windowSeconds switch
        {
            1 => result.Frequency.PeakOneSecond,
            5 => result.Frequency.PeakFiveSeconds,
            30 => result.Frequency.PeakThirtySeconds,
            _ => throw new ArgumentOutOfRangeException(nameof(windowSeconds)),
        };
    }

    private static string? ResolveHtmlPath(
        AnalyzeOptions options,
        string inputFullPath)
    {
        if (options.DisableHtml)
        {
            return null;
        }

        if (options.HtmlPath is not null)
        {
            return options.HtmlPath;
        }

        string directory = Path.GetDirectoryName(inputFullPath) ?? string.Empty;
        string fileName = Path.GetFileNameWithoutExtension(inputFullPath) +
            ".retraction-analysis.html";
        return Path.Combine(directory, fileName);
    }
    private static string? ValidateOutputPaths(
        AnalyzeOptions options,
        string inputFullPath,
        string? htmlPath)
    {
        foreach (string path in EnumerateOutputPaths(options, htmlPath))
        {
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                return $"Invalid report path '{path}': {exception.Message}";
            }

            if (string.Equals(fullPath, inputFullPath, StringComparison.OrdinalIgnoreCase))
            {
                return $"Report path must not overwrite the input file: '{path}'.";
            }

            if (!options.Overwrite && File.Exists(fullPath))
            {
                return $"Report already exists: '{path}'. Use '--overwrite' to replace it.";
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateOutputPaths(
        AnalyzeOptions options,
        string? htmlPath)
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
        IReportWriter writer,
        AnalysisResult result,
        ReportMetadata metadata,
        string path,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(path);
        await using FileStream destination = new(
            fullPath,
            new FileStreamOptions
            {
                Access = FileAccess.Write,
                Mode = overwrite ? FileMode.Create : FileMode.CreateNew,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous,
            });
        await writer.WriteAsync(
            result,
            metadata,
            destination,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteErrorAsync(Stream destination, string message)
    {
        using StreamWriter writer = new(
            destination,
            leaveOpen: true);
        await writer.WriteLineAsync(message).ConfigureAwait(false);
        await writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static string GetToolVersion()
    {
        Version? version = typeof(AnalyzeCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>() is { } informational
                ? Version.TryParse(informational.InformationalVersion.Split('+')[0], out Version? parsed)
                    ? parsed
                    : null
                : typeof(AnalyzeCommand).Assembly.GetName().Version;
        return version?.ToString(3) ?? "0.0.0";
    }
}
