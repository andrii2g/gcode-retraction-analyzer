using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Core.Parsing;

public sealed record GCodeParseResult(
    GCodeCommand Command,
    ImmutableArray<GCodeParseIssue> Issues)
{
    public bool HasIssues => !Issues.IsDefaultOrEmpty;
}
