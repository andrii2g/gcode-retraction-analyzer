namespace GCode.RetractionAnalyzer.Analysis.Findings.Rules;

internal sealed class RetractionOverheadRule : IFindingRule
{
    public Finding? Evaluate(FindingContext context)
    {
        double? ratio = context.Result.Extrusion.ReciprocationRatio;
        if (ratio is not double value ||
            value < context.Options.RetractionMotionRatioThreshold)
        {
            return null;
        }

        return new Finding(
            FindingCode.Ret008,
            FindingSeverity.Information,
            "High retract/recover motion relative to extrusion",
            FindingEvidence.Create(
                ("reciprocationRatio", value),
                ("configuredThreshold", context.Options.RetractionMotionRatioThreshold),
                ("reciprocatingMovement", context.Result.Extrusion.ReciprocatingMovement),
                ("positiveExtrudedFilament", context.Result.Extrusion.PositiveExtrudedFilament)),
            null,
            "Retract and recovery motion is large relative to positive printing extrusion in this toolpath.",
            "The ratio is a toolpath-motion indicator, not a direct measurement of print time, wear, or quality.",
            ["REC008"]);
    }
}
