namespace GCode.RetractionAnalyzer.Core.State;

public sealed record LayerState(
    int LogicalLayer,
    double? PrintableZ,
    double? CandidateZ,
    int? SlicerLayer)
{
    public static LayerState Initial { get; } = new(-1, null, null, null);
}
