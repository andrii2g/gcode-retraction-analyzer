using System.Text;
using GCode.RetractionAnalyzer.Cli.Commands;
using GCode.RetractionAnalyzer.Cli.Configuration;

namespace GCode.RetractionAnalyzer.Cli;

public sealed class CliApplication
{
    public const string Usage = """
        Usage:
          gcode-retraction-analyzer analyze <model.gcode> [options]
          gcode-retraction-analyzer compare <before> <after> [options]

        Inputs for compare:
          Both inputs must be G-code files, or both must be schema-compatible analysis JSON files.

        Options:
          --json <path>              Write deterministic JSON schema 1.0.
          --html <path>              Override the default standalone HTML path.
          --no-html                  Disable the default HTML report.
          --no-console               Suppress the console report.
          --overwrite                Replace existing selected report files.
          --quiet                    Suppress progress output.
          --short-travel <mm>        Short protected-travel threshold.
          --max-frequency <events/s> Maximum allowed peak frequency.
          --frequency-window <s>     Frequency window: 1, 5, or 30.
          --burst-gap-ms <ms>        Maximum gap within a burst.
          --fail-on <policy>         analyze only: never, warning, or critical.
          -h, --help                 Show this help.
        """;

    private readonly AnalyzeCommand _analyzeCommand;
    private readonly CompareCommand _compareCommand;

    public CliApplication(AnalyzeCommand? analyzeCommand = null, CompareCommand? compareCommand = null)
    {
        _analyzeCommand = analyzeCommand ?? new AnalyzeCommand();
        _compareCommand = compareCommand ?? new CompareCommand();
    }

    public async Task<int> RunAsync(
        IReadOnlyList<string> arguments,
        Stream standardOutput,
        Stream standardError,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        try
        {
            CliParseResult parsed = CliOptions.Parse(arguments);
            if (!parsed.IsSuccess)
            {
                await WriteTextAsync(
                    standardError, $"{parsed.Error}{Environment.NewLine}{Usage}", CancellationToken.None).ConfigureAwait(false);
                return ExitCodes.InvalidArguments;
            }

            if (parsed.Options!.ShowHelp)
            {
                await WriteTextAsync(standardOutput, Usage, cancellationToken).ConfigureAwait(false);
                return ExitCodes.Success;
            }

            return parsed.Options.Analyze is { } analyze
                ? await _analyzeCommand.ExecuteAsync(
                    analyze, standardOutput, standardError, cancellationToken).ConfigureAwait(false)
                : await _compareCommand.ExecuteAsync(
                    parsed.Options.Compare!, standardOutput, standardError, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await WriteTextAsync(
                standardError, "Operation cancelled." + Environment.NewLine, CancellationToken.None).ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }
        catch (Exception exception)
        {
            await WriteTextAsync(
                standardError, $"Unexpected internal failure: {exception.Message}{Environment.NewLine}", CancellationToken.None).ConfigureAwait(false);
            return ExitCodes.UnexpectedFailure;
        }
    }

    private static async Task WriteTextAsync(Stream destination, string text, CancellationToken cancellationToken)
    {
        using StreamWriter writer = new(destination, new UTF8Encoding(false), 1024, leaveOpen: true);
        await writer.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
