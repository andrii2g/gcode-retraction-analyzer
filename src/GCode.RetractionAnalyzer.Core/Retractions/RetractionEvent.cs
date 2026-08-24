using GCode.RetractionAnalyzer.Core.Geometry;

namespace GCode.RetractionAnalyzer.Core.Retractions;

public sealed record RetractionEvent(
    RetractionEventKind Kind,
    double DeltaE,
    double XYDistance,
    double XYZDistance,
    double DeltaZ,
    Point3D BeforePosition,
    Point3D AfterPosition,
    int LogicalLayer,
    long LineNumber,
    long SourceOffset,
    TimeSpan? EstimatedTimestamp,
    TimeSpan? EstimatedDuration);
