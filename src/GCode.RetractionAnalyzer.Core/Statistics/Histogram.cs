using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Core.Statistics;

public sealed record HistogramSnapshot(
    ImmutableArray<double> UpperBounds,
    ImmutableArray<long> Counts);

public sealed class Histogram
{
    private readonly double[] _upperBounds;
    private readonly long[] _counts;

    public Histogram(IEnumerable<double> upperBounds)
    {
        ArgumentNullException.ThrowIfNull(upperBounds);

        _upperBounds = upperBounds.ToArray();
        if (_upperBounds.Any(bound => !double.IsFinite(bound)))
        {
            throw new ArgumentException("Histogram bounds must be finite.", nameof(upperBounds));
        }

        for (int index = 1; index < _upperBounds.Length; index++)
        {
            if (_upperBounds[index] <= _upperBounds[index - 1])
            {
                throw new ArgumentException(
                    "Histogram bounds must be strictly increasing.",
                    nameof(upperBounds));
            }
        }

        _counts = new long[_upperBounds.Length + 1];
    }

    public void Add(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "Histogram values must be finite.");
        }

        int bucket = Array.BinarySearch(_upperBounds, value);
        bucket = bucket >= 0 ? bucket + 1 : ~bucket;
        _counts[bucket]++;
    }

    public HistogramSnapshot Snapshot()
    {
        return new HistogramSnapshot(
            ImmutableArray.Create(_upperBounds),
            ImmutableArray.Create(_counts));
    }
}
