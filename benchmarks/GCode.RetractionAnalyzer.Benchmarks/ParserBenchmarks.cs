using GCode.RetractionAnalyzer.Core.Parsing;

namespace GCode.RetractionAnalyzer.Benchmarks;

internal static class ParserBenchmarks
{
    public static Task<BenchmarkMeasurement> MeasureAsync(
        BenchmarkFixture fixture,
        int warmups,
        int iterations)
    {
        return MeasurementRunner.MeasureAsync(
            "Parser",
            fixture.SizeBytes,
            warmups,
            iterations,
            async () =>
            {
                long commands = 0;
                await using FileStream stream = Open(fixture.Path);
                await foreach (GCodeLine line in GCodeReader.ReadAsync(stream).ConfigureAwait(false))
                {
                    GCodeParseResult parsed = GCodeTokenizer.Parse(line);
                    if (parsed.Command.Kind != GCodeCommandKind.Empty)
                    {
                        commands++;
                    }
                }

                if (commands != fixture.CommandCount)
                {
                    throw new InvalidOperationException(
                        $"Parser benchmark expected {fixture.CommandCount} commands but observed {commands}.");
                }

                return new BenchmarkWork(commands, fixture.RetractionCount);
            });
    }

    private static FileStream Open(string path) =>
        new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            128 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
}
