using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Analysis.Visualization;
using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.Retractions;
using GCode.RetractionAnalyzer.Core.State;
using GCode.RetractionAnalyzer.Core.Statistics;
using GCode.RetractionAnalyzer.Core.Timing;

namespace GCode.RetractionAnalyzer.Analysis.Aggregation;

internal sealed class AnalysisAggregator
{
    private readonly AnalysisOptions _options;
    private readonly RunningStatistics _retractDistance = new();
    private readonly RunningStatistics _recoveryDistance = new();
    private readonly RunningStatistics _recoveryDelta = new();
    private readonly RunningStatistics _protectedTravel = new();
    private readonly QuantileEstimator _retractQuantiles;
    private readonly QuantileEstimator _protectedTravelQuantiles;
    private readonly Histogram _retractHistogram;
    private readonly Histogram _protectedTravelHistogram;
    private readonly Dictionary<double, long> _shortTravelCounts;
    private readonly Dictionary<int, LayerAccumulator> _layers = [];
    private readonly SlidingWindowCounter _oneSecond = new(TimeSpan.FromSeconds(1));
    private readonly SlidingWindowCounter _fiveSeconds = new(TimeSpan.FromSeconds(5));
    private readonly SlidingWindowCounter _thirtySeconds = new(TimeSpan.FromSeconds(30));
    private readonly DeterministicSampler<TimelinePoint> _timeline;
    private readonly DeterministicSampler<ScatterPoint> _scatter;
    private readonly DeterministicSampler<SpatialPoint> _spatial;
    private readonly List<BurstSummary> _bursts;
    private BurstAccumulator? _currentBurst;
    private long _droppedBursts;
    private bool _burstFinalized;
    private long _completedRetractions;
    private long _incompleteRetractions;
    private double _printingXY;
    private double _travelXY;
    private double _totalXYZ;
    private long _travelMoveCount;
    private long _longUnretractedTravelCount;
    private double _longUnretractedTravelXY;
    private double _positiveExtrusion;
    private double _backwardMovement;
    private double _recoveryMovement;
    private TimeSpan _estimatedTime;
    private long _timedMoves;
    private long _untimedMoves;

    public AnalysisAggregator(AnalysisOptions options)
    {
        _options = options;
        _retractQuantiles = new QuantileEstimator(options.QuantileSampleCapacity, seed: 173);
        _protectedTravelQuantiles = new QuantileEstimator(options.QuantileSampleCapacity, seed: 271);
        _retractHistogram = new Histogram(options.RetractionDistanceHistogramBounds);
        _protectedTravelHistogram = new Histogram(options.ProtectedTravelHistogramBounds);
        _shortTravelCounts = options.ShortTravelThresholds
            .Append(options.ShortTravelThreshold)
            .Distinct()
            .Order()
            .ToDictionary(value => value, _ => 0L);
        _timeline = new DeterministicSampler<TimelinePoint>(options.TimelinePointCap, seed: 367);
        _scatter = new DeterministicSampler<ScatterPoint>(options.ScatterPointCap, seed: 463);
        _spatial = new DeterministicSampler<SpatialPoint>(options.SpatialPointCap, seed: 557);
        _bursts = new List<BurstSummary>(Math.Min(options.MaximumBurstSummaries, 1024));
    }

    public void ObserveMove(
        MoveState move,
        TimingEstimate timing,
        double outstandingDebtBeforeMove)
    {
        ArgumentNullException.ThrowIfNull(move);

        double xyDistance = move.Geometry.XYDistance;
        double xyzDistance = move.Geometry.XYZDistance;
        _totalXYZ += xyzDistance;

        if (timing.IsAvailable)
        {
            _estimatedTime += timing.Duration;
            _timedMoves++;
        }
        else
        {
            _untimedMoves++;
        }

        if (Numeric.IsNegative(move.DeltaE, _options.Epsilon))
        {
            _backwardMovement += Math.Abs(move.DeltaE);
            return;
        }

        if (Numeric.IsPositive(move.DeltaE, _options.Epsilon))
        {
            double positiveBeyondRecovery;
            if (outstandingDebtBeforeMove > _options.Epsilon)
            {
                _recoveryMovement += move.DeltaE;
                positiveBeyondRecovery = Math.Max(
                    0,
                    move.DeltaE - outstandingDebtBeforeMove);
            }
            else
            {
                positiveBeyondRecovery = move.DeltaE;
            }

            _positiveExtrusion += positiveBeyondRecovery;
            if (positiveBeyondRecovery > _options.Epsilon &&
                xyDistance > _options.Epsilon)
            {
                _printingXY += xyDistance;
            }

            return;
        }

        if (xyzDistance > _options.Epsilon)
        {
            _travelMoveCount++;
            _travelXY += xyDistance;
            if (outstandingDebtBeforeMove <= _options.Epsilon &&
                xyDistance >= _options.LongUnretractedTravelThreshold)
            {
                _longUnretractedTravelCount++;
                _longUnretractedTravelXY += xyDistance;
            }
        }
    }

    public void ObserveEpisode(RetractionEpisode episode)
    {
        ArgumentNullException.ThrowIfNull(episode);

        LayerAccumulator layer = GetLayer(episode.StartLayer, episode.RetractPosition.Z);

        if (!episode.IsComplete)
        {
            _incompleteRetractions++;
            layer.IncompleteRetractions++;
            return;
        }

        _completedRetractions++;
        _retractDistance.Add(episode.RetractDistance);
        _recoveryDistance.Add(episode.RecoveryDistance);
        _recoveryDelta.Add(episode.RecoveryDelta);
        _protectedTravel.Add(episode.ProtectedTravelXY);
        _retractQuantiles.Add(episode.RetractDistance);
        _protectedTravelQuantiles.Add(episode.ProtectedTravelXY);
        _retractHistogram.Add(episode.RetractDistance);
        _protectedTravelHistogram.Add(episode.ProtectedTravelXY);

        foreach (double threshold in _shortTravelCounts.Keys)
        {
            if (episode.ProtectedTravelXY < threshold)
            {
                _shortTravelCounts[threshold]++;
            }
        }

        layer.CompletedRetractions++;
        layer.RetractDistance.Add(episode.RetractDistance);
        layer.ProtectedTravel.Add(episode.ProtectedTravelXY);
        if (episode.ProtectedTravelXY < _options.ShortTravelThreshold)
        {
            layer.ShortTravelRetractions++;
        }

        _scatter.Add(new ScatterPoint(
            episode.SequenceId,
            episode.StartLayer,
            episode.RetractDistance,
            episode.ProtectedTravelXY));
        _spatial.Add(new SpatialPoint(
            episode.SequenceId,
            episode.RetractPosition.X,
            episode.RetractPosition.Y,
            episode.StartLayer,
            episode.ProtectedTravelXY));

        if (episode.EstimatedRetractTimestamp is TimeSpan timestamp)
        {
            _oneSecond.Add(timestamp);
            _fiveSeconds.Add(timestamp);
            _thirtySeconds.Add(timestamp);
            _timeline.Add(new TimelinePoint(
                episode.SequenceId,
                timestamp.TotalSeconds,
                episode.StartLayer,
                episode.RetractDistance,
                episode.ProtectedTravelXY));
            ObserveBurst(episode, timestamp);
        }
    }

    public AnalysisResult Build(
        long parsedLines,
        long recognizedCommands,
        long unknownCommands,
        long parseIssueCount,
        ImmutableArray<Core.Parsing.GCodeParseIssue> parseIssues)
    {
        FinalizeCurrentBurst();

        ImmutableArray<LayerMetrics> layers = _layers
            .Values
            .OrderBy(layer => layer.LayerIndex)
            .Select(layer => layer.Snapshot())
            .ToImmutableArray();

        long maximumRetractionsPerLayer = layers.Length == 0
            ? 0
            : layers.Max(layer => layer.CompletedRetractions);
        double? concentration = CalculateTopTenPercentConcentration(layers);

        double? perPrintedMeter = _printingXY > _options.Epsilon
            ? _completedRetractions / (_printingXY / 1000)
            : null;
        double reciprocating = _backwardMovement + _recoveryMovement;
        double? reciprocationRatio = _positiveExtrusion > _options.Epsilon
            ? reciprocating / _positiveExtrusion
            : null;

        RetractionMetrics retractions = new(
            _completedRetractions,
            _incompleteRetractions,
            _retractDistance.Snapshot(),
            _recoveryDistance.Snapshot(),
            _recoveryDelta.Snapshot(),
            _protectedTravel.Snapshot(),
            SnapshotQuantiles(_retractQuantiles),
            SnapshotQuantiles(_protectedTravelQuantiles),
            _retractHistogram.Snapshot(),
            _protectedTravelHistogram.Snapshot(),
            _shortTravelCounts.ToImmutableDictionary(),
            perPrintedMeter,
            maximumRetractionsPerLayer,
            concentration);

        FrequencyMetrics frequency = new(
            _oneSecond.PeakFrequency,
            _fiveSeconds.PeakFrequency,
            _thirtySeconds.PeakFrequency,
            _bursts.ToImmutableArray(),
            _droppedBursts);

        TravelMetrics travel = new(
            _printingXY,
            _travelXY,
            _totalXYZ,
            _travelMoveCount,
            _longUnretractedTravelCount,
            _longUnretractedTravelXY);
        ExtrusionMetrics extrusion = new(
            _positiveExtrusion,
            _backwardMovement,
            _recoveryMovement,
            reciprocating,
            reciprocationRatio);
        TimingMetrics timing = new(
            _estimatedTime,
            _timedMoves,
            _untimedMoves,
            _untimedMoves == 0);

        ImmutableArray<LayerSeriesPoint> layerSeries = layers
            .Select(layer => new LayerSeriesPoint(
                layer.LayerIndex,
                layer.PrintableZ,
                layer.CompletedRetractions))
            .ToImmutableArray();
        VisualizationDataset visualization = new(
            layerSeries,
            _timeline.Snapshot().ToImmutableArray(),
            _scatter.Snapshot().ToImmutableArray(),
            _spatial.Snapshot().ToImmutableArray(),
            _completedRetractions);

        return new AnalysisResult(
            _options,
            parsedLines,
            recognizedCommands,
            unknownCommands,
            parseIssueCount,
            parseIssues,
            retractions,
            layers,
            frequency,
            travel,
            extrusion,
            timing,
            visualization,
            [],
            [],
            new ThresholdSimulation([], ThresholdSimulator.RequiredCaveat));
    }

    private static QuantileSummary SnapshotQuantiles(QuantileEstimator estimator)
    {
        return new QuantileSummary(
            estimator.Estimate(0.5),
            estimator.Estimate(0.9),
            estimator.Estimate(0.95),
            estimator.Estimate(0.99),
            estimator.Count,
            estimator.SampleCount);
    }

    private LayerAccumulator GetLayer(int layerIndex, double printableZ)
    {
        if (!_layers.TryGetValue(layerIndex, out LayerAccumulator? layer))
        {
            layer = new LayerAccumulator(layerIndex, printableZ);
            _layers.Add(layerIndex, layer);
        }

        return layer;
    }

    private void ObserveBurst(RetractionEpisode episode, TimeSpan timestamp)
    {
        if (_currentBurst is null)
        {
            _currentBurst = BurstAccumulator.Start(episode, timestamp);
            return;
        }

        if (timestamp - _currentBurst.LastTimestamp <= _options.BurstGap)
        {
            _currentBurst.Add(episode, timestamp);
            return;
        }

        FinalizeCurrentBurst();
        _burstFinalized = false;
        _currentBurst = BurstAccumulator.Start(episode, timestamp);
    }

    private void FinalizeCurrentBurst()
    {
        if (_burstFinalized || _currentBurst is null)
        {
            return;
        }

        if (_currentBurst.Count >= 2)
        {
            if (_bursts.Count < _options.MaximumBurstSummaries)
            {
                _bursts.Add(_currentBurst.Snapshot());
            }
            else
            {
                _droppedBursts++;
            }
        }

        _currentBurst = null;
        _burstFinalized = true;
    }

    private double? CalculateTopTenPercentConcentration(
        ImmutableArray<LayerMetrics> layers)
    {
        if (_completedRetractions == 0 || layers.Length == 0)
        {
            return null;
        }

        int layerCount = Math.Max(1, (int)Math.Ceiling(layers.Length * 0.1));
        long topRetractions = layers
            .OrderByDescending(layer => layer.CompletedRetractions)
            .Take(layerCount)
            .Sum(layer => layer.CompletedRetractions);
        return (double)topRetractions / _completedRetractions;
    }

    private sealed class LayerAccumulator
    {
        public LayerAccumulator(int layerIndex, double printableZ)
        {
            LayerIndex = layerIndex;
            PrintableZ = printableZ;
        }

        public int LayerIndex { get; }

        public double PrintableZ { get; }

        public long CompletedRetractions { get; set; }

        public long IncompleteRetractions { get; set; }

        public long ShortTravelRetractions { get; set; }

        public RunningStatistics RetractDistance { get; } = new();

        public RunningStatistics ProtectedTravel { get; } = new();

        public LayerMetrics Snapshot()
        {
            return new LayerMetrics(
                LayerIndex,
                PrintableZ,
                CompletedRetractions,
                IncompleteRetractions,
                ShortTravelRetractions,
                RetractDistance.Snapshot(),
                ProtectedTravel.Snapshot());
        }
    }

    private sealed class BurstAccumulator
    {
        private double _totalProtectedTravel;

        private BurstAccumulator(RetractionEpisode episode, TimeSpan timestamp)
        {
            Count = 1;
            StartTimestamp = timestamp;
            LastTimestamp = timestamp;
            TotalRetractDistance = episode.RetractDistance;
            _totalProtectedTravel = episode.ProtectedTravelXY;
            MinimumLayer = episode.StartLayer;
            MaximumLayer = episode.EndLayer;
            MinimumX = episode.RetractPosition.X;
            MinimumY = episode.RetractPosition.Y;
            MaximumX = episode.RetractPosition.X;
            MaximumY = episode.RetractPosition.Y;
        }

        public int Count { get; private set; }

        public TimeSpan StartTimestamp { get; }

        public TimeSpan LastTimestamp { get; private set; }

        public double TotalRetractDistance { get; private set; }

        public int MinimumLayer { get; private set; }

        public int MaximumLayer { get; private set; }

        public double MinimumX { get; private set; }

        public double MinimumY { get; private set; }

        public double MaximumX { get; private set; }

        public double MaximumY { get; private set; }

        public static BurstAccumulator Start(
            RetractionEpisode episode,
            TimeSpan timestamp)
        {
            return new BurstAccumulator(episode, timestamp);
        }

        public void Add(RetractionEpisode episode, TimeSpan timestamp)
        {
            Count++;
            LastTimestamp = timestamp;
            TotalRetractDistance += episode.RetractDistance;
            _totalProtectedTravel += episode.ProtectedTravelXY;
            MinimumLayer = Math.Min(MinimumLayer, episode.StartLayer);
            MaximumLayer = Math.Max(MaximumLayer, episode.EndLayer);
            MinimumX = Math.Min(MinimumX, episode.RetractPosition.X);
            MinimumY = Math.Min(MinimumY, episode.RetractPosition.Y);
            MaximumX = Math.Max(MaximumX, episode.RetractPosition.X);
            MaximumY = Math.Max(MaximumY, episode.RetractPosition.Y);
        }

        public BurstSummary Snapshot()
        {
            return new BurstSummary(
                Count,
                StartTimestamp,
                LastTimestamp,
                TotalRetractDistance,
                _totalProtectedTravel / Count,
                MinimumLayer,
                MaximumLayer,
                MinimumX,
                MinimumY,
                MaximumX,
                MaximumY);
        }
    }
}
