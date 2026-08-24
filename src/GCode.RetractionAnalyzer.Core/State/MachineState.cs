namespace GCode.RetractionAnalyzer.Core.State;

public sealed record MachineState(
    PositionState Position,
    ExtrusionState Extrusion,
    CoordinateMode CoordinateMode,
    double? FeedrateMillimetersPerMinute,
    LayerState Layer,
    long LineNumber,
    long SourceOffset)
{
    public static MachineState Initial { get; } = new(
        new PositionState(0, 0, 0),
        new ExtrusionState(0, ExtrusionMode.Absolute),
        CoordinateMode.Absolute,
        null,
        LayerState.Initial,
        0,
        0);
}
