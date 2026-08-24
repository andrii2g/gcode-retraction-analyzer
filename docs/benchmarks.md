# Performance benchmarks

## Purpose

The dependency-free harness generates deterministic G-code in the system temporary directory, measures it, and deletes it.

Measured operations:

- line reading plus tokenization;
- end-to-end analysis;
- JSON report generation;
- self-contained HTML report generation.

It reports MiB/s, commands/s, allocated bytes per command and completed retraction, report output size, managed heap, and process peak working set. Report throughput is normalized by source G-code size only for comparison.

## Reproduce

Quick diagnostic:

    dotnet run -c Release --project benchmarks/GCode.RetractionAnalyzer.Benchmarks -- --quick

Required 10 MiB and 100 MiB run:

    dotnet run -c Release --project benchmarks/GCode.RetractionAnalyzer.Benchmarks -- --sizes 10,100 --warmups 1 --iterations 3 --json artifacts/phase8-benchmarks.json

Those 10/100 sizes, one warmup, and three iterations are the defaults. Timing varies with CPU power policy, storage cache, antivirus, runtime tiering, and host activity. Compare changes on the same machine with the same command.

Optional 1 GiB local run:

    dotnet run -c Release --project benchmarks/GCode.RetractionAnalyzer.Benchmarks -- --sizes 1024 --warmups 0 --iterations 1

Generated large fixtures are never stored in the repository.

## Phase 8 optimization evidence

Environment:

- Windows 10.0.26100, win-x64;
- AMD Ryzen 7 8845HS;
- .NET SDK 10.0.400 and runtime 10.0.11;
- Release build;
- deterministic 10 MiB fixture with 687,590 commands and 171,897 completed retractions;
- one diagnostic iteration without warmup.

Before optimization:

| Operation | MiB/s | Commands/s | Allocated B/command |
|---|---:|---:|---:|
| Parser | 13.1 | 902,219 | 670.3 |
| Analyzer | 9.1 | 624,283 | 1,666.6 |

After adding a no-comment tokenizer fast path:

| Operation | MiB/s | Commands/s | Allocated B/command |
|---|---:|---:|---:|
| Parser | 13.7 | 942,637 | 512.3 |
| Analyzer | 9.8 | 672,114 | 1,508.6 |

Parser allocation fell about 23.6% and analyzer allocation about 9.5%. Observed parser throughput rose about 4.5% and analyzer throughput about 7.7%. No additional production optimization was made without further evidence.

Raw results belong under artifacts and are ignored by Git.

## Complexity and memory

- parser: O(lines);
- state and retraction processing: O(movements);
- sliding frequency windows: O(retractions);
- layer aggregation: O(retractions), retaining state proportional to layers;
- retained memory: O(layers + histogram buckets + active windows + configured visualization and burst caps).

Allocated bytes measure churn, not retention. The million-command integration test separately verifies bounded retained managed memory.
