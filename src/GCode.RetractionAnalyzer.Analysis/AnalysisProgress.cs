namespace GCode.RetractionAnalyzer.Analysis;

public sealed record AnalysisProgress(
    long ParsedLines,
    long SourcePosition,
    double? FractionComplete);
