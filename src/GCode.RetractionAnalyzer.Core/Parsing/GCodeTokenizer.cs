using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace GCode.RetractionAnalyzer.Core.Parsing;

public static class GCodeTokenizer
{
    private const int MaximumIssuesPerLine = 8;

    public static GCodeParseResult Parse(
        string line,
        long lineNumber = 1,
        long sourceOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Parse(new GCodeLine(lineNumber, sourceOffset, line));
    }

    public static GCodeParseResult Parse(GCodeLine line)
    {
        (string code, string? comment) = SeparateComments(line.Text);
        ImmutableArray<GCodeWord>.Builder words = ImmutableArray.CreateBuilder<GCodeWord>();
        ImmutableArray<GCodeParseIssue>.Builder issues =
            ImmutableArray.CreateBuilder<GCodeParseIssue>();

        char commandLetter = default;
        int commandCode = default;
        bool hasCommand = false;
        int index = 0;

        while (index < code.Length)
        {
            if (char.IsWhiteSpace(code[index]))
            {
                index++;
                continue;
            }

            if (!char.IsLetter(code[index]))
            {
                AddIssue(
                    issues,
                    line,
                    index,
                    code[index].ToString(CultureInfo.InvariantCulture),
                    "Expected a G-code word letter.");
                index++;
                continue;
            }

            int wordColumn = index;
            char letter = char.ToUpperInvariant(code[index]);
            index++;

            while (index < code.Length && char.IsWhiteSpace(code[index]))
            {
                index++;
            }

            int numberStart = index;
            ReadNumber(code, ref index);
            ReadOnlySpan<char> numberText = code.AsSpan(numberStart, index - numberStart);

            if (numberText.IsEmpty ||
                !double.TryParse(
                    numberText,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double value) ||
                !double.IsFinite(value))
            {
                AddIssue(
                    issues,
                    line,
                    wordColumn,
                    code.AsSpan(wordColumn, Math.Max(1, index - wordColumn)).ToString(),
                    "G-code word has a missing or invalid finite numeric value.");
                continue;
            }

            if (!hasCommand && letter is 'G' or 'M')
            {
                hasCommand = true;
                commandLetter = letter;

                if (value >= int.MinValue &&
                    value <= int.MaxValue &&
                    Math.Truncate(value) == value)
                {
                    commandCode = (int)value;
                }
                else
                {
                    commandCode = int.MinValue;
                }

                continue;
            }

            words.Add(new GCodeWord(letter, value));
        }

        GCodeCommandKind kind = Classify(commandLetter, commandCode, hasCommand, code);
        GCodeCommand command = new(
            kind,
            commandLetter,
            commandCode,
            words.ToImmutable(),
            comment,
            line.LineNumber,
            line.SourceOffset);

        return new GCodeParseResult(command, issues.ToImmutable());
    }

    private static GCodeCommandKind Classify(
        char commandLetter,
        int commandCode,
        bool hasCommand,
        string code)
    {
        if (!hasCommand)
        {
            return string.IsNullOrWhiteSpace(code)
                ? GCodeCommandKind.Empty
                : GCodeCommandKind.Unknown;
        }

        return (commandLetter, commandCode) switch
        {
            ('G', 0 or 1) => GCodeCommandKind.LinearMove,
            ('G', 90) => GCodeCommandKind.SetAbsoluteCoordinates,
            ('G', 91) => GCodeCommandKind.SetRelativeCoordinates,
            ('G', 92) => GCodeCommandKind.SetPosition,
            ('M', 82) => GCodeCommandKind.SetAbsoluteExtrusion,
            ('M', 83) => GCodeCommandKind.SetRelativeExtrusion,
            _ => GCodeCommandKind.Unknown,
        };
    }

    private static void ReadNumber(string text, ref int index)
    {
        if (index < text.Length && text[index] is '+' or '-')
        {
            index++;
        }

        while (index < text.Length && char.IsDigit(text[index]))
        {
            index++;
        }

        if (index < text.Length && text[index] == '.')
        {
            index++;
            while (index < text.Length && char.IsDigit(text[index]))
            {
                index++;
            }
        }

        if (index < text.Length && text[index] == 'e')
        {
            int exponentStart = index;
            index++;

            if (index < text.Length && text[index] is '+' or '-')
            {
                index++;
            }

            int exponentDigits = index;
            while (index < text.Length && char.IsDigit(text[index]))
            {
                index++;
            }

            if (index == exponentDigits)
            {
                index = exponentStart;
            }
        }
    }

    private static void AddIssue(
        ImmutableArray<GCodeParseIssue>.Builder issues,
        GCodeLine line,
        int zeroBasedColumn,
        string token,
        string message)
    {
        if (issues.Count >= MaximumIssuesPerLine)
        {
            return;
        }

        issues.Add(new GCodeParseIssue(
            line.LineNumber,
            line.SourceOffset,
            zeroBasedColumn + 1,
            token,
            message));
    }

    private static (string Code, string? Comment) SeparateComments(string line)
    {
        if (line.IndexOfAny(';', '(') < 0)
        {
            return (line, null);
        }

        StringBuilder code = new(line.Length);
        StringBuilder? comment = null;
        bool inParentheticalComment = false;

        for (int index = 0; index < line.Length; index++)
        {
            char character = line[index];

            if (!inParentheticalComment && character == ';')
            {
                comment ??= new StringBuilder();
                if (comment.Length > 0 && index + 1 < line.Length)
                {
                    comment.Append(' ');
                }

                comment.Append(line.AsSpan(index + 1).Trim());
                break;
            }

            if (!inParentheticalComment && character == '(')
            {
                inParentheticalComment = true;
                comment ??= new StringBuilder();
                code.Append(' ');
                continue;
            }

            if (inParentheticalComment)
            {
                if (character == ')')
                {
                    inParentheticalComment = false;
                    code.Append(' ');
                }
                else
                {
                    comment!.Append(character);
                }

                continue;
            }

            code.Append(character);
        }

        string? normalizedComment = comment?.ToString().Trim();
        return (code.ToString(), string.IsNullOrEmpty(normalizedComment) ? null : normalizedComment);
    }
}
