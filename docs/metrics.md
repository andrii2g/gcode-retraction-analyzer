# Metrics

## Units

Normalize internal public analysis units:

- distance: millimeters;
- filament length: millimeters;
- time: seconds/`TimeSpan`;
- feedrate: millimeters/minute;
- frequency: events/second;
- ratios: 0..1 internally, percentages only at presentation boundaries.

## Printed XY distance

Define positive printing path conservatively as XY path executed with meaningful positive extrusion.

`D_printed = Σ d_xy(printing moves)`

This is a toolpath-length normalization metric, not “meters of filament”.

## Retractions per printed meter

`R_per_m = N_retractions / (D_printed_mm / 1000)`

If printed distance is effectively zero, represent this metric as unavailable rather than infinity.

## Retraction distance

For each episode, `D_retract`.

Compute:

- count;
- min;
- max;
- exact sum;
- exact mean;
- bounded estimated median/P90/P95/P99;
- exact configured histogram.

## Protected travel

For each retraction episode:

`D_protected = Σ travel XY segment lengths while retracted`

Histogram default buckets:

```text
< 0.5 mm
0.5–1 mm
1–2 mm
2–5 mm
5–10 mm
10–25 mm
25–50 mm
>= 50 mm
```

Bucket edges must be options/configuration rather than hard-coded presentation constants.

## Short-travel ratio

For threshold T:

`ShortRatio(T) = count(D_protected < T) / completedRetractionCount`

The exact boundary (`<` versus `<=`) must be consistent, documented, and unit-tested. Recommended: `< T`.

## Filament movement

Let:

- `D_extruded` = positive E used for actual extrusion accounting;
- `D_retract` = sum of backward retraction movement;
- `D_recovery` = sum of episode recovery movement.

Then:

`D_reciprocating = D_retract + D_recovery`

and:

`ReciprocationRatio = D_reciprocating / D_extruded`

This is not a wear model. It is a mechanical-activity indicator.

## Recovery imbalance

Episode:

`RecoveryDelta = D_recovery_episode - D_retract_episode`

Aggregate:

- mean/quantiles of delta;
- count above configured positive tolerance;
- count below configured negative tolerance;
- maximum absolute delta.

## Layer metrics

For each logical layer:

- layer index;
- printable Z;
- completed retractions;
- incomplete retractions;
- short-travel count/ratio;
- mean protected travel;
- retract-distance aggregates;
- estimated layer time;
- peak window frequency observed in layer.

## Layer concentration

Useful measures include:

- maximum retractions in one layer;
- fraction of all retractions in top N% of layers;
- contiguous high-density ranges.

Do not create a single opaque “score” in the MVP when the underlying interpretable values are more useful.

## Frequency

For timestamps `t_i` and window W:

`F(t) = N((t-W, t]) / W`

Compute peak frequencies for at least:

- 1 s;
- 5 s;
- 30 s.

Use a deque/sliding queue. Each event enters and leaves a window once, yielding O(n).

## Bursts

A burst groups retractions where the gap between consecutive events is no larger than configured `G`.

A burst summary can include:

- count;
- start/end time;
- duration;
- average rate;
- peak short-window rate;
- mean protected travel;
- total retract movement;
- layer range;
- XY bounds.

## Exact versus approximate

Exact:

- counts;
- sums;
- min/max;
- fixed histograms;
- per-layer counts;
- threshold counts;
- sliding-window maxima.

Potentially approximate to preserve bounded memory:

- arbitrary quantiles.

The JSON schema/report must make approximation explicit where relevant.
