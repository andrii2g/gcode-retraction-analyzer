using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.Retractions;

internal sealed record RetractionState(
    long SequenceId,
    double OutstandingDebt,
    double RetractDistance,
    double RecoveryDistance,
    long StartLine,
    long EndLine,
    long StartSourceOffset,
    long EndSourceOffset,
    int StartLayer,
    int EndLayer,
    Point3D RetractPosition,
    Point3D LastPosition,
    double ProtectedTravelXY,
    double ProtectedTravelXYZ,
    int TravelSegmentCount,
    double ZTravel,
    double MinimumX,
    double MinimumY,
    double MaximumX,
    double MaximumY,
    TimeSpan? EstimatedRetractTimestamp,
    TimeSpan AccumulatedDuration,
    bool HasCompleteTiming);
