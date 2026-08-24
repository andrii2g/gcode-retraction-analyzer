using GCode.RetractionAnalyzer.Core.Statistics;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class StatisticsTests
{
    [Fact]
    public void Running_statistics_compute_exact_streaming_summary()
    {
        RunningStatistics statistics = new();
        statistics.Add(2);
        statistics.Add(4);
        statistics.Add(9);

        StatisticsSummary result = statistics.Snapshot();

        Assert.Equal(3, result.Count);
        AssertClose(15, result.Sum);
        AssertClose(2, result.Minimum!.Value);
        AssertClose(9, result.Maximum!.Value);
        AssertClose(5, result.Mean!.Value);
    }

    [Fact]
    public void Histogram_uses_exclusive_upper_bound_buckets()
    {
        Histogram histogram = new([0.5, 1, 2]);
        histogram.Add(0.2);
        histogram.Add(0.5);
        histogram.Add(0.9);
        histogram.Add(1);
        histogram.Add(3);

        HistogramSnapshot result = histogram.Snapshot();

        Assert.Equal([1L, 2L, 1L, 1L], result.Counts);
    }

    [Fact]
    public void Sliding_window_uses_open_left_and_closed_right_interval()
    {
        SlidingWindowCounter counter = new(TimeSpan.FromSeconds(1));
        counter.Add(TimeSpan.Zero);
        counter.Add(TimeSpan.FromSeconds(0.1));
        counter.Add(TimeSpan.FromSeconds(0.2));
        counter.Add(TimeSpan.FromSeconds(1));
        counter.Add(TimeSpan.FromSeconds(1.5));

        Assert.Equal(3, counter.PeakCount);
        AssertClose(3, counter.PeakFrequency);
    }

    [Fact]
    public void Quantile_estimator_is_bounded_deterministic_and_accurate_for_uniform_data()
    {
        QuantileEstimator first = new(maximumSamples: 1000, seed: 42);
        QuantileEstimator second = new(maximumSamples: 1000, seed: 42);

        for (int value = 1; value <= 100_000; value++)
        {
            first.Add(value);
            second.Add(value);
        }

        Assert.Equal(100_000, first.Count);
        Assert.Equal(1000, first.SampleCount);
        Assert.Equal(first.Estimate(0.5), second.Estimate(0.5));
        Assert.Equal(first.Estimate(0.9), second.Estimate(0.9));
        Assert.InRange(first.Estimate(0.5)!.Value, 45_000, 55_000);
        Assert.InRange(first.Estimate(0.9)!.Value, 85_000, 95_000);
    }

    [Fact]
    public void Deterministic_sampler_is_capped_repeatable_and_preserves_endpoints()
    {
        DeterministicSampler<int> first = new(capacity: 10, seed: 42);
        DeterministicSampler<int> second = new(capacity: 10, seed: 42);

        for (int value = 0; value < 1000; value++)
        {
            first.Add(value);
            second.Add(value);
        }

        IReadOnlyList<int> firstResult = first.Snapshot();
        IReadOnlyList<int> secondResult = second.Snapshot();

        Assert.Equal(10, firstResult.Count);
        Assert.Equal(firstResult, secondResult);
        Assert.Equal(0, firstResult[0]);
        Assert.Equal(999, firstResult[^1]);
        Assert.Equal(1000, first.ObservedCount);
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }
}
