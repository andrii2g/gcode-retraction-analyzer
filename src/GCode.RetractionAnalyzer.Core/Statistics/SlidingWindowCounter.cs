namespace GCode.RetractionAnalyzer.Core.Statistics;

public sealed class SlidingWindowCounter
{
    private readonly Queue<TimeSpan> _timestamps = new();
    private TimeSpan? _lastTimestamp;

    public SlidingWindowCounter(TimeSpan window)
    {
        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                window,
                "Window must be positive.");
        }

        Window = window;
    }

    public TimeSpan Window { get; }

    public long EventCount { get; private set; }

    public int PeakCount { get; private set; }

    public double PeakFrequency => PeakCount / Window.TotalSeconds;

    public void Add(TimeSpan timestamp)
    {
        if (_lastTimestamp is TimeSpan lastTimestamp && timestamp < lastTimestamp)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timestamp),
                timestamp,
                "Timestamps must be nondecreasing.");
        }

        _lastTimestamp = timestamp;
        _timestamps.Enqueue(timestamp);
        EventCount++;

        TimeSpan cutoff = timestamp - Window;
        while (_timestamps.Count > 0 && _timestamps.Peek() <= cutoff)
        {
            _timestamps.Dequeue();
        }

        PeakCount = Math.Max(PeakCount, _timestamps.Count);
    }
}
