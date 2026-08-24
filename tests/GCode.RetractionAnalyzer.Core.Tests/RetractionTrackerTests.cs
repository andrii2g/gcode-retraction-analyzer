using GCode.RetractionAnalyzer.Core.Parsing;
using GCode.RetractionAnalyzer.Core.Retractions;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class RetractionTrackerTests
{
    [Fact]
    public void Simple_absolute_retract_and_recovery_complete_one_episode()
    {
        Pipeline pipeline = new();
        pipeline.Apply("G90");
        pipeline.Apply("M82");
        pipeline.Apply("G1 X0 Y0 Z0.2 E100");
        Assert.Null(pipeline.Apply("G1 E99.2"));
        Assert.Null(pipeline.Apply("G0 X3 Y4"));

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E100"));

        Assert.True(episode.IsComplete);
        Assert.Equal(RetractionAnomaly.None, episode.Anomaly);
        AssertClose(0.8, episode.RetractDistance);
        AssertClose(0.8, episode.RecoveryDistance);
        AssertClose(0, episode.RecoveryDelta);
        AssertClose(5, episode.ProtectedTravelXY);
        Assert.Equal(1, episode.TravelSegmentCount);
    }

    [Fact]
    public void Simple_relative_retract_and_recovery_complete_one_episode()
    {
        Pipeline pipeline = new();
        pipeline.Apply("M83");
        pipeline.Apply("G1 X0 Y0 Z0.2 E1");
        pipeline.Apply("G1 E-0.8");
        pipeline.Apply("G0 X5");

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));

        AssertClose(0.8, episode.RetractDistance);
        AssertClose(0.8, episode.RecoveryDistance);
        AssertClose(5, episode.ProtectedTravelXY);
    }

    [Fact]
    public void Protected_travel_sums_segments_not_endpoint_displacement()
    {
        Pipeline pipeline = StartRelativeEpisode();
        pipeline.Apply("G0 X1 Y0");
        pipeline.Apply("G0 X1 Y1");
        pipeline.Apply("G0 X0 Y1");

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));

        AssertClose(3, episode.ProtectedTravelXY);
        Assert.Equal(3, episode.TravelSegmentCount);
        AssertClose(0, episode.MinimumX);
        AssertClose(1, episode.MaximumX);
        AssertClose(0, episode.MinimumY);
        AssertClose(1, episode.MaximumY);
    }

    [Fact]
    public void Partial_recovery_keeps_one_episode_open()
    {
        Pipeline pipeline = StartRelativeEpisode();

        Assert.Null(pipeline.Apply("G1 E0.3"));
        Assert.True(pipeline.Tracker.IsRetracted);
        AssertClose(0.5, pipeline.Tracker.OutstandingDebt);

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.5"));

        AssertClose(0.8, episode.RecoveryDistance);
        AssertClose(0, episode.OutstandingDebt);
        Assert.Equal(1, episode.SequenceId);
    }

    [Fact]
    public void Recovery_exceeding_debt_preserves_full_recovery()
    {
        Pipeline pipeline = StartRelativeEpisode();

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.85"));

        AssertClose(0.85, episode.RecoveryDistance);
        AssertClose(0.05, episode.RecoveryDelta);
        AssertClose(0.05, episode.PositiveExtrusionRemainder);
        Assert.True(episode.Anomaly.HasFlag(RetractionAnomaly.RecoveryExceededDebt));
    }

    [Fact]
    public void Recovery_smaller_than_debt_remains_incomplete_at_end_of_stream()
    {
        Pipeline pipeline = StartRelativeEpisode();
        pipeline.Apply("G1 E0.3");

        RetractionEpisode episode = RequireEpisode(
            pipeline.Tracker.CompleteAtEndOfStream());

        Assert.False(episode.IsComplete);
        Assert.Equal(
            RetractionAnomaly.IncompleteAtEndOfStream,
            episode.Anomaly);
        AssertClose(0.5, episode.OutstandingDebt);
        AssertClose(-0.5, episode.RecoveryDelta);
        Assert.False(pipeline.Tracker.IsRetracted);
    }

    [Fact]
    public void Consecutive_negative_moves_add_to_one_debt()
    {
        Pipeline pipeline = new();
        pipeline.Apply("M83");
        pipeline.Apply("G1 E-0.4");
        pipeline.Apply("G1 E-0.4");

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));

        AssertClose(0.8, episode.RetractDistance);
        Assert.Equal(1, episode.SequenceId);
    }

    [Fact]
    public void G92_during_absolute_episode_does_not_change_debt()
    {
        Pipeline pipeline = new();
        pipeline.Apply("M82");
        pipeline.Apply("G1 E100");
        pipeline.Apply("G1 E99.2");
        AssertClose(0.8, pipeline.Tracker.OutstandingDebt);

        pipeline.Apply("G92 E0");
        AssertClose(0.8, pipeline.Tracker.OutstandingDebt);

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));
        AssertClose(0.8, episode.RetractDistance);
        AssertClose(0.8, episode.RecoveryDistance);
    }

    [Fact]
    public void Zero_distance_move_does_not_add_a_travel_segment()
    {
        Pipeline pipeline = StartRelativeEpisode();
        pipeline.Apply("G0 X0 Y0 Z0.2");

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));

        Assert.Equal(0, episode.TravelSegmentCount);
        AssertClose(0, episode.ProtectedTravelXY);
        AssertClose(0, episode.ProtectedTravelXYZ);
    }

    [Fact]
    public void Z_hop_while_retracted_contributes_segment_and_z_distance()
    {
        Pipeline pipeline = StartRelativeEpisode();
        pipeline.Apply("G1 Z0.4");
        pipeline.Apply("G0 X10");
        pipeline.Apply("G1 Z0.2");

        RetractionEpisode episode = RequireEpisode(pipeline.Apply("G1 E0.8"));

        Assert.Equal(3, episode.TravelSegmentCount);
        AssertClose(10, episode.ProtectedTravelXY);
        AssertClose(10.4, episode.ProtectedTravelXYZ);
        AssertClose(0.4, episode.ZTravel);
    }

    [Fact]
    public void Tiny_numeric_noise_does_not_start_an_episode()
    {
        Pipeline pipeline = new(epsilon: 0.001);
        pipeline.Apply("M83");

        RetractionEpisode? episode = pipeline.Apply("G1 E-0.0001");

        Assert.Null(episode);
        Assert.False(pipeline.Tracker.IsRetracted);
        Assert.Null(pipeline.Tracker.CompleteAtEndOfStream());
    }

    [Fact]
    public void Sequence_ids_increase_without_retaining_completed_episodes()
    {
        Pipeline pipeline = new();
        pipeline.Apply("M83");
        pipeline.Apply("G1 E-0.5");
        RetractionEpisode first = RequireEpisode(pipeline.Apply("G1 E0.5"));
        pipeline.Apply("G1 E-0.6");
        RetractionEpisode second = RequireEpisode(pipeline.Apply("G1 E0.6"));

        Assert.Equal(1, first.SequenceId);
        Assert.Equal(2, second.SequenceId);
    }

    [Fact]
    public void Optional_timing_is_preserved_when_supplied()
    {
        RetractionTracker tracker = new();
        RetractionDetector detector = new();
        MoveState retract = CreateExtrusionMove(-0.8, line: 1);
        MoveState recover = CreateExtrusionMove(0.8, line: 2);

        tracker.Process(detector.Detect(
            retract,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(0.1)));
        RetractionEpisode episode = RequireEpisode(tracker.Process(detector.Detect(
            recover,
            TimeSpan.FromSeconds(10.1),
            TimeSpan.FromSeconds(0.2))));

        Assert.Equal(TimeSpan.FromSeconds(10), episode.EstimatedRetractTimestamp);
        Assert.Equal(TimeSpan.FromSeconds(0.3), episode.EstimatedDurationRetracted);
    }

    private static Pipeline StartRelativeEpisode()
    {
        Pipeline pipeline = new();
        pipeline.Apply("G90");
        pipeline.Apply("M83");
        pipeline.Apply("G1 X0 Y0 Z0.2 E1");
        pipeline.Apply("G1 E-0.8");
        return pipeline;
    }

    private static MoveState CreateExtrusionMove(double deltaE, long line)
    {
        return new MoveState(
            new PositionState(0, 0, 0.2),
            new PositionState(0, 0, 0.2),
            0,
            deltaE,
            0,
            0,
            0,
            deltaE,
            1200,
            0,
            line,
            line * 10,
            null);
    }

    private static RetractionEpisode RequireEpisode(RetractionEpisode? episode)
    {
        return Assert.IsType<RetractionEpisode>(episode);
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }

    private sealed class Pipeline
    {
        private readonly MachineStateUpdater _updater;
        private readonly RetractionDetector _detector;
        private long _lineNumber;

        public Pipeline(double epsilon = 1e-9)
        {
            _updater = new MachineStateUpdater(epsilon: epsilon);
            _detector = new RetractionDetector(epsilon);
            Tracker = new RetractionTracker(epsilon);
        }

        public RetractionTracker Tracker { get; }

        public RetractionEpisode? Apply(string line)
        {
            _lineNumber++;
            GCodeParseResult parsed = GCodeTokenizer.Parse(line, _lineNumber);
            Assert.False(
                parsed.HasIssues,
                string.Join("; ", parsed.Issues.Select(issue => issue.Message)));

            MoveState? move = _updater.Apply(parsed.Command);
            return move is null
                ? null
                : Tracker.Process(_detector.Detect(move));
        }
    }
}
