using System.Globalization;
using System.Text;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Analysis.Findings;
using GCode.RetractionAnalyzer.Analysis.Recommendations;

namespace GCode.RetractionAnalyzer.Reporting.Console;

public sealed class ConsoleReportWriter : IReportWriter
{
    public async ValueTask WriteAsync(
        AnalysisResult result,
        ReportMetadata metadata,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(destination);

        using StreamWriter writer = new(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 1024,
            leaveOpen: true)
        {
            NewLine = "\n",
        };

        writer.WriteLine($"G-code retraction analysis: {metadata.SourceName}");
        writer.WriteLine($"Lines: {result.ParsedLines.ToString(CultureInfo.InvariantCulture)}");
        writer.WriteLine($"Completed retractions: {result.Retractions.CompletedCount.ToString(CultureInfo.InvariantCulture)}");
        writer.WriteLine($"Incomplete retractions: {result.Retractions.IncompleteCount.ToString(CultureInfo.InvariantCulture)}");
        writer.WriteLine(FormattableString.Invariant(
            $"Peak frequency (1 s): {result.Frequency.PeakOneSecond:F3}/s"));
        writer.WriteLine(FormattableString.Invariant(
            $"Travel XY: {result.Travel.TravelXYDistance:F3} mm"));
        writer.WriteLine(FormattableString.Invariant(
            $"Estimated time: {result.Timing.EstimatedPrintTime.TotalSeconds:F3} s"));
        writer.WriteLine();
        writer.WriteLine($"Findings ({result.Findings.Length.ToString(CultureInfo.InvariantCulture)}):");

        if (result.Findings.IsEmpty)
        {
            writer.WriteLine("  none");
        }
        else
        {
            foreach (Finding finding in result.Findings)
            {
                writer.WriteLine($"  [{finding.CodeText}] {finding.Severity}: {finding.Title}");
                writer.WriteLine($"    {finding.Interpretation}");
            }
        }

        writer.WriteLine();
        writer.WriteLine($"Recommendations ({result.Recommendations.Length.ToString(CultureInfo.InvariantCulture)}):");
        if (result.Recommendations.IsEmpty)
        {
            writer.WriteLine("  none");
        }
        else
        {
            foreach (Recommendation recommendation in result.Recommendations)
            {
                string state = recommendation.IsSuppressed ? "suppressed" : "active";
                writer.WriteLine($"  [{recommendation.Id}] {state}: {recommendation.Experiment.Action}");
                if (recommendation.IsSuppressed)
                {
                    writer.WriteLine($"    {recommendation.SuppressionReason}");
                }
            }
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
