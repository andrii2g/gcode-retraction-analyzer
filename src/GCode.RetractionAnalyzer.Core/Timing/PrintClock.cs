namespace GCode.RetractionAnalyzer.Core.Timing;

public sealed class PrintClock
{
    public TimeSpan Elapsed { get; private set; }

    public long MovesWithUnavailableTiming { get; private set; }

    public bool IsTimelineReliable { get; private set; } = true;

    public TimeSpan Advance(TimingEstimate estimate)
    {
        TimeSpan start = Elapsed;

        if (estimate.IsAvailable)
        {
            Elapsed += estimate.Duration;
        }
        else
        {
            MovesWithUnavailableTiming++;
            IsTimelineReliable = false;
        }

        return start;
    }
}
