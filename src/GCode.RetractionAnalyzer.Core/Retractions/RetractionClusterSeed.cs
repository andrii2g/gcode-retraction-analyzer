using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.Retractions;

public sealed record RetractionClusterSeed(
    long SequenceId,
    TimeSpan? EstimatedTimestamp,
    int LogicalLayer,
    Point3D Position,
    double RetractDistance,
    double ProtectedTravelXY);
