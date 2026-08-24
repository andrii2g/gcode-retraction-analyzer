namespace GCode.RetractionAnalyzer.Core.Common;

public static class Numeric
{
    public const double DefaultEpsilon = 1e-9;

    public static bool IsZero(double value, double epsilon = DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        return Math.Abs(value) <= epsilon;
    }

    public static bool IsPositive(double value, double epsilon = DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        return value > epsilon;
    }

    public static bool IsNegative(double value, double epsilon = DefaultEpsilon)
    {
        Guard.NonNegative(epsilon, nameof(epsilon));
        return value < -epsilon;
    }
}
