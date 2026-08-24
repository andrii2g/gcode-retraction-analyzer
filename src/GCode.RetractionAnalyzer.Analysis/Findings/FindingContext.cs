namespace GCode.RetractionAnalyzer.Analysis.Findings;

public sealed class FindingContext
{
    public FindingContext(AnalysisResult result)
    {
        Result = result ?? throw new ArgumentNullException(nameof(result));
    }

    public AnalysisResult Result { get; }

    public AnalysisOptions Options => Result.Options;

    public long PrimaryShortTravelCount =>
        Result.Retractions.ShortTravelCounts.TryGetValue(
            Options.ShortTravelThreshold,
            out long count)
                ? count
                : 0;

    public double ShortTravelRatio =>
        Result.Retractions.CompletedCount == 0
            ? 0
            : (double)PrimaryShortTravelCount / Result.Retractions.CompletedCount;
}
