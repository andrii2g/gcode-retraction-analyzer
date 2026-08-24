using GCode.RetractionAnalyzer.Reporting.Comparison;

namespace GCode.RetractionAnalyzer.Reporting;

public interface IComparisonReportWriter
{
    ValueTask WriteAsync(ComparisonReportModel report, Stream destination, CancellationToken cancellationToken = default);
}
