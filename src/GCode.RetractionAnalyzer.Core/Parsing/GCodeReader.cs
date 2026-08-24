using System.Runtime.CompilerServices;
using System.Text;

namespace GCode.RetractionAnalyzer.Core.Parsing;

public readonly record struct GCodeLine(long LineNumber, long SourceOffset, string Text);

public static class GCodeReader
{
    private const int BufferSize = 4096;

    public static async IAsyncEnumerable<GCodeLine> ReadAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using StreamReader reader = new(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            BufferSize,
            leaveOpen: true);

        await foreach (GCodeLine line in ReadAsync(reader, cancellationToken).ConfigureAwait(false))
        {
            yield return line;
        }
    }

    public static async IAsyncEnumerable<GCodeLine> ReadAsync(
        TextReader reader,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);

        char[] buffer = new char[BufferSize];
        StringBuilder currentLine = new();
        long lineNumber = 1;
        long position = 0;
        long lineStart = 0;
        bool previousWasCarriageReturn = false;

        while (true)
        {
            int charactersRead = await reader
                .ReadAsync(buffer.AsMemory(), cancellationToken)
                .ConfigureAwait(false);

            if (charactersRead == 0)
            {
                break;
            }

            for (int index = 0; index < charactersRead; index++)
            {
                char character = buffer[index];

                if (previousWasCarriageReturn)
                {
                    previousWasCarriageReturn = false;
                    if (character == '\n')
                    {
                        position++;
                        lineStart = position;
                        continue;
                    }
                }

                if (character is '\r' or '\n')
                {
                    yield return new GCodeLine(lineNumber, lineStart, currentLine.ToString());
                    currentLine.Clear();
                    position++;
                    lineNumber++;
                    lineStart = position;
                    previousWasCarriageReturn = character == '\r';
                    continue;
                }

                currentLine.Append(character);
                position++;
            }
        }

        if (currentLine.Length > 0)
        {
            yield return new GCodeLine(lineNumber, lineStart, currentLine.ToString());
        }
    }
}
