using System.Diagnostics;

namespace GCode.RetractionAnalyzer.Benchmarks;

internal sealed record BenchmarkWork(
    long Commands,
    long Retractions,
    long OutputBytes = 0);

internal sealed record BenchmarkMeasurement(
    string Operation,
    long InputBytes,
    int Iterations,
    double ElapsedMilliseconds,
    double MebibytesPerSecond,
    double CommandsPerSecond,
    long AllocatedBytes,
    double AllocatedBytesPerCommand,
    double? AllocatedBytesPerRetraction,
    long OutputBytes,
    long ManagedHeapAfterBytes,
    long ProcessPeakWorkingSetBytes);

internal static class MeasurementRunner
{
    public static async Task<BenchmarkMeasurement> MeasureAsync(
        string operation,
        long inputBytes,
        int warmupCount,
        int iterationCount,
        Func<Task<BenchmarkWork>> operationBody)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(warmupCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterationCount);
        ArgumentNullException.ThrowIfNull(operationBody);

        for (int index = 0; index < warmupCount; index++)
        {
            await operationBody().ConfigureAwait(false);
        }

        long totalTicks = 0;
        long totalAllocated = 0;
        long maximumHeap = 0;
        long maximumWorkingSet = 0;
        BenchmarkWork last = new(0, 0);
        for (int index = 0; index < iterationCount; index++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            long started = Stopwatch.GetTimestamp();
            last = await operationBody().ConfigureAwait(false);
            long elapsed = Stopwatch.GetTimestamp() - started;
            long allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
            totalTicks += elapsed;
            totalAllocated += allocated;
            maximumHeap = Math.Max(maximumHeap, GC.GetTotalMemory(forceFullCollection: false));
            using Process process = Process.GetCurrentProcess();
            process.Refresh();
            maximumWorkingSet = Math.Max(maximumWorkingSet, process.PeakWorkingSet64);
        }

        double elapsedSeconds = (double)totalTicks / Stopwatch.Frequency / iterationCount;
        long allocatedBytes = totalAllocated / iterationCount;
        double commandsPerSecond = elapsedSeconds == 0 ? 0 : last.Commands / elapsedSeconds;
        return new BenchmarkMeasurement(
            operation,
            inputBytes,
            iterationCount,
            elapsedSeconds * 1000,
            elapsedSeconds == 0 ? 0 : inputBytes / 1024d / 1024d / elapsedSeconds,
            commandsPerSecond,
            allocatedBytes,
            last.Commands == 0 ? 0 : (double)allocatedBytes / last.Commands,
            last.Retractions == 0 ? null : (double)allocatedBytes / last.Retractions,
            last.OutputBytes,
            maximumHeap,
            maximumWorkingSet);
    }
}
