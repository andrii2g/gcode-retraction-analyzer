# Limitations

These limitations are intentional and should be visible in reports/documentation.

## G-code coverage

Initial MVP does not understand every dialect or firmware feature.

Not initially supported:

- G2/G3 arc geometry;
- G10/G11 firmware-native retraction;
- multi-tool/multi-extruder state;
- non-planar printing;
- slicer-specific wipe/coast semantics;
- pressure advance;
- volumetric extrusion modes unless later added explicitly.

Unknown commands are normally ignored safely.

## Timing

Estimated time is feedrate-based and does not reproduce firmware planning.

It ignores acceleration, lookahead, jerk/junction deviation, input shaping, flow limits, and machine-specific constraints.

## Recommendations

The analyzer cannot directly observe:

- actual stringing;
- extruder clicking;
- filament grinding;
- temperature;
- filament moisture/material;
- hotend geometry;
- Bowden/direct-drive mechanics;
- printer calibration.

Therefore recommendations are experiments based on toolpath evidence, not guarantees.

## Threshold simulation

The threshold simulator examines the current toolpath. Changing a slicer setting can change routing and therefore the next G-code may not equal a simple filtered version of the current one.

## Printed distance

“Printed meter” means positive-extrusion XY toolpath distance, not filament consumed and not final part perimeter length.

## Visualization

Dense plots may be sampled/aggregated for browser responsiveness. Exact metrics remain full-stream.

## Slicer metadata

Comments may be used as optional enrichment but must not be required for core event detection.
