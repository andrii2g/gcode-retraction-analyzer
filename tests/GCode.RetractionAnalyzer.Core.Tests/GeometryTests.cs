using GCode.RetractionAnalyzer.Core.Geometry;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class GeometryTests
{
    [Fact]
    public void Distance_calculator_returns_xy_and_xyz_path_lengths()
    {
        Point3D start = new(1, 2, 3);
        Point3D end = new(4, 6, 15);

        AssertClose(5, DistanceCalculator.XY(start, end));
        AssertClose(13, DistanceCalculator.XYZ(start, end));
    }

    [Fact]
    public void Move_geometry_handles_zero_distance()
    {
        MoveState move = new(
            new PositionState(2, 3, 4),
            new PositionState(2, 3, 4),
            1,
            1,
            0,
            0,
            0,
            0,
            1200,
            0,
            1,
            0,
            null);

        AssertClose(0, move.Geometry.XYDistance);
        AssertClose(0, move.Geometry.XYZDistance);
        Assert.False(move.HasXyzMovement());
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }
}
