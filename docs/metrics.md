# Metrics

## Units

Normalize internal public analysis units:

- distance: millimeters;
- filament length: millimeters;
- time: seconds/`TimeSpan`;
- feedrate: millimeters/minute;
- frequency: events/second;
- proportions: 0..1 internally; activity ratios such as reciprocating movement may exceed 1; percentages are presentation-only.

## Printed XY distance

The analyzer defines positive printing path conservatively as XY path executed with meaningful positive extrusion.

`D_printed = Σ d_xy(printing moves)`

This is a toolpath-length normalization metric, not “meters of filament”.

## Retractions per printed meter

`R_per_m = N_retractions / (D_printed_mm / 1000)`

If printed distance is effectively zero, represent this metric as unavailable rather than infinity.

## Retraction distance

For each episode, `D_retract`.

The analyzer records:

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

The implemented boundary is strictly `< T`, covered by unit tests.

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

The aggregate stores exact count, sum, minimum, maximum, and mean recovery delta. The recovery-imbalance finding compares the absolute mean with the configured tolerance.

## Layer metrics

For each logical layer the result stores:

- layer index;
- printable Z;
- completed retractions;
- incomplete retractions;
- short-travel retraction count;
- exact retract-distance statistics;
- exact protected-travel statistics.

## Layer concentration

The result reports the maximum completed retractions in one layer and the fraction of all completed retractions in the busiest ten percent of observed layers. Reports expose those values directly rather than an opaque health score.

## Frequency

For timestamps `t_i` and window W:

`F(t) = N((t-W, t]) / W`

The analyzer computes peak frequencies for:

- 1 s;
- 5 s;
- 30 s.

Use a deque/sliding queue. Each event enters and leaves a window once, yielding O(n).

## Bursts

A burst groups retractions where the gap between consecutive events is no larger than configured `G`.

A retained burst summary contains:

- retraction count;
- estimated start/end time;
- total retract distance;
- mean protected travel;
- layer range;
- XY bounds.

Burst summaries are capped by `MaximumBurstSummaries`; additional qualifying summaries increment a dropped-summary count.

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

JSON quantile summaries expose both exact source count and retained sample count so approximation is explicit.

## Bounded quantile estimator

Median, P90, P95 and P99 use a deterministic fixed-capacity reservoir sample. While the observed count does not exceed the configured capacity, estimates use every value. Above the capacity, the reservoir is a reproducible uniform sample of the full stream.

The result reports both the exact source count and retained sample count. Sampling introduces statistical error and does not provide a deterministic absolute-error bound; tests use uniform generated data with explicit tolerance bands. Quantile sampling never changes exact counts, sums, extrema, histograms, threshold counts, findings inputs or visualization sampling.
