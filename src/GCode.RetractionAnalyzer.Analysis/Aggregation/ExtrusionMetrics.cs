namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record ExtrusionMetrics(
    double PositiveExtrudedFilament,
    double BackwardRetractionMovement,
    double RecoveryMovement,
    double ReciprocatingMovement,
    double? ReciprocationRatio);
