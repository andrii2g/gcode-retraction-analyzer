namespace GCode.RetractionAnalyzer.Analysis.Visualization;

public sealed record ScatterPoint(
    long SequenceId,
    int LayerIndex,
    double RetractDistance,
    double ProtectedTravel);
