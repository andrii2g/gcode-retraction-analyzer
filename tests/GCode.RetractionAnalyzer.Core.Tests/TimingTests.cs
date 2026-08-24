using GCode.RetractionAnalyzer.Core.State;
using GCode.RetractionAnalyzer.Core.Timing;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class TimingTests
{
    [Fact]
    public void Mixed_move_uses_xyz_path_as_timing_basis()
    {
        MoveTimeEstimator estimator = new();
        MoveState move = CreateMove(deltaX: 3, deltaY: 4, deltaE: 100, feedrate: 600);

        TimingEstimate estimate = estimator.Estimate(move);

        Assert.True(estimate.IsAvailable);
        AssertClose(0.5, estimate.Duration.TotalSeconds);
    }

    [Fact]
    public void Extrusion_only_move_uses_e_distance()
    {
        MoveTimeEstimator estimator = new();
        MoveState move = CreateMove(deltaX: 0, deltaY: 0, deltaE: -0.8, feedrate: 2400);

        TimingEstimate estimate = estimator.Estimate(move);

        Assert.True(estimate.IsAvailable);
        AssertClose(0.02, estimate.Duration.TotalSeconds);
    }

    [Fact]
    public void Missing_or_nonpositive_feedrate_is_unavailable()
    {
        MoveTimeEstimator estimator = new();

        TimingEstimate missing = estimator.Estimate(
            CreateMove(1, 0, 0, feedrate: null));
        TimingEstimate zero = estimator.Estimate(
            CreateMove(1, 0, 0, feedrate: 0));

        Assert.False(missing.IsAvailable);
        Assert.False(zero.IsAvailable);
        Assert.Equal(TimeSpan.Zero, missing.Duration);
    }

    [Fact]
    public void Print_clock_advances_only_for_available_estimates()
    {
        PrintClock clock = new();

        TimeSpan firstStart = clock.Advance(
            TimingEstimate.Available(TimeSpan.FromSeconds(2)));
        TimeSpan missingStart = clock.Advance(
            TimingEstimate.Unavailable("missing"));

        Assert.Equal(TimeSpan.Zero, firstStart);
        Assert.Equal(TimeSpan.FromSeconds(2), missingStart);
        Assert.Equal(TimeSpan.FromSeconds(2), clock.Elapsed);
        Assert.Equal(1, clock.MovesWithUnavailableTiming);
        Assert.False(clock.IsTimelineReliable);
    }

    private static MoveState CreateMove(
        double deltaX,
        double deltaY,
        double deltaE,
        double? feedrate)
    {
        PositionState before = new(0, 0, 0.2);
        PositionState after = new(deltaX, deltaY, 0.2);
        return new MoveState(
            before,
            after,
            0,
            deltaE,
            deltaX,
            deltaY,
            0,
            deltaE,
            feedrate,
            0,
            1,
            0,
            null);
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }
}
