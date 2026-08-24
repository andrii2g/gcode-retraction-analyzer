using System.Collections.Immutable;
using GCode.RetractionAnalyzer.Analysis.Aggregation;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;
using GCode.RetractionAnalyzer.Core.Parsing;
using GCode.RetractionAnalyzer.Core.Retractions;
using GCode.RetractionAnalyzer.Core.State;
using GCode.RetractionAnalyzer.Core.Timing;

namespace GCode.RetractionAnalyzer.Analysis;

public sealed class Analyzer
{
    public Task<AnalysisResult> AnalyzeAsync(
        Stream stream,
        AnalysisOptions? options = null,
        IProgress<AnalysisProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        long? sourceLength = stream.CanSeek ? stream.Length : null;
        return AnalyzeLinesAsync(
            GCodeReader.ReadAsync(stream, cancellationToken),
            sourceLength,
            options,
            progress,
            cancellationToken);
    }

    public Task<AnalysisResult> AnalyzeAsync(
        TextReader reader,
        AnalysisOptions? options = null,
        IProgress<AnalysisProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);

        return AnalyzeLinesAsync(
            GCodeReader.ReadAsync(reader, cancellationToken),
            sourceLength: null,
            options,
            progress,
            cancellationToken);
    }

    private static async Task<AnalysisResult> AnalyzeLinesAsync(
        IAsyncEnumerable<GCodeLine> lines,
        long? sourceLength,
        AnalysisOptions? requestedOptions,
        IProgress<AnalysisProgress>? progress,
        CancellationToken cancellationToken)
    {
        AnalysisOptions options = (requestedOptions ?? new AnalysisOptions()).Validate();
        MachineStateUpdater updater = new(epsilon: options.Epsilon);
        RetractionDetector detector = new(options.Epsilon);
        RetractionTracker tracker = new(options.Epsilon);
        MoveTimeEstimator timeEstimator = new(options.Epsilon);
        PrintClock clock = new();
        AnalysisAggregator aggregator = new(options);
        ImmutableArray<GCodeParseIssue>.Builder parseIssues =
            ImmutableArray.CreateBuilder<GCodeParseIssue>(
                Math.Min(options.MaximumParseIssues, 1024));

        long parsedLines = 0;
        long recognizedCommands = 0;
        long unknownCommands = 0;
        long parseIssueCount = 0;
        long sourcePosition = 0;

        await foreach (GCodeLine line in lines
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            parsedLines++;
            sourcePosition = line.SourceOffset + line.Text.Length;
            GCodeParseResult parsed = GCodeTokenizer.Parse(line);
            parseIssueCount += parsed.Issues.Length;

            foreach (GCodeParseIssue issue in parsed.Issues)
            {
                if (parseIssues.Count >= options.MaximumParseIssues)
                {
                    break;
                }

                parseIssues.Add(issue);
            }

            if (parsed.Command.Kind == GCodeCommandKind.Unknown)
            {
                unknownCommands++;
            }
            else if (parsed.Command.Kind != GCodeCommandKind.Empty)
            {
                recognizedCommands++;
            }

            MoveState? move = updater.Apply(parsed.Command);
            if (move is not null)
            {
                double outstandingDebtBeforeMove = tracker.OutstandingDebt;
                TimingEstimate estimate = timeEstimator.Estimate(move);
                bool timestampIsReliable = clock.IsTimelineReliable;
                TimeSpan timestamp = clock.Advance(estimate);
                aggregator.ObserveMove(move, estimate, outstandingDebtBeforeMove);

                RetractionEvent retractionEvent = detector.Detect(
                    move,
                    timestampIsReliable ? timestamp : null,
                    estimate.IsAvailable ? estimate.Duration : null);
                RetractionEpisode? episode = tracker.Process(retractionEvent);
                if (episode is not null)
                {
                    aggregator.ObserveEpisode(episode);
                }
            }

            if (progress is not null &&
                parsedLines % options.ProgressIntervalLines == 0)
            {
                progress.Report(new AnalysisProgress(
                    parsedLines,
                    sourcePosition,
                    CalculateFraction(sourcePosition, sourceLength)));
            }
        }

        RetractionEpisode? incomplete = tracker.CompleteAtEndOfStream();
        if (incomplete is not null)
        {
            aggregator.ObserveEpisode(incomplete);
        }

        progress?.Report(new AnalysisProgress(
            parsedLines,
            sourcePosition,
            sourceLength.HasValue ? 1 : null));

        AnalysisResult aggregateResult = aggregator.Build(
            parsedLines,
            recognizedCommands,
            unknownCommands,
            parseIssueCount,
            parseIssues.ToImmutable());
        ImmutableArray<Finding> findings = new FindingEngine().Evaluate(aggregateResult);
        ImmutableArray<Recommendation> recommendations =
            new RecommendationEngine().Create(aggregateResult, findings);
        IEnumerable<double> simulationThresholds = options.ShortTravelThresholds
            .Append(options.ShortTravelThreshold);
        ThresholdSimulation simulation =
            new ThresholdSimulator().Simulate(aggregateResult, simulationThresholds);

        return aggregateResult with
        {
            Findings = findings,
            Recommendations = recommendations,
            ThresholdSimulation = simulation,
        };
    }

    private static double? CalculateFraction(long position, long? length)
    {
        if (length is not > 0)
        {
            return null;
        }

        return Math.Clamp((double)position / length.Value, 0, 1);
    }
}
