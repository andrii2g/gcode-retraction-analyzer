using System.Text;

namespace GCode.RetractionAnalyzer.Benchmarks;

internal sealed record BenchmarkFixture(
    string Path,
    long SizeBytes,
    long CommandCount,
    long RetractionCount)
{
    private const string Header = """
        G91
        M83

        """;

    private const string Cycle = """
        G1 X1 E0.02 F6000
        G1 E-0.8 F2400
        G0 X0.5 F9000
        G1 E0.8 F2400

        """;

    public static async Task<BenchmarkFixture> CreateAsync(
        string directory,
        int requestedMebibytes,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestedMebibytes);
        Directory.CreateDirectory(directory);
        string path = System.IO.Path.Combine(directory, $"generated-{requestedMebibytes}MiB.gcode");
        long requestedBytes = requestedMebibytes * 1024L * 1024L;
        int headerBytes = Encoding.UTF8.GetByteCount(Header);
        int cycleBytes = Encoding.UTF8.GetByteCount(Cycle);
        long cycles = Math.Max(1, (requestedBytes - headerBytes) / cycleBytes);

        await using FileStream stream = new(
            path, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using StreamWriter writer = new(
            stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 128 * 1024);
        await writer.WriteAsync(Header.AsMemory(), cancellationToken).ConfigureAwait(false);

        const int CyclesPerChunk = 1024;
        StringBuilder builder = new(Cycle.Length * CyclesPerChunk);
        for (int index = 0; index < CyclesPerChunk; index++)
        {
            builder.Append(Cycle);
        }

        string chunk = builder.ToString();
        long fullChunks = cycles / CyclesPerChunk;
        int remainder = (int)(cycles % CyclesPerChunk);
        for (long index = 0; index < fullChunks; index++)
        {
            await writer.WriteAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        for (int index = 0; index < remainder; index++)
        {
            await writer.WriteAsync(Cycle.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return new BenchmarkFixture(path, stream.Length, 2 + (cycles * 4), cycles);
    }
}
