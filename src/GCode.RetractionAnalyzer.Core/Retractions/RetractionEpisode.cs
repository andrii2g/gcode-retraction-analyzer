using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.Retractions;

public sealed record RetractionEpisode(
    long SequenceId,
    bool IsComplete,
    RetractionAnomaly Anomaly,
    long StartLine,
    long EndLine,
    long StartSourceOffset,
    long EndSourceOffset,
    int StartLayer,
    int EndLayer,
    Point3D RetractPosition,
    Point3D RecoveryPosition,
    double RetractDistance,
    double RecoveryDistance,
    double RecoveryDelta,
    double OutstandingDebt,
    double ProtectedTravelXY,
    double ProtectedTravelXYZ,
    int TravelSegmentCount,
    double ZTravel,
    double MinimumX,
    double MinimumY,
    double MaximumX,
    double MaximumY,
    TimeSpan? EstimatedRetractTimestamp,
    TimeSpan? EstimatedDurationRetracted)
{
    public double PositiveExtrusionRemainder => Math.Max(0, RecoveryDelta);

    public RetractionClusterSeed ToClusterSeed()
    {
        return new RetractionClusterSeed(
            SequenceId,
            EstimatedRetractTimestamp,
            StartLayer,
            RetractPosition,
            RetractDistance,
            ProtectedTravelXY);
    }
}
