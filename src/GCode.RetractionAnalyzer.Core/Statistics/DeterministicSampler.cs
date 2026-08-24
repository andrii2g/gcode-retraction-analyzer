namespace GCode.RetractionAnalyzer.Core.Statistics;

public sealed class DeterministicSampler<T>
{
    private readonly List<SampledItem> _middleSamples;
    private readonly Random _random;
    private SampledItem? _first;
    private SampledItem? _latest;
    private long _middleCandidateCount;
    private long _count;

    public DeterministicSampler(int capacity, int seed = 173)
    {
        if (capacity < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                "Capacity must not be negative.");
        }

        Capacity = capacity;
        _middleSamples = new List<SampledItem>(Math.Max(0, capacity - 2));
        _random = new Random(seed);
    }

    public int Capacity { get; }

    public long ObservedCount => _count;

    public int SampleCount => SnapshotItems().Count;

    public void Add(T value)
    {
        SampledItem item = new(_count, value);
        _count++;

        if (Capacity == 0)
        {
            return;
        }

        if (_first is null)
        {
            _first = item;
            _latest = item;
            return;
        }

        if (Capacity == 1)
        {
            return;
        }

        SampledItem previousLatest = _latest!;
        _latest = item;

        if (previousLatest.Index == _first.Index)
        {
            return;
        }

        int middleCapacity = Capacity - 2;
        if (middleCapacity == 0)
        {
            return;
        }

        _middleCandidateCount++;
        if (_middleSamples.Count < middleCapacity)
        {
            _middleSamples.Add(previousLatest);
            return;
        }

        long candidate = _random.NextInt64(_middleCandidateCount);
        if (candidate < middleCapacity)
        {
            _middleSamples[(int)candidate] = previousLatest;
        }
    }

    public IReadOnlyList<T> Snapshot()
    {
        return SnapshotItems()
            .OrderBy(sample => sample.Index)
            .Select(sample => sample.Value)
            .ToArray();
    }

    private List<SampledItem> SnapshotItems()
    {
        if (_first is null)
        {
            return [];
        }

        if (Capacity == 1 || _latest is null || _latest.Index == _first.Index)
        {
            return [_first];
        }

        List<SampledItem> result = new(_middleSamples.Count + 2)
        {
            _first,
        };
        result.AddRange(_middleSamples);
        result.Add(_latest);
        return result;
    }

    private sealed record SampledItem(long Index, T Value);
}
