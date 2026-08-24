namespace GCode.RetractionAnalyzer.Core.Common;

internal static class Guard
{
    public static void NonNegative(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                "Value must be finite and non-negative.");
        }
    }
}
