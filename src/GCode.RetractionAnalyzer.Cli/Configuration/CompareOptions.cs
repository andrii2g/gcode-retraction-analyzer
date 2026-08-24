namespace GCode.RetractionAnalyzer.Cli.Configuration;

public sealed record CompareOptions(
    string BeforePath,
    string AfterPath,
    string? JsonPath,
    string? HtmlPath,
    bool DisableHtml,
    bool DisableConsole,
    bool Overwrite,
    bool Quiet,
    double? ShortTravelThreshold,
    double? MaximumFrequency,
    int FrequencyWindowSeconds,
    int? BurstGapMilliseconds);
