using GCode.RetractionAnalyzer.Core.Parsing;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class SampleFixtureTests
{
    [Theory]
    [InlineData("extrusion-reset.gcode", false)]
    [InlineData("malformed.gcode", true)]
    [InlineData("minimal-absolute.gcode", false)]
    [InlineData("minimal-relative.gcode", false)]
    [InlineData("mixed-modes.gcode", false)]
    [InlineData("partial-recovery.gcode", false)]
    [InlineData("retract-burst.gcode", false)]
    [InlineData("short-travels.gcode", false)]
    [InlineData("z-hop.gcode", false)]
    public async Task Sample_streams_without_state_corruption(
        string fileName,
        bool expectsParseIssues)
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string samplePath = Path.Combine(repositoryRoot, "samples", fileName);
        await using FileStream stream = File.OpenRead(samplePath);
        MachineStateUpdater updater = new();
        int lineCount = 0;
        int issueCount = 0;

        await foreach (GCodeLine line in GCodeReader.ReadAsync(
            stream,
            TestContext.Current.CancellationToken))
        {
            GCodeParseResult result = GCodeTokenizer.Parse(line);
            issueCount += result.Issues.Length;
            updater.Apply(result.Command);
            lineCount++;
        }

        Assert.True(lineCount > 0);
        if (expectsParseIssues)
        {
            Assert.True(issueCount > 0);
        }
        else
        {
            Assert.Equal(0, issueCount);
        }
    }
}
