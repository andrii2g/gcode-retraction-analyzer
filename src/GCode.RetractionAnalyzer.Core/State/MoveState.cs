using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.State;

public sealed record MoveState(
    PositionState BeforePosition,
    PositionState AfterPosition,
    double BeforeExtrusionPosition,
    double AfterExtrusionPosition,
    double DeltaX,
    double DeltaY,
    double DeltaZ,
    double DeltaE,
    double? FeedrateMillimetersPerMinute,
    int LogicalLayer,
    long LineNumber,
    long SourceOffset,
    string? Comment)
{
    public MoveGeometry Geometry => MoveGeometry.From(this);

    public bool HasXyzMovement(double epsilon = Numeric.DefaultEpsilon)
    {
        return !Numeric.IsZero(Geometry.XYZDistance, epsilon);
    }

    public bool HasExtrusionMovement(double epsilon = Numeric.DefaultEpsilon)
    {
        return !Numeric.IsZero(DeltaE, epsilon);
    }

    public bool IsExtrusionOnly(double epsilon = Numeric.DefaultEpsilon)
    {
        return HasExtrusionMovement(epsilon) && !HasXyzMovement(epsilon);
    }

    public bool IsTravelOnly(double epsilon = Numeric.DefaultEpsilon)
    {
        return HasXyzMovement(epsilon) && Numeric.IsZero(DeltaE, epsilon);
    }
}
