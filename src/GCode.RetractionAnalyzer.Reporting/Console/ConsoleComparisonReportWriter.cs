using System.Globalization;
using System.Text;
using GCode.RetractionAnalyzer.Reporting.Comparison;

namespace GCode.RetractionAnalyzer.Reporting.Console;

public sealed class ConsoleComparisonReportWriter : IComparisonReportWriter
{
    public async ValueTask WriteAsync(ComparisonReportModel report, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(destination);
        using StreamWriter writer = new(destination, new UTF8Encoding(false), 4096, leaveOpen: true);
        await writer.WriteLineAsync($"Comparison: {report.BeforeSource} -> {report.AfterSource}".AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.WriteLineAsync("Objective metric deltas".AsMemory(), cancellationToken).ConfigureAwait(false);
        foreach (ComparisonMetricReport metric in report.ObjectiveDeltas)
        {
            string delta = metric.PercentagePointDelta is double points
                ? $"{Format(points)} percentage points"
                : metric.AbsoluteDelta is double absolute ? $"{Format(absolute)} {metric.Unit}" : "n/a";
            string relative = metric.RelativeChangePercent is double percent ? $" ({Format(percent)}% relative)" : string.Empty;
            await writer.WriteLineAsync($"- {metric.Label}: {Format(metric.Before)} -> {Format(metric.After)}; delta {delta}{relative}".AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await writer.WriteLineAsync("Recommendation interpretation".AsMemory(), cancellationToken).ConfigureAwait(false);
        if (report.RecommendationInterpretation.IsEmpty)
        {
            await writer.WriteLineAsync("- No recommendations were present in the baseline analysis.".AsMemory(), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            foreach (ComparisonVerificationReport verification in report.RecommendationInterpretation)
            {
                await writer.WriteLineAsync($"- {verification.RecommendationId}: {verification.Outcome} — {verification.Interpretation}".AsMemory(), cancellationToken).ConfigureAwait(false);
            }
        }

        await writer.WriteLineAsync("Trade-offs".AsMemory(), cancellationToken).ConfigureAwait(false);
        if (report.TradeOffs.IsEmpty)
        {
            await writer.WriteLineAsync("- No defined cross-metric trade-off was detected.".AsMemory(), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            foreach (string tradeOff in report.TradeOffs)
            {
                await writer.WriteLineAsync($"- {tradeOff}".AsMemory(), cancellationToken).ConfigureAwait(false);
            }
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Format(double? value) =>
        value is double number ? number.ToString("0.###", CultureInfo.InvariantCulture) : "n/a";
}
