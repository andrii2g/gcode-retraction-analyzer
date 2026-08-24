namespace GCode.RetractionAnalyzer.Cli.Configuration;

public enum FailOnPolicy
{
    Never,
    Warning,
    Critical,
}

public sealed record AnalyzeOptions(
    string InputPath,
    string? JsonPath,
    string? HtmlPath,
    bool DisableHtml,
    bool DisableConsole,
    bool Overwrite,
    bool Quiet,
    double? ShortTravelThreshold,
    double? MaximumFrequency,
    int FrequencyWindowSeconds,
    int? BurstGapMilliseconds,
    FailOnPolicy FailOn);
