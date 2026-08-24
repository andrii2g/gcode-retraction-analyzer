using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Findings.Rules;

namespace GCode.RetractionAnalyzer.Analysis.Findings;

public sealed class FindingEngine
{
    private static readonly ImmutableArray<IFindingRule> Rules =
    [
        new ShortTravelRetractionRule(),
        new HighFrequencyRule(),
        new RetractionBurstRule(),
        new RetractionDistanceOutlierRule(),
        new RecoveryImbalanceRule(),
        new LayerConcentrationRule(),
        new LongTravelWithoutRetractionRule(),
        new RetractionOverheadRule(),
        new UnpairedRetractionRule(),
        new RapidCycleRule(),
    ];

    public ImmutableArray<Finding> Evaluate(AnalysisResult result)
    {
        FindingContext context = new(result);
        ImmutableArray<Finding>.Builder findings =
            ImmutableArray.CreateBuilder<Finding>();

        foreach (IFindingRule rule in Rules)
        {
            Finding? finding = rule.Evaluate(context);
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }

        return findings.ToImmutable();
    }
}

internal interface IFindingRule
{
    Finding? Evaluate(FindingContext context);
}
