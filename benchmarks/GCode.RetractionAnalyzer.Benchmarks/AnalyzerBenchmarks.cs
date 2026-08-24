using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Benchmarks;

internal sealed class AnalyzerBenchmarks
{
    public AnalysisResult? LastResult { get; private set; }

    public Task<BenchmarkMeasurement> MeasureAsync(
        BenchmarkFixture fixture,
        int warmups,
        int iterations)
    {
        AnalysisOptions options = new()
        {
            ScatterPointCap = 20_000,
            SpatialPointCap = 30_000,
            TimelinePointCap = 20_000,
        };
        return MeasurementRunner.MeasureAsync(
            "Analyzer",
            fixture.SizeBytes,
            warmups,
            iterations,
            async () =>
            {
                await using FileStream stream = new(
                    fixture.Path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    128 * 1024,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
                LastResult = await new Analyzer()
                    .AnalyzeAsync(stream, options)
                    .ConfigureAwait(false);
                if (LastResult.RecognizedCommands != fixture.CommandCount)
                {
                    throw new InvalidOperationException(
                        $"Analyzer benchmark expected {fixture.CommandCount} commands but observed {LastResult.RecognizedCommands}.");
                }

                return new BenchmarkWork(
                    LastResult.RecognizedCommands,
                    LastResult.Retractions.CompletedCount);
            });
    }
}
