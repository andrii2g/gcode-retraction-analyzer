using GCode.RetractionAnalyzer.Core.Parsing;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class GCodeTokenizerTests
{
    [Fact]
    public void Tokenizer_parses_compact_motion_and_comment()
    {
        GCodeParseResult result = GCodeTokenizer.Parse(
            new GCodeLine(7, 42, "g1x10.5Y-2E1e-1 F1800 ; perimeter"));

        Assert.False(result.HasIssues);
        Assert.Equal(GCodeCommandKind.LinearMove, result.Command.Kind);
        Assert.Equal(7, result.Command.LineNumber);
        Assert.Equal(42, result.Command.SourceOffset);
        Assert.Equal("perimeter", result.Command.Comment);
        AssertWord(result.Command, 'X', 10.5);
        AssertWord(result.Command, 'Y', -2);
        AssertWord(result.Command, 'E', 0.1);
        AssertWord(result.Command, 'F', 1800);
    }

    [Fact]
    public void Tokenizer_preserves_parenthetical_comments()
    {
        GCodeParseResult result = GCodeTokenizer.Parse("G1 X1 (move right) Y2");

        Assert.False(result.HasIssues);
        Assert.Equal("move right", result.Command.Comment);
        AssertWord(result.Command, 'X', 1);
        AssertWord(result.Command, 'Y', 2);
    }

    [Fact]
    public void Tokenizer_accepts_blank_and_comment_only_lines()
    {
        GCodeParseResult blank = GCodeTokenizer.Parse("   ");
        GCodeParseResult comment = GCodeTokenizer.Parse(";LAYER:12");

        Assert.Equal(GCodeCommandKind.Empty, blank.Command.Kind);
        Assert.Equal(GCodeCommandKind.Empty, comment.Command.Kind);
        Assert.Equal("LAYER:12", comment.Command.Comment);
        Assert.False(blank.HasIssues);
        Assert.False(comment.HasIssues);
    }

    [Fact]
    public void Unknown_commands_are_safe_and_nonfatal()
    {
        GCodeParseResult unknownG = GCodeTokenizer.Parse("G999 X1 Y2");
        GCodeParseResult unknownM = GCodeTokenizer.Parse("M900 K0.05");

        Assert.Equal(GCodeCommandKind.Unknown, unknownG.Command.Kind);
        Assert.Equal(GCodeCommandKind.Unknown, unknownM.Command.Kind);
        Assert.False(unknownG.HasIssues);
        Assert.False(unknownM.HasIssues);
    }

    [Fact]
    public void Malformed_numeric_token_produces_bounded_issue()
    {
        GCodeParseResult result = GCodeTokenizer.Parse(
            "G1 Xnot-a-number Y20",
            lineNumber: 9,
            sourceOffset: 100);

        Assert.Equal(GCodeCommandKind.LinearMove, result.Command.Kind);
        Assert.True(result.HasIssues);
        Assert.InRange(result.Issues.Length, 1, 8);
        Assert.All(result.Issues, issue => Assert.Equal(9, issue.LineNumber));
        AssertWord(result.Command, 'Y', 20);
    }

    private static void AssertWord(GCodeCommand command, char letter, double expected)
    {
        Assert.True(command.TryGetWord(letter, out double actual));
        Assert.InRange(actual, expected - 1e-9, expected + 1e-9);
    }
}
