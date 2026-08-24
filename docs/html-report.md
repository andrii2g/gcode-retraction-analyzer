# Interactive HTML report

## Goal

Generate one standalone file:

```text
model.retraction-analysis.html
```

No web server, no ASP.NET runtime, no npm build, no CDN, no network requests.

## Data model

The report embeds a bounded presentation model derived from `AnalysisResult`.

Exact values appear in KPI/findings sections. High-volume charts use pre-aggregated or deterministically sampled datasets.

## Layout

### Header

- source filename;
- source size;
- tool/schema version;
- layer count;
- estimated print time;
- analysis status.

### KPI grid

Primary:

- total retractions;
- retractions per printed meter;
- short-travel ratio;
- peak 1-second frequency.

Secondary:

- median retract distance;
- median protected travel;
- reciprocating movement ratio;
- worst layer by count.

### Findings

Expandable cards:

- severity/code;
- evidence;
- affected region;
- interpretation;
- suggested experiment;
- verification metric;
- trade-offs.

Clicking an affected region should filter/highlight charts when practical.

## Charts

### Retractions per layer

X = logical layer  
Y = count

Tooltip:

- layer;
- Z;
- count;
- short-travel ratio;
- peak frequency.

### Frequency timeline

X = estimated time  
Y = retractions/s

Selectable 1 s / 5 s / 30 s series or separately aggregated data.

### Protected-travel histogram

Shows how much XY travel each retraction protects.

### Retraction-distance histogram

Reveals consistent, multimodal, or outlier distances.

### Retraction scatter

Default:

- X = layer;
- Y = protected travel distance.

Optional Y choices may include retract distance, retracted duration, recovery delta.

### XY retraction locations

Not a full G-code renderer.

Show only analysis-relevant positions with filters:

- all sampled;
- short travel;
- bursts;
- distance outliers;
- selected layer range.

## Threshold simulator

Show candidate thresholds and the count/share of existing events below them.

Always show the counterfactual caveat.

## Accessibility

- semantic headings;
- keyboard-focusable controls;
- sufficient non-color cues for severity;
- tooltip data accessible through focus when feasible;
- responsive width;
- honor `prefers-color-scheme`.

## Security

Untrusted source values include:

- filename;
- G-code comments;
- optional slicer metadata.

Never concatenate unescaped values directly into HTML or script blocks.

For embedded JSON, ensure `</script>` and equivalent sequences cannot break out of the data container.

## Rendering choice

SVG is preferred for moderate-size line/histogram charts because it is inspectable and sharp.

For dense scatter/spatial plots, Canvas is acceptable if it materially improves responsiveness.

No external chart library is required for the MVP; small purpose-built renderers are acceptable and keep the report offline.
