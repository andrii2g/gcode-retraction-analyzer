using System.Text.Json.Serialization;

namespace GCode.RetractionAnalyzer.Reporting.Json;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(JsonReport))]
public sealed partial class ReportJsonContext : JsonSerializerContext;
