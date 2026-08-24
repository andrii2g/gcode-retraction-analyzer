using GCode.RetractionAnalyzer.Core.Retractions;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class RetractionDetectorTests
{
    [Theory]
    [InlineData(-0.8, 0, RetractionEventKind.NegativeExtrusion)]
    [InlineData(0.8, 0, RetractionEventKind.PositiveExtrusion)]
    [InlineData(0, 5, RetractionEventKind.Travel)]
    [InlineData(0, 0, RetractionEventKind.None)]
    public void Detector_classifies_effective_movement(
        double deltaE,
        double deltaX,
        RetractionEventKind expected)
    {
        RetractionDetector detector = new();
        MoveState move = CreateMove(deltaE, deltaX);

        RetractionEvent result = detector.Detect(move);

        Assert.Equal(expected, result.Kind);
    }

    [Fact]
    public void Detector_uses_configured_epsilon()
    {
        RetractionDetector detector = new(epsilon: 0.001);
        MoveState move = CreateMove(deltaE: -0.0001, deltaX: 0);

        RetractionEvent result = detector.Detect(move);

        Assert.Equal(RetractionEventKind.None, result.Kind);
    }

    private static MoveState CreateMove(double deltaE, double deltaX)
    {
        return new MoveState(
            new PositionState(0, 0, 0.2),
            new PositionState(deltaX, 0, 0.2),
            0,
            deltaE,
            deltaX,
            0,
            0,
            deltaE,
            1200,
            0,
            1,
            0,
            null);
    }
}
