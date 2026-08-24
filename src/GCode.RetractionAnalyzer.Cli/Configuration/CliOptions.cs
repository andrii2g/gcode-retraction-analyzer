using System.Globalization;

namespace GCode.RetractionAnalyzer.Cli.Configuration;

public sealed record CliOptions(AnalyzeOptions? Analyze, CompareOptions? Compare, bool ShowHelp)
{
    public static CliParseResult Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Count == 1 && IsHelp(arguments[0]))
        {
            return CliParseResult.Success(new CliOptions(null, null, ShowHelp: true));
        }

        if (arguments.Count == 0)
        {
            return CliParseResult.Failure("Missing command. Expected 'analyze' or 'compare'.");
        }

        return arguments[0] switch
        {
            "analyze" => ParseAnalyze(arguments),
            "compare" => ParseCompare(arguments),
            _ => CliParseResult.Failure($"Unknown command '{arguments[0]}'. Expected 'analyze' or 'compare'."),
        };
    }

    private static CliParseResult ParseAnalyze(IReadOnlyList<string> arguments)
    {
        CommonValues values = new();
        string? inputPath = null;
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
                return Help();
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

            if (argument == "--fail-on")
            {
                if (!TryReadValue(arguments, ref index, out string? failValue, out string? failError))
                {
                    return CliParseResult.Failure(failError!);
                }

                if (!TryParseFailOn(failValue!, out failOn))
                {
                    return CliParseResult.Failure("Option '--fail-on' must be never, warning, or critical.");
                }

                continue;
            }

            string? error = ParseCommonOption(arguments, ref index, argument, values);
            if (error is not null)
            {
                return CliParseResult.Failure(error);
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return CliParseResult.Failure("Missing input G-code path.");
        }

        string? conflict = ValidateCommon(values);
        if (conflict is not null)
        {
            return CliParseResult.Failure(conflict);
        }

        AnalyzeOptions analyze = new(
            inputPath, values.JsonPath, values.HtmlPath, values.DisableHtml,
            values.DisableConsole, values.Overwrite, values.Quiet, values.ShortTravel,
            values.MaximumFrequency, values.FrequencyWindow, values.BurstGapMilliseconds, failOn);
        return CliParseResult.Success(new CliOptions(analyze, null, ShowHelp: false));
    }

    private static CliParseResult ParseCompare(IReadOnlyList<string> arguments)
    {
        CommonValues values = new();
        List<string> inputs = [];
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
                return Help();
            }

            if (positionalOnly || !argument.StartsWith("--", StringComparison.Ordinal))
            {
                inputs.Add(argument);
                if (inputs.Count > 2)
                {
                    return CliParseResult.Failure("Exactly two comparison input paths are required.");
                }

                continue;
            }

            if (argument == "--fail-on")
            {
                return CliParseResult.Failure("Option '--fail-on' is only valid for 'analyze'.");
            }

            string? error = ParseCommonOption(arguments, ref index, argument, values);
            if (error is not null)
            {
                return CliParseResult.Failure(error);
            }
        }

        if (inputs.Count != 2 || inputs.Any(string.IsNullOrWhiteSpace))
        {
            return CliParseResult.Failure("Exactly two comparison input paths are required.");
        }

        string? conflict = ValidateCommon(values);
        if (conflict is not null)
        {
            return CliParseResult.Failure(conflict);
        }

        CompareOptions compare = new(
            inputs[0], inputs[1], values.JsonPath, values.HtmlPath, values.DisableHtml,
            values.DisableConsole, values.Overwrite, values.Quiet, values.ShortTravel,
            values.MaximumFrequency, values.FrequencyWindow, values.BurstGapMilliseconds);
        return CliParseResult.Success(new CliOptions(null, compare, ShowHelp: false));
    }

    private static string? ParseCommonOption(
        IReadOnlyList<string> arguments,
        ref int index,
        string argument,
        CommonValues values)
    {
        switch (argument)
        {
            case "--json":
                if (!TryReadValue(arguments, ref index, out string? json, out string? jsonError))
                {
                    return jsonError;
                }

                if (values.JsonPath is not null)
                {
                    return "Option '--json' may only be specified once.";
                }

                values.JsonPath = json;
                return null;
            case "--html":
                if (!TryReadValue(arguments, ref index, out string? html, out string? htmlError))
                {
                    return htmlError;
                }

                if (values.HtmlPath is not null)
                {
                    return "Option '--html' may only be specified once.";
                }

                values.HtmlPath = html;
                return null;
            case "--no-html":
                values.DisableHtml = true;
                return null;
            case "--no-console":
                values.DisableConsole = true;
                return null;
            case "--overwrite":
                values.Overwrite = true;
                return null;
            case "--quiet":
                values.Quiet = true;
                return null;
            case "--short-travel":
                if (!TryReadFiniteNonNegativeDouble(arguments, ref index, argument, out double? shortTravel, out string? shortError))
                {
                    return shortError;
                }

                values.ShortTravel = shortTravel;
                return null;
            case "--max-frequency":
                if (!TryReadFiniteNonNegativeDouble(arguments, ref index, argument, out double? maximumFrequency, out string? frequencyError))
                {
                    return frequencyError;
                }

                values.MaximumFrequency = maximumFrequency;
                return null;
            case "--frequency-window":
                if (!TryReadValue(arguments, ref index, out string? window, out string? windowError))
                {
                    return windowError;
                }

                if (!int.TryParse(window, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) ||
                    seconds is not (1 or 5 or 30))
                {
                    return "Option '--frequency-window' must be 1, 5, or 30 seconds.";
                }

                values.FrequencyWindow = seconds;
                return null;
            case "--burst-gap-ms":
                if (!TryReadValue(arguments, ref index, out string? gap, out string? gapError))
                {
                    return gapError;
                }

                if (!int.TryParse(gap, NumberStyles.None, CultureInfo.InvariantCulture, out int milliseconds) ||
                    milliseconds < 0)
                {
                    return "Option '--burst-gap-ms' must be a non-negative integer.";
                }

                values.BurstGapMilliseconds = milliseconds;
                return null;
            default:
                return $"Unknown option '{argument}'.";
        }
    }

    private static string? ValidateCommon(CommonValues values) =>
        values.DisableHtml && values.HtmlPath is not null
            ? "Options '--html' and '--no-html' cannot be combined."
            : null;

    private static CliParseResult Help() =>
        CliParseResult.Success(new CliOptions(null, null, ShowHelp: true));

    private static bool IsHelp(string argument) => argument is "--help" or "-h";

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
            !double.IsFinite(parsed) || parsed < 0)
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

    private sealed class CommonValues
    {
        public string? JsonPath { get; set; }

        public string? HtmlPath { get; set; }

        public bool DisableHtml { get; set; }

        public bool DisableConsole { get; set; }

        public bool Overwrite { get; set; }

        public bool Quiet { get; set; }

        public double? ShortTravel { get; set; }

        public double? MaximumFrequency { get; set; }

        public int FrequencyWindow { get; set; } = 1;

        public int? BurstGapMilliseconds { get; set; }
    }
}

public sealed record CliParseResult(CliOptions? Options, string? Error)
{
    public bool IsSuccess => Options is not null;

    public static CliParseResult Success(CliOptions options) => new(options, null);

    public static CliParseResult Failure(string error) => new(null, error);
}
