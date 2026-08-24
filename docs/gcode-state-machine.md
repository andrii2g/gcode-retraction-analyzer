# G-code state machine

## Supported command set

The analyzer needs a deliberately narrow but correct subset:

- `G0`, `G1` — linear movement;
- `G90` — absolute XYZ coordinates;
- `G91` — relative XYZ coordinates;
- `M82` — absolute extrusion coordinate;
- `M83` — relative extrusion coordinate;
- `G92` — set logical coordinate without physical movement.

Unknown commands are counted/ignored safely unless they make known state ambiguous.

## Independent coordinate modes

XYZ and E modes are independent.

```text
G90 / G91 -> XYZ mode
M82 / M83 -> E mode
```

Never infer E mode from G90/G91.

## State

At minimum:

```text
position: X, Y, Z, E
xyzMode: Absolute | Relative
extrusionMode: Absolute | Relative
feedrateMmPerMinute
logicalLayer
printableZ
lineNumber
sourceOffset (when available)
```

## Effective movement

### XYZ absolute

If current X is 10 and command is:

```gcode
G1 X15
```

then:

```text
new X = 15
ΔX = +5
```

Missing axes preserve their values.

### XYZ relative

If current X is 10 and command is:

```gcode
G1 X15
```

then:

```text
new X = 25
ΔX = +15
```

### E absolute

If previous E is 100 and command is:

```gcode
G1 E99.2
```

then:

```text
new E = 99.2
ΔE = -0.8
```

### E relative

```gcode
M83
G1 E-0.8
```

produces:

```text
ΔE = -0.8
```

The implementation advances the logical E coordinate consistently so resets and mode changes remain well-defined.

## G92

Example:

```gcode
G92 E0
```

means “the current physical extruder position is now logically E=0”.

It emits:

```text
physical ΔE = 0
```

It must never be interpreted as a huge retract from the previous numeric E coordinate.

The same principle applies to XYZ resets.

## Feedrate

`F` is modal. Once set, it remains active until another command changes it.

A command may change F without moving.

## Movement classification

A movement snapshot exposes enough information for downstream analysis to classify:

- physical XYZ movement;
- physical E movement;
- XY path distance;
- XYZ path distance;
- positive E;
- negative E;
- mixed XY+E printing;
- extrusion-only;
- travel-only.

Do not hard-code “printing” semantics into the parser itself beyond the raw effective deltas.

## Layer detection and Z-hop

A positive Z change does not necessarily mean a new layer.

Example:

```gcode
G1 Z10.2
G0 X50 Y50
G1 Z10.0
```

may be a Z-hop.

Implemented layer algorithm:

1. Track the last Z at which meaningful positive extrusion with XY movement occurred (`printableZ`).
2. A movement to a different Z creates a candidate Z.
3. Do not increment the logical layer yet.
4. When positive printing extrusion occurs at a candidate Z that is meaningfully above the current printable Z (epsilon-configured), promote it to a new printable layer.
5. A temporary Z movement that returns before printing does not create a layer.
6. Record slicer `;LAYER:` comments as metadata when present, but do not require them for correctness.

This intentionally favors practical sliced FDM G-code over attempting to define every possible non-planar print.

## State transition sketch

```mermaid
stateDiagram-v2
    [*] --> Ready
    Ready --> Ready: G90/G91/M82/M83
    Ready --> Ready: G92 coordinate reset
    Ready --> Ready: G0/G1 apply movement
```

Retraction state is layered on top of machine movement and documented separately in `retraction-detection.md`.

## Numerical tolerance

Use explicit epsilons for “effectively zero” comparisons. Never compare floating-point deltas to zero when that comparison determines a semantic event.
