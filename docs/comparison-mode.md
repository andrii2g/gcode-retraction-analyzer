# Comparison mode

## Purpose

Comparison turns the analyzer into a repeatable tuning loop rather than a one-time report.

Typical workflow:

```text
slice A
 -> analyze
 -> inspect finding
 -> change one slicer setting
 -> slice B
 -> analyze
 -> compare A vs B
 -> verify intended metric
 -> inspect trade-offs
```

## Inputs

Two G-code files:

```bash
gcode-retraction-analyzer compare old.gcode new.gcode
```

or two saved analysis reports:

```bash
gcode-retraction-analyzer compare old.analysis.json new.analysis.json
```

## Configuration consistency

When comparing raw G-code, use the same normalized analysis thresholds for both sides unless the user explicitly provides separate configuration.

Saved JSON comparison must validate:

- schema version;
- metric availability;
- compatible units;
- relevant threshold definitions.

## Delta types

### Count/distance

Expose:

- old;
- new;
- absolute delta;
- relative percent where denominator is valid.

### Ratio/percentage

Expose:

- old percentage;
- new percentage;
- percentage-point delta.

Example:

`20.7% -> 8.9% = -11.8 percentage points`

Avoid labeling this simply “-11.8%”.

## Desired direction

Not every metric has an unconditional “lower is better” direction.

Examples:

- short-travel ratio: lower is generally desired after that specific experiment;
- peak retraction frequency: lower is generally desired;
- recovery delta: desired direction may be toward configured/intended value, not necessarily zero;
- long unretracted travel: lower may reduce stringing risk but can increase retraction activity.

Therefore the compare engine stores objective deltas separately from recommendation-specific interpretation.

## Recommendation verification

A saved recommendation identifies:

- verification metric;
- expected direction;
- optional acceptable trade-off metrics.

Comparison may report:

```text
Short-travel ratio      20.7% -> 8.9%   improved
Peak 1s frequency       13/s  -> 7/s    improved
Long unretracted ratio   2.0% -> 8.1%   worsened
```

Interpretation:

The intended retraction reduction worked, but uncovered/increased another risk. This is more valuable than declaring a global winner.
