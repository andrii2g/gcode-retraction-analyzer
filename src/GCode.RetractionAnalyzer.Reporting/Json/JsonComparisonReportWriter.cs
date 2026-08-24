using System.Text.Json;
using GCode.RetractionAnalyzer.Reporting.Comparison;

namespace GCode.RetractionAnalyzer.Reporting.Json;

public sealed class JsonComparisonReportWriter : IComparisonReportWriter
{
    public async ValueTask WriteAsync(ComparisonReportModel report, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(destination);
        await JsonSerializer.SerializeAsync(destination, report, ReportJsonContext.Default.ComparisonReportModel, cancellationToken).ConfigureAwait(false);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
