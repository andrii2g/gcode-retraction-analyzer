using System.Collections.Immutable;

namespace GCode.RetractionAnalyzer.Core.Parsing;

public sealed record GCodeCommand(
    GCodeCommandKind Kind,
    char AddressLetter,
    int Code,
    ImmutableArray<GCodeWord> Words,
    string? Comment,
    long LineNumber,
    long SourceOffset)
{
    public bool TryGetWord(char letter, out double value)
    {
        char normalizedLetter = char.ToUpperInvariant(letter);

        for (int index = Words.Length - 1; index >= 0; index--)
        {
            GCodeWord word = Words[index];
            if (word.Letter == normalizedLetter)
            {
                value = word.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
