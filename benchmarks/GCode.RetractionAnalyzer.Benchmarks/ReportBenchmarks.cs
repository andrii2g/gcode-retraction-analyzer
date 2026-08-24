using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Reporting;
using GCode.RetractionAnalyzer.Reporting.Html;
using GCode.RetractionAnalyzer.Reporting.Json;

namespace GCode.RetractionAnalyzer.Benchmarks;

internal static class ReportBenchmarks
{
    public static Task<BenchmarkMeasurement> MeasureJsonAsync(
        BenchmarkFixture fixture,
        AnalysisResult result,
        int warmups,
        int iterations) =>
        MeasureAsync(
            "JSON report",
            new JsonReportWriter(),
            fixture,
            result,
            warmups,
            iterations);

    public static Task<BenchmarkMeasurement> MeasureHtmlAsync(
        BenchmarkFixture fixture,
        AnalysisResult result,
        int warmups,
        int iterations) =>
        MeasureAsync(
            "HTML report",
            new HtmlReportWriter(),
            fixture,
            result,
            warmups,
            iterations);

    private static Task<BenchmarkMeasurement> MeasureAsync(
        string operation,
        IReportWriter writer,
        BenchmarkFixture fixture,
        AnalysisResult result,
        int warmups,
        int iterations)
    {
        ReportMetadata metadata = new(
            System.IO.Path.GetFileName(fixture.Path),
            fixture.SizeBytes,
            "benchmark");
        return MeasurementRunner.MeasureAsync(
            operation,
            fixture.SizeBytes,
            warmups,
            iterations,
            async () =>
            {
                await using CountingStream destination = new();
                await writer.WriteAsync(result, metadata, destination).ConfigureAwait(false);
                return new BenchmarkWork(
                    result.RecognizedCommands,
                    result.Retractions.CompletedCount,
                    destination.BytesWritten);
            });
    }

    private sealed class CountingStream : Stream
    {
        public long BytesWritten { get; private set; }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => BytesWritten;

        public override long Position
        {
            get => BytesWritten;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override Task FlushAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public override void Write(byte[] buffer, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            BytesWritten += count;
        }

        public override void Write(ReadOnlySpan<byte> buffer) =>
            BytesWritten += buffer.Length;

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BytesWritten += buffer.Length;
            return ValueTask.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) =>
            throw new NotSupportedException();
    }
}
