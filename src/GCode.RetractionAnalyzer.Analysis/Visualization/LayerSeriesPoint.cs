namespace GCode.RetractionAnalyzer.Analysis.Visualization;

public sealed record LayerSeriesPoint(
    int LayerIndex,
    double PrintableZ,
    long RetractionCount);
