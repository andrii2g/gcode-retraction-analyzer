using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.Geometry;
using GCode.RetractionAnalyzer.Core.State;

namespace GCode.RetractionAnalyzer.Core.Retractions;

public sealed class RetractionDetector
{
    private readonly double _epsilon;

    public RetractionDetector(double epsilon = Numeric.DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        _epsilon = epsilon;
    }

    public RetractionEvent Detect(
        MoveState move,
        TimeSpan? estimatedTimestamp = null,
        TimeSpan? estimatedDuration = null)
    {
        ArgumentNullException.ThrowIfNull(move);

        MoveGeometry geometry = move.Geometry;
        RetractionEventKind kind;

        if (Numeric.IsNegative(move.DeltaE, _epsilon))
        {
            kind = RetractionEventKind.NegativeExtrusion;
        }
        else if (Numeric.IsPositive(move.DeltaE, _epsilon))
        {
            kind = RetractionEventKind.PositiveExtrusion;
        }
        else if (!Numeric.IsZero(geometry.XYZDistance, _epsilon))
        {
            kind = RetractionEventKind.Travel;
        }
        else
        {
            kind = RetractionEventKind.None;
        }

        return new RetractionEvent(
            kind,
            move.DeltaE,
            geometry.XYDistance,
            geometry.XYZDistance,
            move.DeltaZ,
            new Point3D(
                move.BeforePosition.X,
                move.BeforePosition.Y,
                move.BeforePosition.Z),
            new Point3D(
                move.AfterPosition.X,
                move.AfterPosition.Y,
                move.AfterPosition.Z),
            move.LogicalLayer,
            move.LineNumber,
            move.SourceOffset,
            estimatedTimestamp,
            estimatedDuration);
    }
}
