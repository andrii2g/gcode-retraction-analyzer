namespace GCode.RetractionAnalyzer.Core.Parsing;

public sealed record GCodeParseIssue(
    long LineNumber,
    long SourceOffset,
    int Column,
    string Token,
    string Message);
