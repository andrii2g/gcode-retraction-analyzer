namespace GCode.RetractionAnalyzer.Analysis.Visualization;

public sealed record SpatialPoint(
    long SequenceId,
    double X,
    double Y,
    int LayerIndex,
    double ProtectedTravel);
