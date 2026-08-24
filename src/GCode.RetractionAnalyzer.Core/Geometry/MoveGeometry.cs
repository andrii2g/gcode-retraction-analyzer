using GCode.RetractionAnalyzer.Core.State;

namespace GCode.RetractionAnalyzer.Core.Geometry;

public readonly record struct MoveGeometry(double XYDistance, double XYZDistance)
{
    public static MoveGeometry From(MoveState move)
    {
        ArgumentNullException.ThrowIfNull(move);

        Point3D start = new(move.BeforePosition.X, move.BeforePosition.Y, move.BeforePosition.Z);
        Point3D end = new(move.AfterPosition.X, move.AfterPosition.Y, move.AfterPosition.Z);

        return new MoveGeometry(
            DistanceCalculator.XY(start, end),
            DistanceCalculator.XYZ(start, end));
    }
}
