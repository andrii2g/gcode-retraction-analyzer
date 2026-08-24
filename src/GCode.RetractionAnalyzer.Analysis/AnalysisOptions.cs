using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Core.Common;

namespace GCode.RetractionAnalyzer.Analysis;

public sealed record AnalysisOptions
{
    public double Epsilon { get; init; } = Numeric.DefaultEpsilon;

    public ImmutableArray<double> RetractionDistanceHistogramBounds { get; init; } =
        [0.25, 0.5, 0.75, 1, 1.5, 2, 3, 5];

    public ImmutableArray<double> ProtectedTravelHistogramBounds { get; init; } =
        [0.5, 1, 2, 5, 10, 25, 50];

    public double ShortTravelThreshold { get; init; } = 1;

    public ImmutableArray<double> ShortTravelThresholds { get; init; } =
        [0.5, 1, 2, 5];

    public double ShortTravelFindingRatio { get; init; } = 0.2;

    public double HighFrequencyThreshold { get; init; } = 8;

    public int HighFrequencyWindowSeconds { get; init; } = 1;

    public int BurstFindingMinimumCount { get; init; } = 5;

    public double RetractionDistanceOutlierMultiplier { get; init; } = 1.75;

    public double RecoveryImbalanceTolerance { get; init; } = 0.05;

    public double LayerConcentrationThreshold { get; init; } = 0.5;

    public double LongUnretractedTravelThreshold { get; init; } = 10;

    public long LongUnretractedTravelCountThreshold { get; init; } = 1;

    public double RetractionMotionRatioThreshold { get; init; } = 1;

    public double RapidCycleFrequencyThreshold { get; init; } = 10;

    public double RapidCycleShortTravelRatioThreshold { get; init; } = 0.5;

    public int QuantileSampleCapacity { get; init; } = 8192;

    public int ScatterPointCap { get; init; } = 20_000;

    public int SpatialPointCap { get; init; } = 30_000;

    public int TimelinePointCap { get; init; } = 20_000;

    public int MaximumParseIssues { get; init; } = 100;

    public int MaximumBurstSummaries { get; init; } = 1000;

    public TimeSpan BurstGap { get; init; } = TimeSpan.FromMilliseconds(250);

    public long ProgressIntervalLines { get; init; } = 10_000;

    internal AnalysisOptions Validate()
    {
        ValidateNonNegativeFinite(Epsilon, nameof(Epsilon));
        ValidateIncreasing(
            RetractionDistanceHistogramBounds,
            nameof(RetractionDistanceHistogramBounds));
        ValidateIncreasing(
            ProtectedTravelHistogramBounds,
            nameof(ProtectedTravelHistogramBounds));
        ValidateNonNegativeFinite(ShortTravelThreshold, nameof(ShortTravelThreshold));
        ValidateIncreasing(ShortTravelThresholds, nameof(ShortTravelThresholds));
        ValidateRatio(ShortTravelFindingRatio, nameof(ShortTravelFindingRatio));
        ValidateNonNegativeFinite(HighFrequencyThreshold, nameof(HighFrequencyThreshold));
        if (HighFrequencyWindowSeconds is not (1 or 5 or 30))
        {
            throw new ArgumentOutOfRangeException(nameof(HighFrequencyWindowSeconds));
        }
        ValidateNonNegative(BurstFindingMinimumCount, nameof(BurstFindingMinimumCount));
        ValidateNonNegativeFinite(
            RetractionDistanceOutlierMultiplier,
            nameof(RetractionDistanceOutlierMultiplier));
        ValidateNonNegativeFinite(
            RecoveryImbalanceTolerance,
            nameof(RecoveryImbalanceTolerance));
        ValidateRatio(LayerConcentrationThreshold, nameof(LayerConcentrationThreshold));
        ValidateNonNegativeFinite(
            LongUnretractedTravelThreshold,
            nameof(LongUnretractedTravelThreshold));

        if (LongUnretractedTravelCountThreshold < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(LongUnretractedTravelCountThreshold));
        }

        ValidateNonNegativeFinite(
            RetractionMotionRatioThreshold,
            nameof(RetractionMotionRatioThreshold));
        ValidateNonNegativeFinite(
            RapidCycleFrequencyThreshold,
            nameof(RapidCycleFrequencyThreshold));
        ValidateRatio(
            RapidCycleShortTravelRatioThreshold,
            nameof(RapidCycleShortTravelRatioThreshold));

        if (QuantileSampleCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(QuantileSampleCapacity));
        }

        ValidateNonNegative(ScatterPointCap, nameof(ScatterPointCap));
        ValidateNonNegative(SpatialPointCap, nameof(SpatialPointCap));
        ValidateNonNegative(TimelinePointCap, nameof(TimelinePointCap));
        ValidateNonNegative(MaximumParseIssues, nameof(MaximumParseIssues));
        ValidateNonNegative(MaximumBurstSummaries, nameof(MaximumBurstSummaries));

        if (BurstGap < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(BurstGap));
        }

        if (ProgressIntervalLines <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ProgressIntervalLines));
        }

        return this;
    }

    private static void ValidateIncreasing(
        ImmutableArray<double> values,
        string parameterName)
    {
        if (values.IsDefault)
        {
            throw new ArgumentException("Values must be initialized.", parameterName);
        }

        for (int index = 0; index < values.Length; index++)
        {
            if (!double.IsFinite(values[index]) || values[index] < 0)
            {
                throw new ArgumentException(
                    "Values must be finite and non-negative.",
                    parameterName);
            }

            if (index > 0 && values[index] <= values[index - 1])
            {
                throw new ArgumentException(
                    "Values must be strictly increasing.",
                    parameterName);
            }
        }
    }

    private static void ValidateRatio(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0 || value > 1)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static void ValidateNonNegative(int value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static void ValidateNonNegativeFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}
