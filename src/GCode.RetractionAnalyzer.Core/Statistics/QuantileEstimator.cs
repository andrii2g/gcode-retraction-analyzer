namespace GCode.RetractionAnalyzer.Core.Statistics;

public sealed class QuantileEstimator
{
    private readonly double[] _samples;
    private readonly Random _random;
    private long _count;

    public QuantileEstimator(int maximumSamples, int seed = 173)
    {
        if (maximumSamples <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumSamples),
                maximumSamples,
                "Sample capacity must be positive.");
        }

        _samples = new double[maximumSamples];
        _random = new Random(seed);
    }

    public long Count => _count;

    public int SampleCount => (int)Math.Min(_count, _samples.Length);

    public int MaximumSamples => _samples.Length;

    public void Add(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "Quantile values must be finite.");
        }

        _count++;

        if (_count <= _samples.Length)
        {
            _samples[_count - 1] = value;
            return;
        }

        long candidate = _random.NextInt64(_count);
        if (candidate < _samples.Length)
        {
            _samples[candidate] = value;
        }
    }

    public double? Estimate(double quantile)
    {
        if (!double.IsFinite(quantile) || quantile < 0 || quantile > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantile),
                quantile,
                "Quantile must be between zero and one.");
        }

        int length = SampleCount;
        if (length == 0)
        {
            return null;
        }

        double[] sorted = new double[length];
        Array.Copy(_samples, sorted, length);
        Array.Sort(sorted);

        double position = quantile * (length - 1);
        int lower = (int)Math.Floor(position);
        int upper = (int)Math.Ceiling(position);
        if (lower == upper)
        {
            return sorted[lower];
        }

        double fraction = position - lower;
        return sorted[lower] + ((sorted[upper] - sorted[lower]) * fraction);
    }
}
