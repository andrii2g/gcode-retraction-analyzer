# Timing model

## Purpose

Retraction frequency and timeline diagnostics need approximate event timestamps even when the G-code does not contain explicit time markers.

The MVP deliberately uses a simple feedrate-based estimate.

## Linear move estimate

For path length `d` mm and feedrate `F` mm/min:

`time_seconds = 60 * d / F`

For XYZ movement, use physical path distance.

For extrusion-only movement, use `abs(ΔE)` as the path length on the extruder axis.

For a mixed XYZE command, the exact firmware timing depends on coordinated-axis planning. The implemented deterministic approximation is:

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
- dwell commands, which are unsupported.

Therefore report wording must use:

- “estimated print time”;
- “estimated timestamp”;
- “estimated retraction frequency timeline”.

Do not claim these values equal actual wall-clock printer time.

## Why the estimate is still useful

The same deterministic model lets the analyzer locate relative burst regions and compare two G-code files consistently. It is sufficient for diagnostic clustering without pretending to reproduce firmware motion planning.

## Implemented timing policy

The implementation follows the documented approximation: XYZ path distance is the basis for any move with physical XYZ motion; otherwise absolute extrusion distance is used. A zero-distance move with a valid feedrate has zero duration.

When no positive finite modal feedrate is available, the move duration is unavailable and the clock does not advance. The result counts such moves and marks the estimated timeline incomplete. Retraction-frequency timestamps are omitted after timing first becomes unreliable, preventing unknown-duration regions from being presented as precisely timed.
