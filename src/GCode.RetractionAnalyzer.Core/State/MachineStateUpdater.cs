using System.Globalization;
using GCode.RetractionAnalyzer.Core.Common;
using GCode.RetractionAnalyzer.Core.Geometry;
using GCode.RetractionAnalyzer.Core.Parsing;

namespace GCode.RetractionAnalyzer.Core.State;

public sealed class MachineStateUpdater
{
    private readonly double _epsilon;

    public MachineStateUpdater(
        MachineState? initialState = null,
        double epsilon = Numeric.DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        State = initialState ?? MachineState.Initial;
        _epsilon = epsilon;
    }

    public MachineState State { get; private set; }

    public MoveState? Apply(GCodeCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        LayerState layer = ApplySlicerLayerMetadata(State.Layer, command.Comment);
        State = State with
        {
            Layer = layer,
            LineNumber = command.LineNumber,
            SourceOffset = command.SourceOffset,
        };

        switch (command.Kind)
        {
            case GCodeCommandKind.SetAbsoluteCoordinates:
                State = State with { CoordinateMode = CoordinateMode.Absolute };
                return null;

            case GCodeCommandKind.SetRelativeCoordinates:
                State = State with { CoordinateMode = CoordinateMode.Relative };
                return null;

            case GCodeCommandKind.SetAbsoluteExtrusion:
                State = State with
                {
                    Extrusion = State.Extrusion with { Mode = ExtrusionMode.Absolute },
                };
                return null;

            case GCodeCommandKind.SetRelativeExtrusion:
                State = State with
                {
                    Extrusion = State.Extrusion with { Mode = ExtrusionMode.Relative },
                };
                return null;

            case GCodeCommandKind.SetPosition:
                ApplyCoordinateReset(command);
                return null;

            case GCodeCommandKind.LinearMove:
                return ApplyLinearMove(command);

            case GCodeCommandKind.Empty:
            case GCodeCommandKind.Unknown:
            default:
                return null;
        }
    }

    private MoveState ApplyLinearMove(GCodeCommand command)
    {
        PositionState beforePosition = State.Position;
        double beforeExtrusion = State.Extrusion.Position;

        double afterX = ResolveAxis(command, 'X', beforePosition.X, State.CoordinateMode);
        double afterY = ResolveAxis(command, 'Y', beforePosition.Y, State.CoordinateMode);
        double afterZ = ResolveAxis(command, 'Z', beforePosition.Z, State.CoordinateMode);
        double afterExtrusion = ResolveExtrusion(command, beforeExtrusion, State.Extrusion.Mode);
        double? feedrate = command.TryGetWord('F', out double requestedFeedrate)
            ? requestedFeedrate
            : State.FeedrateMillimetersPerMinute;

        PositionState afterPosition = new(afterX, afterY, afterZ);
        double deltaX = afterX - beforePosition.X;
        double deltaY = afterY - beforePosition.Y;
        double deltaZ = afterZ - beforePosition.Z;
        double deltaE = afterExtrusion - beforeExtrusion;

        LayerState layer = UpdateLayer(
            State.Layer,
            afterPosition,
            deltaX,
            deltaY,
            deltaZ,
            deltaE);

        State = State with
        {
            Position = afterPosition,
            Extrusion = State.Extrusion with { Position = afterExtrusion },
            FeedrateMillimetersPerMinute = feedrate,
            Layer = layer,
        };

        return new MoveState(
            beforePosition,
            afterPosition,
            beforeExtrusion,
            afterExtrusion,
            deltaX,
            deltaY,
            deltaZ,
            deltaE,
            feedrate,
            layer.LogicalLayer,
            command.LineNumber,
            command.SourceOffset,
            command.Comment);
    }

    private void ApplyCoordinateReset(GCodeCommand command)
    {
        PositionState before = State.Position;
        double afterX = command.TryGetWord('X', out double x) ? x : before.X;
        double afterY = command.TryGetWord('Y', out double y) ? y : before.Y;
        double afterZ = command.TryGetWord('Z', out double z) ? z : before.Z;
        double afterExtrusion = command.TryGetWord('E', out double e)
            ? e
            : State.Extrusion.Position;

        double zShift = afterZ - before.Z;
        LayerState layer = State.Layer;

        if (!Numeric.IsZero(zShift, _epsilon))
        {
            layer = layer with
            {
                PrintableZ = layer.PrintableZ + zShift,
                CandidateZ = layer.CandidateZ + zShift,
            };
        }

        State = State with
        {
            Position = new PositionState(afterX, afterY, afterZ),
            Extrusion = State.Extrusion with { Position = afterExtrusion },
            Layer = layer,
        };
    }

    private LayerState UpdateLayer(
        LayerState layer,
        PositionState afterPosition,
        double deltaX,
        double deltaY,
        double deltaZ,
        double deltaE)
    {
        double? candidateZ = layer.CandidateZ;

        if (!Numeric.IsZero(deltaZ, _epsilon))
        {
            candidateZ = layer.PrintableZ is double printableZ &&
                Numeric.IsZero(afterPosition.Z - printableZ, _epsilon)
                    ? null
                    : afterPosition.Z;
        }

        bool hasPositivePrintingExtrusion =
            Numeric.IsPositive(deltaE, _epsilon) &&
            !Numeric.IsZero(Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY)), _epsilon);

        if (!hasPositivePrintingExtrusion)
        {
            return layer with { CandidateZ = candidateZ };
        }

        if (layer.PrintableZ is null)
        {
            return layer with
            {
                LogicalLayer = 0,
                PrintableZ = afterPosition.Z,
                CandidateZ = null,
            };
        }

        if (candidateZ is double candidate &&
            Numeric.IsPositive(afterPosition.Z - layer.PrintableZ.Value, _epsilon) &&
            Numeric.IsZero(afterPosition.Z - candidate, _epsilon))
        {
            return layer with
            {
                LogicalLayer = layer.LogicalLayer + 1,
                PrintableZ = afterPosition.Z,
                CandidateZ = null,
            };
        }

        if (Numeric.IsZero(afterPosition.Z - layer.PrintableZ.Value, _epsilon))
        {
            candidateZ = null;
        }

        return layer with { CandidateZ = candidateZ };
    }

    private static double ResolveAxis(
        GCodeCommand command,
        char letter,
        double current,
        CoordinateMode mode)
    {
        if (!command.TryGetWord(letter, out double requested))
        {
            return current;
        }

        return mode == CoordinateMode.Absolute ? requested : current + requested;
    }

    private static double ResolveExtrusion(
        GCodeCommand command,
        double current,
        ExtrusionMode mode)
    {
        if (!command.TryGetWord('E', out double requested))
        {
            return current;
        }

        return mode == ExtrusionMode.Absolute ? requested : current + requested;
    }

    private static LayerState ApplySlicerLayerMetadata(LayerState layer, string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return layer;
        }

        const string marker = "LAYER:";
        int markerIndex = comment.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return layer;
        }

        ReadOnlySpan<char> value = comment.AsSpan(markerIndex + marker.Length).TrimStart();
        int length = 0;
        if (length < value.Length && value[length] is '+' or '-')
        {
            length++;
        }

        while (length < value.Length && char.IsDigit(value[length]))
        {
            length++;
        }

        return int.TryParse(
            value[..length],
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int slicerLayer)
                ? layer with { SlicerLayer = slicerLayer }
                : layer;
    }
}
