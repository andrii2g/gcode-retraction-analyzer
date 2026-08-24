using GCode.RetractionAnalyzer.Core.Parsing;
using GCode.RetractionAnalyzer.Core.Retractions;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class RetractionSampleFixtureTests
{
    [Theory]
    [InlineData("extrusion-reset.gcode", 1)]
    [InlineData("malformed.gcode", 1)]
    [InlineData("minimal-absolute.gcode", 1)]
    [InlineData("minimal-relative.gcode", 1)]
    [InlineData("mixed-modes.gcode", 1)]
    [InlineData("partial-recovery.gcode", 1)]
    [InlineData("retract-burst.gcode", 3)]
    [InlineData("short-travels.gcode", 4)]
    [InlineData("z-hop.gcode", 1)]
    public async Task Sample_produces_expected_completed_episode_count(
        string fileName,
        int expectedCompletedEpisodes)
    {
        string repositoryRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string samplePath = Path.Combine(repositoryRoot, "samples", fileName);
        await using FileStream stream = File.OpenRead(samplePath);
        MachineStateUpdater updater = new();
        RetractionDetector detector = new();
        RetractionTracker tracker = new();
        int completedEpisodes = 0;
        long previousSequenceId = 0;

        await foreach (GCodeLine line in GCodeReader.ReadAsync(
            stream,
            TestContext.Current.CancellationToken))
        {
            GCodeParseResult parsed = GCodeTokenizer.Parse(line);
            MoveState? move = updater.Apply(parsed.Command);
            if (move is null)
            {
                continue;
            }

            RetractionEpisode? episode = tracker.Process(detector.Detect(move));
            if (episode is null)
            {
                continue;
            }

            Assert.True(episode.IsComplete);
            Assert.Equal(previousSequenceId + 1, episode.SequenceId);
            previousSequenceId = episode.SequenceId;
            completedEpisodes++;
        }

        Assert.Null(tracker.CompleteAtEndOfStream());
        Assert.Equal(expectedCompletedEpisodes, completedEpisodes);
    }
}
