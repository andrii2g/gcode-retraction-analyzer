namespace GCode.RetractionAnalyzer.Analysis.Visualization;

public sealed record TimelinePoint(
    long SequenceId,
    double EstimatedSeconds,
    int LayerIndex,
    double RetractDistance,
    double ProtectedTravel);
