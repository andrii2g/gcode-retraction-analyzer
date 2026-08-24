# Testing strategy

## Test layers

### Unit tests

Fast deterministic tests for:

- tokenization;
- command parsing;
- state transitions;
- geometry;
- retraction debt;
- histograms;
- sliding windows;
- finding rules;
- recommendation conflicts;
- delta math.

### Integration tests

Stream complete sample G-code through the analyzer and compare the resulting structured metrics.

### Large generated-input tests

Generate input at runtime to validate bounded-memory design without checking huge fixtures into Git.

### Report tests

Validate output structure and escaping without requiring a browser automation stack for MVP.

## Golden values

Use hand-calculated small samples whenever possible.

Avoid giant snapshot files where a concise numeric assertion better explains the required behavior.

## Floating-point assertions

Use explicit tolerances appropriate to units.

Do not use exact binary floating-point equality for geometry/timing.

## Required regression themes

- G92 is never physical extrusion.
- G90/G91 does not silently change M82/M83 mode.
- Z-hop does not inflate layers.
- protected travel sums segments.
- partial recovery does not split episodes.
- sampling never changes exact metrics.
- percentage-point comparison math is correct.
- untrusted report text is escaped.
- malformed input cannot cause unbounded diagnostic retention.

## Performance testing

Do not make hardware-sensitive microbenchmarks normal unit-test pass/fail gates.

The dependency-free Release benchmark harness uses deterministic 10 MiB and 100 MiB generated inputs. Run:

```bash
dotnet run -c Release --project benchmarks/GCode.RetractionAnalyzer.Benchmarks -- --sizes 10,100 --warmups 1 --iterations 3
```

Benchmark results are diagnostic evidence, not brittle unit-test pass/fail thresholds. See `docs/benchmarks.md`.
