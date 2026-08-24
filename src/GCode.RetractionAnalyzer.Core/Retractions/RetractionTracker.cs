using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.Retractions;

public sealed class RetractionTracker
{
    private readonly double _epsilon;
    private RetractionState? _state;
    private long _nextSequenceId = 1;

    public RetractionTracker(double epsilon = Numeric.DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        _epsilon = epsilon;
    }

    public bool IsRetracted => _state is not null;

    public double OutstandingDebt => _state?.OutstandingDebt ?? 0;

    public RetractionEpisode? Process(RetractionEvent retractionEvent)
    {
        ArgumentNullException.ThrowIfNull(retractionEvent);

        if (retractionEvent.Kind == RetractionEventKind.NegativeExtrusion)
        {
            ProcessNegativeExtrusion(retractionEvent);
            return null;
        }

        if (_state is null)
        {
            return null;
        }

        _state = Advance(_state, retractionEvent);

        if (retractionEvent.Kind == RetractionEventKind.Travel)
        {
            if (!Numeric.IsZero(retractionEvent.XYZDistance, _epsilon))
            {
                _state = _state with
                {
                    ProtectedTravelXY =
                        _state.ProtectedTravelXY + retractionEvent.XYDistance,
                    ProtectedTravelXYZ =
                        _state.ProtectedTravelXYZ + retractionEvent.XYZDistance,
                    TravelSegmentCount = _state.TravelSegmentCount + 1,
                    ZTravel = _state.ZTravel + Math.Abs(retractionEvent.DeltaZ),
                };
            }

            return null;
        }

        if (retractionEvent.Kind != RetractionEventKind.PositiveExtrusion)
        {
            return null;
        }

        double recovery = retractionEvent.DeltaE;
        double outstandingDebt = _state.OutstandingDebt - recovery;
        _state = _state with
        {
            RecoveryDistance = _state.RecoveryDistance + recovery,
            OutstandingDebt = Math.Max(0, outstandingDebt),
        };

        if (outstandingDebt > _epsilon)
        {
            return null;
        }

        RetractionAnomaly anomaly =
            _state.RecoveryDistance - _state.RetractDistance > _epsilon
                ? RetractionAnomaly.RecoveryExceededDebt
                : RetractionAnomaly.None;

        RetractionEpisode episode = CreateEpisode(
            _state,
            isComplete: true,
            anomaly);
        _state = null;
        return episode;
    }

    public RetractionEpisode? CompleteAtEndOfStream()
    {
        if (_state is null)
        {
            return null;
        }

        RetractionEpisode episode = CreateEpisode(
            _state,
            isComplete: false,
            RetractionAnomaly.IncompleteAtEndOfStream);
        _state = null;
        return episode;
    }

    private void ProcessNegativeExtrusion(RetractionEvent retractionEvent)
    {
        double contribution = Math.Abs(retractionEvent.DeltaE);

        if (_state is null)
        {
            Point3D start = retractionEvent.BeforePosition;
            TimeSpan duration = retractionEvent.EstimatedDuration ?? TimeSpan.Zero;

            _state = new RetractionState(
                _nextSequenceId++,
                contribution,
                contribution,
                0,
                retractionEvent.LineNumber,
                retractionEvent.LineNumber,
                retractionEvent.SourceOffset,
                retractionEvent.SourceOffset,
                retractionEvent.LogicalLayer,
                retractionEvent.LogicalLayer,
                start,
                retractionEvent.AfterPosition,
                0,
                0,
                0,
                0,
                Math.Min(start.X, retractionEvent.AfterPosition.X),
                Math.Min(start.Y, retractionEvent.AfterPosition.Y),
                Math.Max(start.X, retractionEvent.AfterPosition.X),
                Math.Max(start.Y, retractionEvent.AfterPosition.Y),
                retractionEvent.EstimatedTimestamp,
                duration,
                retractionEvent.EstimatedDuration.HasValue);
            return;
        }

        _state = Advance(_state, retractionEvent) with
        {
            OutstandingDebt = _state.OutstandingDebt + contribution,
            RetractDistance = _state.RetractDistance + contribution,
        };
    }

    private static RetractionState Advance(
        RetractionState state,
        RetractionEvent retractionEvent)
    {
        return state with
        {
            EndLine = retractionEvent.LineNumber,
            EndSourceOffset = retractionEvent.SourceOffset,
            EndLayer = retractionEvent.LogicalLayer,
            LastPosition = retractionEvent.AfterPosition,
            MinimumX = Math.Min(
                state.MinimumX,
                Math.Min(retractionEvent.BeforePosition.X, retractionEvent.AfterPosition.X)),
            MinimumY = Math.Min(
                state.MinimumY,
                Math.Min(retractionEvent.BeforePosition.Y, retractionEvent.AfterPosition.Y)),
            MaximumX = Math.Max(
                state.MaximumX,
                Math.Max(retractionEvent.BeforePosition.X, retractionEvent.AfterPosition.X)),
            MaximumY = Math.Max(
                state.MaximumY,
                Math.Max(retractionEvent.BeforePosition.Y, retractionEvent.AfterPosition.Y)),
            AccumulatedDuration =
                state.AccumulatedDuration +
                (retractionEvent.EstimatedDuration ?? TimeSpan.Zero),
            HasCompleteTiming =
                state.HasCompleteTiming && retractionEvent.EstimatedDuration.HasValue,
        };
    }

    private static RetractionEpisode CreateEpisode(
        RetractionState state,
        bool isComplete,
        RetractionAnomaly anomaly)
    {
        return new RetractionEpisode(
            state.SequenceId,
            isComplete,
            anomaly,
            state.StartLine,
            state.EndLine,
            state.StartSourceOffset,
            state.EndSourceOffset,
            state.StartLayer,
            state.EndLayer,
            state.RetractPosition,
            state.LastPosition,
            state.RetractDistance,
            state.RecoveryDistance,
            state.RecoveryDistance - state.RetractDistance,
            state.OutstandingDebt,
            state.ProtectedTravelXY,
            state.ProtectedTravelXYZ,
            state.TravelSegmentCount,
            state.ZTravel,
            state.MinimumX,
            state.MinimumY,
            state.MaximumX,
            state.MaximumY,
            state.EstimatedRetractTimestamp,
            state.HasCompleteTiming ? state.AccumulatedDuration : null);
    }
}
