using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Analysis.Visualization;

public sealed record VisualizationDataset(
    ImmutableArray<LayerSeriesPoint> Layers,
    ImmutableArray<TimelinePoint> Timeline,
    ImmutableArray<ScatterPoint> Scatter,
    ImmutableArray<SpatialPoint> Spatial,
    long ObservedCompletedEpisodes);
