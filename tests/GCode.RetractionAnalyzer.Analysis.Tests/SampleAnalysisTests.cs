using Xunit;

namespace GCode.RetractionAnalyzer.Analysis.Tests;

public sealed class SampleAnalysisTests
{
    [Theory]
    [InlineData("extrusion-reset.gcode", 1, false)]
    [InlineData("malformed.gcode", 1, true)]
    [InlineData("minimal-absolute.gcode", 1, false)]
    [InlineData("minimal-relative.gcode", 1, false)]
    [InlineData("mixed-modes.gcode", 1, false)]
    [InlineData("partial-recovery.gcode", 1, false)]
    [InlineData("retract-burst.gcode", 3, false)]
    [InlineData("short-travels.gcode", 4, false)]
    [InlineData("z-hop.gcode", 1, false)]
    public async Task Sample_runs_through_complete_analysis_pipeline(
        string fileName,
        long expectedCompletedRetractions,
        bool expectsParseIssues)
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string samplePath = Path.Combine(repositoryRoot, "samples", fileName);
        await using FileStream stream = File.OpenRead(samplePath);

        AnalysisResult result = await new Analyzer().AnalyzeAsync(
            stream,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expectedCompletedRetractions, result.Retractions.CompletedCount);
        Assert.Equal(0, result.Retractions.IncompleteCount);
        Assert.Equal(expectsParseIssues, result.ParseIssueCount > 0);
        Assert.True(result.Visualization.Scatter.Length <= result.Options.ScatterPointCap);
        Assert.True(result.Visualization.Spatial.Length <= result.Options.SpatialPointCap);
    }
}
