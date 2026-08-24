using System.Text;
using GCode.RetractionAnalyzer.Cli.Commands;
using GCode.RetractionAnalyzer.Cli.Configuration;

namespace GCode.RetractionAnalyzer.Cli;

public sealed class CliApplication
{
    public const string Usage = """
        Usage:
          gcode-retraction-analyzer analyze <model.gcode> [options]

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
          --fail-on <policy>         never, warning, or critical.
          -h, --help                 Show this help.
        """;

    private readonly AnalyzeCommand _analyzeCommand;

    public CliApplication(AnalyzeCommand? analyzeCommand = null)
    {
        _analyzeCommand = analyzeCommand ?? new AnalyzeCommand();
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
                    standardError,
                    $"{parsed.Error}{Environment.NewLine}{Usage}",
                    CancellationToken.None).ConfigureAwait(false);
                return ExitCodes.InvalidArguments;
            }

            if (parsed.Options!.ShowHelp)
            {
                await WriteTextAsync(
                    standardOutput,
                    Usage,
                    cancellationToken).ConfigureAwait(false);
                return ExitCodes.Success;
            }

            return await _analyzeCommand.ExecuteAsync(
                parsed.Options.Analyze!,
                standardOutput,
                standardError,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await WriteTextAsync(
                standardError,
                "Analysis cancelled." + Environment.NewLine,
                CancellationToken.None).ConfigureAwait(false);
            return ExitCodes.InputFailure;
        }
        catch (Exception exception)
        {
            await WriteTextAsync(
                standardError,
                $"Unexpected internal failure: {exception.Message}{Environment.NewLine}",
                CancellationToken.None).ConfigureAwait(false);
            return ExitCodes.UnexpectedFailure;
        }
    }

    private static async Task WriteTextAsync(
        Stream destination,
        string text,
        CancellationToken cancellationToken)
    {
        using StreamWriter writer = new(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 1024,
            leaveOpen: true);
        await writer.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
