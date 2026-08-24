using GCode.RetractionAnalyzer.Core.Parsing;
using Xunit;

namespace GCode.RetractionAnalyzer.Core.Tests;

public sealed class GCodeReaderTests
{
    [Fact]
    public async Task Reader_streams_lf_and_crlf_lines_with_positions()
    {
        using StringReader reader = new("G90\r\nG1 X1\n\nM83");
        List<GCodeLine> lines = [];

        await foreach (GCodeLine line in GCodeReader.ReadAsync(reader, TestContext.Current.CancellationToken))
        {
            lines.Add(line);
        }

        Assert.Equal(4, lines.Count);
        Assert.Equal(new GCodeLine(1, 0, "G90"), lines[0]);
        Assert.Equal(new GCodeLine(2, 5, "G1 X1"), lines[1]);
        Assert.Equal(new GCodeLine(3, 11, string.Empty), lines[2]);
        Assert.Equal(new GCodeLine(4, 12, "M83"), lines[3]);
    }

    [Fact]
    public async Task Reader_returns_no_lines_for_blank_input()
    {
        using StringReader reader = new(string.Empty);
        int count = 0;

        await foreach (GCodeLine _ in GCodeReader.ReadAsync(reader, TestContext.Current.CancellationToken))
        {
            count++;
        }

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Stream_overload_leaves_caller_stream_open()
    {
        await using MemoryStream stream = new("G90\n"u8.ToArray());
        int count = 0;

        await foreach (GCodeLine _ in GCodeReader.ReadAsync(stream, TestContext.Current.CancellationToken))
        {
            count++;
        }

        Assert.Equal(1, count);
        Assert.True(stream.CanRead);
    }
}
