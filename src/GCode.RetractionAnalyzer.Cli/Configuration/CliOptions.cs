using System.Globalization;

namespace GCode.RetractionAnalyzer.Cli.Configuration;

public sealed record CliOptions(AnalyzeOptions? Analyze, bool ShowHelp)
{
    public static CliParseResult Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        if (arguments.Count == 1 && IsHelp(arguments[0]))
        {
            return CliParseResult.Success(new CliOptions(null, ShowHelp: true));
        }

        if (arguments.Count == 0)
        {
            return CliParseResult.Failure("Missing command. Expected 'analyze'.");
        }

        if (!string.Equals(arguments[0], "analyze", StringComparison.Ordinal))
        {
            return CliParseResult.Failure($"Unknown command '{arguments[0]}'. Expected 'analyze'.");
        }


        string? inputPath = null;
        string? jsonPath = null;
        string? htmlPath = null;
        bool disableHtml = false;
        bool disableConsole = false;
        bool overwrite = false;
        bool quiet = false;
        double? shortTravel = null;
        double? maximumFrequency = null;
        int frequencyWindow = 1;
        int? burstGapMilliseconds = null;
        FailOnPolicy failOn = FailOnPolicy.Never;
        bool positionalOnly = false;

        for (int index = 1; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (!positionalOnly && argument == "--")
            {
                positionalOnly = true;
                continue;
            }

            if (!positionalOnly && IsHelp(argument))
            {
                return CliParseResult.Success(new CliOptions(null, ShowHelp: true));
            }

            if (positionalOnly || !argument.StartsWith("--", StringComparison.Ordinal))
            {
                if (inputPath is not null)
                {
                    return CliParseResult.Failure("Only one input G-code path may be specified.");
                }

                inputPath = argument;
                continue;
            }

            switch (argument)
            {
                case "--help":
                case "-h":
                    return CliParseResult.Success(new CliOptions(null, ShowHelp: true));
                case "--json":
                    if (!TryReadValue(arguments, ref index, out string? jsonValue, out string? jsonError))
                    {
                        return CliParseResult.Failure(jsonError!);
                    }

                    if (jsonPath is not null)
                    {
                        return CliParseResult.Failure("Option '--json' may only be specified once.");
                    }

                    jsonPath = jsonValue;
                    break;
                case "--html":
                    if (!TryReadValue(arguments, ref index, out string? htmlValue, out string? htmlError))
                    {
                        return CliParseResult.Failure(htmlError!);
                    }

                    if (htmlPath is not null)
                    {
                        return CliParseResult.Failure("Option '--html' may only be specified once.");
                    }

                    htmlPath = htmlValue;
                    break;
                case "--no-html":
                    disableHtml = true;
                    break;
                case "--no-console":
                    disableConsole = true;
                    break;
                case "--overwrite":
                    overwrite = true;
                    break;
                case "--quiet":
                    quiet = true;
                    break;
                case "--short-travel":
                    if (!TryReadFiniteNonNegativeDouble(
                        arguments,
                        ref index,
                        argument,
                        out shortTravel,
                        out string? shortTravelError))
                    {
                        return CliParseResult.Failure(shortTravelError!);
                    }

                    break;
                case "--max-frequency":
                    if (!TryReadFiniteNonNegativeDouble(
                        arguments,
                        ref index,
                        argument,
                        out maximumFrequency,
                        out string? frequencyError))
                    {
                        return CliParseResult.Failure(frequencyError!);
                    }

                    break;
                case "--frequency-window":
                    if (!TryReadValue(arguments, ref index, out string? windowValue, out string? windowError))
                    {
                        return CliParseResult.Failure(windowError!);
                    }

                    if (!int.TryParse(windowValue, NumberStyles.None, CultureInfo.InvariantCulture, out frequencyWindow) ||
                        frequencyWindow is not (1 or 5 or 30))
                    {
                        return CliParseResult.Failure(
                            "Option '--frequency-window' must be 1, 5, or 30 seconds.");
                    }

                    break;
                case "--burst-gap-ms":
                    if (!TryReadValue(arguments, ref index, out string? gapValue, out string? gapError))
                    {
                        return CliParseResult.Failure(gapError!);
                    }

                    if (!int.TryParse(gapValue, NumberStyles.None, CultureInfo.InvariantCulture, out int gap) || gap < 0)
                    {
                        return CliParseResult.Failure(
                            "Option '--burst-gap-ms' must be a non-negative integer.");
                    }

                    burstGapMilliseconds = gap;
                    break;
                case "--fail-on":
                    if (!TryReadValue(arguments, ref index, out string? failValue, out string? failError))
                    {
                        return CliParseResult.Failure(failError!);
                    }

                    if (!TryParseFailOn(failValue!, out failOn))
                    {
                        return CliParseResult.Failure(
                            "Option '--fail-on' must be never, warning, or critical.");
                    }

                    break;
                default:
                    return CliParseResult.Failure($"Unknown option '{argument}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return CliParseResult.Failure("Missing input G-code path.");
        }

        if (disableHtml && htmlPath is not null)
        {
            return CliParseResult.Failure("Options '--html' and '--no-html' cannot be combined.");
        }

        AnalyzeOptions analyze = new(
            inputPath,
            jsonPath,
            htmlPath,
            disableHtml,
            disableConsole,
            overwrite,
            quiet,
            shortTravel,
            maximumFrequency,
            frequencyWindow,
            burstGapMilliseconds,
            failOn);
        return CliParseResult.Success(new CliOptions(analyze, ShowHelp: false));
    }

    private static bool IsHelp(string argument)
    {
        return argument is "--help" or "-h";
    }

    private static bool TryReadValue(
        IReadOnlyList<string> arguments,
        ref int index,
        out string? value,
        out string? error)
    {
        if (index + 1 >= arguments.Count)
        {
            value = null;
            error = $"Option '{arguments[index]}' requires a value.";
            return false;
        }

        value = arguments[++index];
        if (string.IsNullOrWhiteSpace(value))
        {
            error = $"Option '{arguments[index - 1]}' requires a non-empty value.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool TryReadFiniteNonNegativeDouble(
        IReadOnlyList<string> arguments,
        ref int index,
        string option,
        out double? value,
        out string? error)
    {
        if (!TryReadValue(arguments, ref index, out string? text, out error))
        {
            value = null;
            return false;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ||
            !double.IsFinite(parsed) ||
            parsed < 0)
        {
            value = null;
            error = $"Option '{option}' must be a finite non-negative number.";
            return false;
        }

        value = parsed;
        return true;
    }

    private static bool TryParseFailOn(string value, out FailOnPolicy failOn)
    {
        switch (value.ToLowerInvariant())
        {
            case "never":
                failOn = FailOnPolicy.Never;
                return true;
            case "warning":
                failOn = FailOnPolicy.Warning;
                return true;
            case "critical":
                failOn = FailOnPolicy.Critical;
                return true;
            default:
                failOn = default;
                return false;
        }
    }
}

public sealed record CliParseResult(CliOptions? Options, string? Error)
{
    public bool IsSuccess => Options is not null;

    public static CliParseResult Success(CliOptions options) => new(options, null);

    public static CliParseResult Failure(string error) => new(null, error);
}
