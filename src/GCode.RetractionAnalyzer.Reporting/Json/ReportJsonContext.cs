using System.Text.Json.Serialization;
using GCode.RetractionAnalyzer.Reporting.Html;

namespace GCode.RetractionAnalyzer.Reporting.Json;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(JsonReport))]
[JsonSerializable(typeof(GCode.RetractionAnalyzer.Reporting.Comparison.ComparisonReportModel))]
[JsonSerializable(typeof(HtmlReportModel))]
public sealed partial class ReportJsonContext : JsonSerializerContext;
