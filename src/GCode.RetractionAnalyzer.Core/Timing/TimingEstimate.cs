namespace GCode.RetractionAnalyzer.Core.Timing;

public readonly record struct TimingEstimate(
    TimeSpan Duration,
    bool IsAvailable,
    string? UnavailableReason)
{
    public static TimingEstimate Unavailable(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new TimingEstimate(TimeSpan.Zero, false, reason);
    }

    public static TimingEstimate Available(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(duration),
                duration,
                "Duration must not be negative.");
        }

        return new TimingEstimate(duration, true, null);
    }
}
