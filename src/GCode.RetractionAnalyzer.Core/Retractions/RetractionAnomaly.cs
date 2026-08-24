namespace GCode.RetractionAnalyzer.Core.Retractions;

[Flags]
public enum RetractionAnomaly
{
    None = 0,
    IncompleteAtEndOfStream = 1,
    RecoveryExceededDebt = 2,
}
