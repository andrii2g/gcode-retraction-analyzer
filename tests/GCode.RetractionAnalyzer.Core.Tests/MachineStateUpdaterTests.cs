using GCode.RetractionAnalyzer.Core.Parsing;
using GCode.RetractionAnalyzer.Core.State;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class MachineStateUpdaterTests
{
    [Fact]
    public void Absolute_xyz_moves_and_omitted_axes_preserve_coordinates()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "G90");
        MoveState first = RequireMove(Apply(updater, "G1 X10 Y20 Z0.2"));
        MoveState second = RequireMove(Apply(updater, "G1 X15"));

        AssertClose(10, first.DeltaX);
        AssertClose(20, first.DeltaY);
        AssertClose(0.2, first.DeltaZ);
        AssertClose(5, second.DeltaX);
        AssertClose(0, second.DeltaY);
        AssertClose(0, second.DeltaZ);
        Assert.Equal(new PositionState(15, 20, 0.2), updater.State.Position);
    }

    [Fact]
    public void Relative_xyz_moves_accumulate()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "G91");

        RequireMove(Apply(updater, "G1 X10 Y20 Z0.2"));
        MoveState move = RequireMove(Apply(updater, "G1 X-2 Y3 Z0.1"));

        AssertClose(-2, move.DeltaX);
        AssertClose(3, move.DeltaY);
        AssertClose(0.1, move.DeltaZ);
        AssertClose(8, updater.State.Position.X);
        AssertClose(23, updater.State.Position.Y);
        AssertClose(0.3, updater.State.Position.Z);
    }

    [Fact]
    public void Extrusion_mode_is_independent_of_xyz_mode()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "M82");
        RequireMove(Apply(updater, "G1 E100"));
        Apply(updater, "G91");

        MoveState absoluteExtrusion = RequireMove(Apply(updater, "G1 X1 E99.2"));
        Apply(updater, "M83");
        Apply(updater, "G90");
        MoveState relativeExtrusion = RequireMove(Apply(updater, "G1 X10 E-0.3"));

        AssertClose(-0.8, absoluteExtrusion.DeltaE);
        AssertClose(-0.3, relativeExtrusion.DeltaE);
        Assert.Equal(ExtrusionMode.Relative, updater.State.Extrusion.Mode);
        Assert.Equal(CoordinateMode.Absolute, updater.State.CoordinateMode);
    }

    [Fact]
    public void G92_changes_coordinate_reference_without_movement()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "M82");
        RequireMove(Apply(updater, "G1 X10 E100"));

        MoveState? reset = Apply(updater, "G92 X0 E0");
        MoveState next = RequireMove(Apply(updater, "G1 X1 E1"));

        Assert.Null(reset);
        AssertClose(1, next.DeltaX);
        AssertClose(1, next.DeltaE);
        AssertClose(1, updater.State.Extrusion.Position);
    }

    [Fact]
    public void Feedrate_persists_until_changed()
    {
        MachineStateUpdater updater = new();

        MoveState feedrateOnly = RequireMove(Apply(updater, "G1 F1200"));
        MoveState movement = RequireMove(Apply(updater, "G1 X10"));

        AssertClose(0, feedrateOnly.Geometry.XYZDistance);
        Assert.Equal(1200, feedrateOnly.FeedrateMillimetersPerMinute);
        Assert.Equal(1200, movement.FeedrateMillimetersPerMinute);
    }

    [Fact]
    public void Mixed_xyze_move_exposes_all_effective_deltas()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "G90");
        Apply(updater, "M83");

        MoveState move = RequireMove(Apply(updater, "G1 X3 Y4 Z0.2 E0.5 F1800"));

        AssertClose(3, move.DeltaX);
        AssertClose(4, move.DeltaY);
        AssertClose(0.2, move.DeltaZ);
        AssertClose(0.5, move.DeltaE);
        AssertClose(5, move.Geometry.XYDistance);
        Assert.Equal(1800, move.FeedrateMillimetersPerMinute);
    }

    [Fact]
    public void Extrusion_only_and_travel_only_moves_are_distinct()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "M83");

        MoveState extrusion = RequireMove(Apply(updater, "G1 E-0.8 F2400"));
        MoveState travel = RequireMove(Apply(updater, "G0 X5 F9000"));

        Assert.True(extrusion.IsExtrusionOnly());
        Assert.False(extrusion.IsTravelOnly());
        Assert.True(travel.IsTravelOnly());
        Assert.False(travel.IsExtrusionOnly());
    }

    [Fact]
    public void Z_hop_does_not_create_a_layer_but_printing_at_higher_z_does()
    {
        MachineStateUpdater updater = new();
        Apply(updater, "G90");
        Apply(updater, "M83");

        MoveState firstPrint = RequireMove(Apply(updater, "G1 X1 Z0.2 E1"));
        RequireMove(Apply(updater, "G1 Z0.4"));
        RequireMove(Apply(updater, "G0 X5"));
        RequireMove(Apply(updater, "G1 Z0.2"));
        MoveState afterHop = RequireMove(Apply(updater, "G1 X6 E1"));
        RequireMove(Apply(updater, "G1 Z0.4"));
        MoveState nextLayer = RequireMove(Apply(updater, "G1 X7 E1"));

        Assert.Equal(0, firstPrint.LogicalLayer);
        Assert.Equal(0, afterHop.LogicalLayer);
        Assert.Equal(1, nextLayer.LogicalLayer);
        Assert.Equal(1, updater.State.Layer.LogicalLayer);
        AssertClose(0.4, updater.State.Layer.PrintableZ!.Value);
    }

    [Fact]
    public void Comment_layer_metadata_is_optional_enrichment()
    {
        MachineStateUpdater updater = new();

        Apply(updater, ";LAYER:42");

        Assert.Equal(42, updater.State.Layer.SlicerLayer);
        Assert.Equal(-1, updater.State.Layer.LogicalLayer);
    }

    [Fact]
    public void Unknown_commands_do_not_mutate_modal_state()
    {
        MachineStateUpdater updater = new();
        MachineState before = updater.State;

        MoveState? move = Apply(updater, "G999 X20 Y30");

        Assert.Null(move);
        Assert.Equal(before.Position, updater.State.Position);
        Assert.Equal(before.Extrusion, updater.State.Extrusion);
        Assert.Equal(before.CoordinateMode, updater.State.CoordinateMode);
    }

    private static MoveState? Apply(MachineStateUpdater updater, string line)
    {
        GCodeParseResult parsed = GCodeTokenizer.Parse(line);
        Assert.False(parsed.HasIssues, string.Join("; ", parsed.Issues.Select(issue => issue.Message)));
        return updater.Apply(parsed.Command);
    }

    private static MoveState RequireMove(MoveState? move)
    {
        return Assert.IsType<MoveState>(move);
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }
}
