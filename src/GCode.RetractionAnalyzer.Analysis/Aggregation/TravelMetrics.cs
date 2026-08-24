namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

public sealed record TravelMetrics(
    double PrintingXYDistance,
    double TravelXYDistance,
    double TotalXYZDistance,
    long TravelMoveCount,
    long LongUnretractedTravelCount,
    double LongUnretractedTravelXY);
