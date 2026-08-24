using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Findings;

public sealed record FindingRegion(
    int? MinimumLayer,
    int? MaximumLayer,
    double? StartSeconds,
    double? EndSeconds,
    double? MinimumX,
    double? MinimumY,
    double? MaximumX,
    double? MaximumY);

public sealed record Finding(
    FindingCode Code,
    FindingSeverity Severity,
    string Title,
    ImmutableDictionary<string, double> Evidence,
    FindingRegion? Region,
    string Interpretation,
    string ConfidenceAndCaveats,
    ImmutableArray<string> RecommendationIds)
{
    public string CodeText => Code.ToString().ToUpperInvariant();
}

internal static class FindingEvidence
{
    public static ImmutableDictionary<string, double> Create(
        params (string Name, double Value)[] values)
    {
        return values.ToImmutableDictionary(value => value.Name, value => value.Value);
    }
}
