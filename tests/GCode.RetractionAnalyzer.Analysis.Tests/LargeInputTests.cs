using System.Text;
using Xunit;

namespace GCode.RetractionAnalyzer.Analysis.Tests;

public sealed class LargeInputTests
{
    private const int CommandCount = 1_000_000;

    [Fact]
    public async Task Million_command_file_completes_with_exact_totals_and_bounded_results()
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string generatedDirectory = Path.Combine(repositoryRoot, "artifacts", "generated-tests");
        Directory.CreateDirectory(generatedDirectory);
        string path = Path.Combine(
            generatedDirectory,
            $"million-commands-{Guid.NewGuid():N}.gcode");

        try
        {
            await GenerateFileAsync(path, TestContext.Current.CancellationToken);
            long retainedBefore = GC.GetTotalMemory(forceFullCollection: true);

            await using FileStream stream = new(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            AnalysisOptions options = new()
            {
                ScatterPointCap = 10,
                SpatialPointCap = 10,
                TimelinePointCap = 10,
            };

            AnalysisResult result = await new Analyzer().AnalyzeAsync(
                stream,
                options,
                cancellationToken: TestContext.Current.CancellationToken);
            long retainedAfter = GC.GetTotalMemory(forceFullCollection: true);

            Assert.Equal(CommandCount + 2L, result.ParsedLines);
            Assert.Equal(CommandCount + 2L, result.RecognizedCommands);
            AssertClose(CommandCount, result.Travel.PrintingXYDistance);
            AssertClose(CommandCount * 0.01, result.Extrusion.PositiveExtrudedFilament);
            Assert.Equal(0, result.Retractions.CompletedCount);
            Assert.True(result.Layers.Length <= 1);
            Assert.True(retainedAfter - retainedBefore < 64L * 1024 * 1024);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task GenerateFileAsync(
        string path,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false));
        await writer.WriteAsync("G91\nM83\n".AsMemory(), cancellationToken);

        StringBuilder chunkBuilder = new();
        for (int index = 0; index < 1000; index++)
        {
            chunkBuilder.AppendLine("G1 X1 E0.01 F6000");
        }

        string chunk = chunkBuilder.ToString();
        for (int index = 0; index < CommandCount / 1000; index++)
        {
            await writer.WriteAsync(chunk.AsMemory(), cancellationToken);
        }
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-6, expected + 1e-6);
    }
}
