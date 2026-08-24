namespace GCode.RetractionAnalyzer.Core.Parsing;

public enum GCodeCommandKind
{
    Empty,
    Unknown,
    LinearMove,
    SetAbsoluteCoordinates,
    SetRelativeCoordinates,
    SetAbsoluteExtrusion,
    SetRelativeExtrusion,
    SetPosition,
}
