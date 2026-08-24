using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class HighFrequencyRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        int windowSeconds = context.Options.HighFrequencyWindowSeconds;
        double peak = windowSeconds switch
        {
            1 => context.Result.Frequency.PeakOneSecond,
            5 => context.Result.Frequency.PeakFiveSeconds,
            30 => context.Result.Frequency.PeakThirtySeconds,
            _ => throw new InvalidOperationException("Validated frequency window is unsupported."),
        };
        if (peak < context.Options.HighFrequencyThreshold)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret002,
            peak >= context.Options.HighFrequencyThreshold * 2
                ? FindingSeverity.Warning
                : FindingSeverity.Information,
            "High estimated retraction frequency",
            FindingEvidence.Create(
                ("peakFrequency", peak),
                ("frequencyWindowSeconds", windowSeconds),
                ("configuredThreshold", context.Options.HighFrequencyThreshold)),
            null,
            "The extruder is commanded through rapid repeated retract/recover cycles.",
            context.Result.Timing.HasCompleteTimeline
                ? "Frequency uses the deterministic feedrate-based timing estimate."
                : "Frequency excludes regions after timing became incomplete.",
            ["REC002"]);
    }
}

internal sealed class RapidCycleRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        double peak = context.Result.Frequency.PeakOneSecond;
        if (peak < context.Options.RapidCycleFrequencyThreshold ||
            context.ShortTravelRatio < context.Options.RapidCycleShortTravelRatioThreshold)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret010,
            FindingSeverity.Warning,
            "Rapid repeated short-travel cycles",
            FindingEvidence.Create(
                ("peakOneSecondFrequency", peak),
                ("shortTravelRatio", context.ShortTravelRatio),
                ("shortTravelThresholdMillimeters", context.Options.ShortTravelThreshold)),
            null,
            "Rapid timing and short protected travel occur together, indicating repeated tiny retract/travel/recover cycles.",
            "The timing is estimated and the tool cannot observe actual extruder wear or print defects.",
            ["REC010"]);
    }
}
