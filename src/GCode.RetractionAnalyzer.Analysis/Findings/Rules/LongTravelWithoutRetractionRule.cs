namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class LongTravelWithoutRetractionRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        long count = context.Result.Travel.LongUnretractedTravelCount;
        if (count < context.Options.LongUnretractedTravelCountThreshold)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret007,
            FindingSeverity.Information,
            "Long travel without an active retraction",
            FindingEvidence.Create(
                ("longUnretractedTravelCount", count),
                ("longUnretractedTravelRatio",
                    context.Result.Travel.TravelMoveCount == 0
                        ? 0
                        : (double)count / context.Result.Travel.TravelMoveCount),
                ("travelMoveCount", context.Result.Travel.TravelMoveCount),
                ("longUnretractedTravelDistance", context.Result.Travel.LongUnretractedTravelXY),
                ("distanceThresholdMillimeters", context.Options.LongUnretractedTravelThreshold),
                ("countThreshold", context.Options.LongUnretractedTravelCountThreshold)),
            null,
            "The current toolpath includes long XY travel moves made without outstanding retraction debt.",
            "This may be intentional because of travel routing, combing, wipe behavior, or moves over safe regions; it does not imply visible stringing.",
            ["REC007"]);
    }
}
