using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.State;

namespace GCode.RetractionAnalyzer.Core.Timing;

public sealed class MoveTimeEstimator
{
    private readonly double _epsilon;

    public MoveTimeEstimator(double epsilon = Numeric.DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        _epsilon = epsilon;
    }

    public TimingEstimate Estimate(MoveState move)
    {
        ArgumentNullException.ThrowIfNull(move);

        if (move.FeedrateMillimetersPerMinute is not double feedrate ||
            !double.IsFinite(feedrate) ||
            feedrate <= _epsilon)
        {
            return TimingEstimate.Unavailable("No positive finite modal feedrate is available.");
        }

        double xyzDistance = move.Geometry.XYZDistance;
        double distance = Numeric.IsPositive(xyzDistance, _epsilon)
            ? xyzDistance
            : Math.Abs(move.DeltaE);

        if (Numeric.IsZero(distance, _epsilon))
        {
            return TimingEstimate.Available(TimeSpan.Zero);
        }

        double seconds = 60 * distance / feedrate;
        return TimingEstimate.Available(TimeSpan.FromSeconds(seconds));
    }
}
