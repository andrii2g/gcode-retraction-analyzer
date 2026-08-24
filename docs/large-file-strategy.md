# Large-file strategy

## Objective

The normal analysis path must remain practical for hundreds-of-megabytes or multi-gigabyte G-code.

## Prohibited design

Do not:

```csharp
File.ReadAllText(path);
File.ReadAllLines(path);
```

Do not build:

```text
List<GCodeCommand> allCommands
List<RetractionEpisode> allEpisodes
```

for normal analysis.

## Streaming pipeline

```text
FileStream
  -> buffered line reader
  -> tokenizer/parser
  -> state updater
  -> retraction tracker
  -> online aggregators
  -> bounded visualization sampler
```

Once a line's effects are incorporated, the line/command should normally become collectible.

## Memory model

Implemented retained-state scaling:

`O(layers + histogramBuckets + slidingWindowState + visualizationCaps + boundedBurstData)`

not:

`O(fileSize)`.

## Online statistics

Use exact streaming algorithms for:

- count;
- sum;
- mean;
- min/max;
- fixed histograms;
- configured-threshold counts.

Use bounded algorithms for arbitrary quantiles.

## Visualization

A browser should not receive millions of SVG circles.

Default visualization caps:

- scatter: 20k;
- spatial: 30k;
- timeline: 20k.

Options may change caps.

Deterministic sampling requirements:

- same input + options => same sampled dataset;
- early and late print regions should not be accidentally excluded;
- sampling must not influence findings.

Bucketed timelines are preferred when they communicate density better than point sampling.

## Progress

When the input is seekable, progress can be estimated from stream position / file length.

Progress reporting must not introduce a second pass.

## Malformed lines

A malformed line should not force retention of surrounding file content. Diagnostics should retain compact evidence such as:

- line number;
- bounded text preview;
- issue code.

Cap stored parse diagnostics to prevent a malformed huge file from consuming unbounded memory.

## Integration test

The integration suite generates 1,000,000 commands at runtime and verifies:

- deterministic totals;
- no all-lines/all-events collection;
- analysis completes under a reasonable memory envelope.

Measured throughput and allocation baselines are documented in `benchmarks.md` rather than enforced as hardware-dependent pass/fail targets.
