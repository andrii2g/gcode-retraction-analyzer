# Examples

These are implemented, test-backed semantic examples.

## Absolute extrusion

```gcode
M82
G1 X10 Y10 E100 F1800
G1 E99.2 F2100
G0 X20 Y20 F9000
G1 E100 F2100
```

Expected logical episode:

```text
retract distance: 0.8 mm
protected XY travel: sqrt(10^2 + 10^2) = 14.142... mm
recovery distance: 0.8 mm
recovery delta: 0
```

## Relative extrusion

```gcode
M83
G1 E-0.8 F2100
G0 X5 Y0 F9000
G1 E0.8 F2100
```

Expected:

```text
retract: 0.8 mm
protected travel: 5 mm
recovery: 0.8 mm
```

## Partial recovery

```gcode
M83
G1 E-0.8
G0 X1
G1 E0.3
G0 X2
G1 E0.5
```

Outstanding debt:

```text
0.8 -> 0.5 -> 0
```

One completed episode, not two.

## Extra recovery

```gcode
M83
G1 E-0.8
G0 X10
G1 E0.85
```

Expected:

```text
recovery delta = +0.05 mm
```

## G92 reset

```gcode
M82
G1 E100
G92 E0
G1 E1
```

`G92 E0` is not a 100 mm retract.

## Z-hop

```gcode
G1 Z10.0
G1 X20 Y20 E20
G1 Z10.2
G0 X30 Y30
G1 Z10.0
G1 X40 Y40 E21
```

The temporary 10.2 mm Z does not create a new printable layer.

## Short-travel threshold

If protected travel distances are:

```text
0.2, 0.7, 1.3, 4.0 mm
```

then with `< 1.0 mm` threshold:

```text
2 / 4 = 50%
```

## Sliding frequency

Retraction timestamps:

```text
0.00
0.10
0.20
1.50
```

For an appropriate 1-second window definition, the first three form the high-frequency cluster. The exact open/closed interval convention must be unit-tested.

## Recommendation example

Evidence:

```text
24% of completed retractions protect < 1 mm travel.
Peak estimated 1-second frequency is 12/s.
Most affected layers: 420-436.
```

Good output:

```text
The generated toolpath contains many short-travel retractions and rapid
retraction bursts in layers 420-436. Consider inspecting that region and
testing a somewhat higher minimum-travel-before-retraction threshold. Re-slice
and compare the short-travel ratio and peak frequency. This is an experiment,
not a universal optimal setting.
```

Bad output:

```text
Set retraction to 0.6 mm and minimum travel to 2 mm.
```

## End-to-end CLI workflow

```bash
gcode-retraction-analyzer analyze old.gcode --json old.analysis.json
gcode-retraction-analyzer analyze new.gcode --json new.analysis.json
gcode-retraction-analyzer compare old.analysis.json new.analysis.json --json experiment.comparison.json
```

The comparison keeps objective deltas separate from recommendation-specific direction and explicitly reports known trade-offs.