namespace GCode.RetractionAnalyzer.Core.Statistics;

public sealed record StatisticsSummary(
    long Count,
    double Sum,
    double? Minimum,
    double? Maximum,
    double? Mean);

public sealed class RunningStatistics
{
    public long Count { get; private set; }

    public double Sum { get; private set; }

    public double? Minimum { get; private set; }

    public double? Maximum { get; private set; }

    public double? Mean => Count == 0 ? null : Sum / Count;

    public void Add(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "Statistics require finite values.");
        }

        Count++;
        Sum += value;
        Minimum = Minimum is null ? value : Math.Min(Minimum.Value, value);
        Maximum = Maximum is null ? value : Math.Max(Maximum.Value, value);
    }

    public StatisticsSummary Snapshot()
    {
        return new StatisticsSummary(Count, Sum, Minimum, Maximum, Mean);
    }
}
