# Findings and recommendations

## Philosophy

The analyzer reports what the G-code contains. It may infer plausible causes, but it cannot know the printer, filament, hotend, slicer profile, moisture level, temperature, or actual print outcome from G-code alone.

Therefore:

> A recommendation is a testable experiment, not an automatic prescription.

## Structure

Every finding separates:

1. **Evidence** — objective numbers.
2. **Interpretation** — what pattern the numbers suggest.
3. **Suggested experiment** — a reasonable slicer/model investigation.
4. **Verification metric** — what to compare after re-slicing.
5. **Expected direction** — lower/higher/closer-to-zero.
6. **Trade-offs/caveats**.

## Implemented rules

### RET001 — Excessive short-travel retractions

Evidence example:

```text
3,814 / 18,442 completed retractions (20.7%) protect < 1.0 mm XY travel.
```

Interpretation:

Frequent retract/recover cycling may be protecting extremely short travel moves.

Experiment:

Test a somewhat larger “minimum travel before retraction”/equivalent slicer rule.

Verify:

- short-travel retraction ratio: lower;
- peak frequency: preferably lower;
- long unretracted-travel metrics: ensure they do not worsen excessively.

### RET002 — High retraction frequency

Evidence:

```text
Peak estimated 1-second frequency: 13/s
```

Interpretation:

The extruder is commanded through rapid repeated retract/recover cycles.

Experiment:

Inspect affected layers first; reduce unnecessary triggers rather than automatically increasing retraction distance.

Verify:

Peak 1 s / 5 s frequency lower.

### RET003 — Retraction burst

Evidence includes layer/time/XY region and burst count.

Experiment:

Inspect the exact region for:

- small islands;
- text;
- thin walls;
- fragmented perimeters;
- supports;
- highly detailed features.

Consider geometry/orientation or travel-policy changes before global retraction-distance changes.

### RET004 — Retraction-distance outlier/multimodality

Evidence:

```text
98.2% near 0.8 mm; 1.8% near 1.6 mm.
```

Interpretation:

Multiple retraction behaviors are being generated.

Experiment:

Inspect whether special operations, tool changes, wipe, or slicer feature types explain the secondary cluster.

Do not label it bad without context.

### RET005 — Recovery imbalance

Evidence:

Median/mean recovery delta significantly away from zero.

Experiment:

Review extra restart/prime behavior if the slicer/profile exposes such a setting.

Verify:

Recovery delta moves toward intended behavior; avoid assuming exactly zero is always required.

### RET006 — Retraction concentration

Evidence:

A disproportionate share occurs in a small layer range.

Experiment:

Inspect local model geometry before globally changing the profile.

### RET007 — Long travel without retraction

Evidence:

Count/ratio of long travel moves occurring outside a retracted state.

Experiment:

Only if stringing is an observed symptom, inspect why these travels are intentionally not retracted (travel routing, combing/inside-only behavior, avoid-crossing policies).

### RET008 — High retraction-motion ratio

Evidence:

Backward + recovery filament movement is large relative to positive extrusion movement.

Experiment:

Reduce unnecessary event count before making retract distance more aggressive.

### RET009 — Incomplete/unpaired retraction

Evidence:

Outstanding retraction debt at EOF or other incomplete episode.

Interpretation:

May be legitimate end-of-print behavior or unsupported semantics; flag for inspection.

### RET010 — Rapid repeated cycles

Evidence:

Very short inter-retraction intervals or repeated tiny episodes.

Experiment:

Inspect high-detail geometry and travel policy.

## Threshold simulation

For each current completed retraction with protected distance `d`, and candidate threshold `T`, count `d < T`.

Example:

| Candidate threshold | Existing retracts below it | Share |
|---:|---:|---:|
| 0.5 mm | 1,042 | 5.7% |
| 1.0 mm | 3,814 | 20.7% |
| 1.5 mm | 5,901 | 32.0% |
| 2.0 mm | 7,184 | 39.0% |

Required caveat:

> This is a counterfactual analysis of the current toolpath. Re-slicing can change travel routing and event placement, so it is not an exact prediction of the next G-code.

## Conflict resolution

Rules must not emit mechanically contradictory advice.

Example conflict:

- high short-travel retraction ratio suggests fewer short retracts;
- high long-unretracted-travel ratio suggests inadequate coverage for long travels.

Resolution:

Recommend inspecting the slicer's travel/retraction policy and affected regions rather than simply increasing/decreasing one global threshold.

## No opaque “health score” in the MVP

A single 0–100 score hides assumptions and can imply false precision. Prefer explainable metrics and findings.
