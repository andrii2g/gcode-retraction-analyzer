using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Reporting;

public sealed record ReportMetadata(
    string SourceName,
    long? SourceLength,
    string ToolVersion);

public interface IReportWriter
{
    ValueTask WriteAsync(
        AnalysisResult result,
        ReportMetadata metadata,
        Stream destination,
        CancellationToken cancellationToken = default);
}
