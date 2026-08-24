using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Aggregation;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Analysis.Visualization;
using GCode.RetractionAnalyzer.Core.Parsing;

namespace GCode.RetractionAnalyzer.Analysis;

public sealed record AnalysisResult(
    AnalysisOptions Options,
    long ParsedLines,
    long RecognizedCommands,
    long UnknownCommands,
    long ParseIssueCount,
    ImmutableArray<GCodeParseIssue> ParseIssues,
    RetractionMetrics Retractions,
    ImmutableArray<LayerMetrics> Layers,
    FrequencyMetrics Frequency,
    TravelMetrics Travel,
    ExtrusionMetrics Extrusion,
    TimingMetrics Timing,
    VisualizationDataset Visualization,
    ImmutableArray<Finding> Findings,
    ImmutableArray<Recommendation> Recommendations,
    ThresholdSimulation ThresholdSimulation);
