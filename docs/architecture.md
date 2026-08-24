# Architecture

## Purpose

The system is a streaming static analyzer for sliced G-code. It reconstructs only the machine state required to reason about extrusion and retraction, then computes exact aggregate metrics while retaining only bounded data for visualization.

## Component diagram

```mermaid
flowchart LR
    File[G-code file] --> Reader[Streaming reader]
    Reader --> Parser[G-code tokenizer/parser]
    Parser --> State[Machine state updater]
    State --> Detector[Retraction detector/tracker]
    State --> Clock[Timing estimator]

    Detector --> Aggregator[Online analysis aggregator]
    Clock --> Aggregator

    Aggregator --> Findings[Finding engine]
    Aggregator --> Visual[Bounded visualization datasets]

    Findings --> Recommendations[Recommendation engine]
    Aggregator --> Result[AnalysisResult]
    Recommendations --> Result
    Visual --> Result

    Result --> Console[Console report]
    Result --> JSON[JSON report]
    Result --> HTML[Interactive HTML report]

    Result --> Compare[Comparison engine]
    Compare --> CompareReports[Console/JSON/HTML comparison]
```

## Project responsibilities

### Core

Owns:

- streaming line reading;
- tokenization;
- parsed G-code command representation;
- machine state;
- movement geometry;
- timing primitives;
- retraction detection/pairing;
- generic online statistics.

Does not own:

- finding thresholds;
- recommendation text;
- CLI;
- JSON schema;
- HTML;
- comparison reports.

### Analysis

Owns:

- analysis orchestration;
- aggregation;
- layer/frequency/travel/extrusion metrics;
- findings;
- recommendations;
- threshold simulation;
- bounded visualization datasets;
- final `AnalysisResult`.

### Reporting

Owns representation only:

- console;
- JSON;
- HTML.

No report writer may recalculate core metrics differently.

### Compare

Consumes completed analysis results and calculates deltas and recommendation verification. The CLI can compare compatible saved JSON without rereading G-code.

### CLI

Thin orchestration layer:

- parse arguments;
- validate paths/options;
- start analysis/comparison;
- show progress;
- select report writers;
- map failures to exit codes;
- handle cancellation.

## Data flow invariant

A source G-code line is allowed to disappear from memory once its effects have been applied to machine state and online aggregators, unless a bounded diagnostic/sample structure intentionally retains a compact representation.

## No full event log by default

Retraction episodes are processed incrementally. The analyzer may keep:

- current incomplete episode;
- bounded sliding frequency windows;
- per-layer aggregates;
- fixed histograms;
- bounded burst summaries if configured;
- bounded visualization samples.

It must not retain every episode merely because a later chart might want it.

## Extensibility seams

Additional functionality should be introduced behind clear seams:

- slicer metadata decoder;
- firmware retraction decoder;
- multi-tool state;
- additional finding rules;
- additional report writers.

Do not generalize these seams without a concrete requirement or measured need.
