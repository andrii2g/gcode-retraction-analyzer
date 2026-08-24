namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record TimingMetrics(
    TimeSpan EstimatedPrintTime,
    long TimedMoves,
    long MovesWithUnavailableTiming,
    bool HasCompleteTimeline);
