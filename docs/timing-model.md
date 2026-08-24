# Timing model

## Purpose

Retraction frequency and timeline diagnostics need approximate event timestamps even when the G-code does not contain explicit time markers.

The MVP deliberately uses a simple feedrate-based estimate.

## Linear move estimate

For path length `d` mm and feedrate `F` mm/min:

`time_seconds = 60 * d / F`

For XYZ movement, use physical path distance.

For extrusion-only movement, use `abs(ΔE)` as the path length on the extruder axis.

For a mixed XYZE command, the exact firmware timing depends on coordinated-axis planning. The Phase 3 implementation must document and test its chosen approximation. Recommended MVP behavior:

- if physical XYZ movement exists, use XYZ path/feedrate as the move-time basis;
- otherwise use E distance/feedrate.

## Modal feedrate

Feedrate persists until changed.

If no usable feedrate is known:

- do not divide by zero;
- mark move duration as unavailable/zero according to a documented policy;
- record timing-quality diagnostics if this materially affects frequency results.

## What the estimate intentionally ignores

- acceleration/deceleration;
- jerk/junction deviation;
- input shaping;
- pressure advance;
- firmware-specific planner lookahead;
- maximum per-axis velocity;
- volumetric flow limiting;
- acceleration changes embedded in unsupported commands;
- dwell unless explicitly supported later.

Therefore report wording must use:

- “estimated print time”;
- “estimated timestamp”;
- “estimated retraction frequency timeline”.

Do not claim these values equal actual wall-clock printer time.

## Why the estimate is still useful

The same deterministic model lets the analyzer locate relative burst regions and compare two G-code files consistently. It is sufficient for diagnostic clustering without pretending to reproduce firmware motion planning.
