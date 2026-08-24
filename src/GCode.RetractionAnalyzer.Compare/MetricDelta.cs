namespace GCode.RetractionAnalyzer.Compare;

public sealed record MetricDelta(
    string Key,
    string Label,
    string Unit,
    MetricDeltaKind Kind,
    double? Before,
    double? After,
    double? AbsoluteDelta,
    double? RelativeChangePercent,
    double? PercentagePointDelta)
{
    public static MetricDelta Create(
        string key,
        string label,
        string unit,
        MetricDeltaKind kind,
        double? before,
        double? after)
    {
        Validate(before, nameof(before));
        Validate(after, nameof(after));

        double? absolute = before is double oldValue && after is double newValue
            ? Normalize(newValue - oldValue)
            : null;
        double? relative = absolute is double delta && before is double denominator && denominator != 0
            ? delta / Math.Abs(denominator) * 100
            : null;
        double? percentagePoints = kind == MetricDeltaKind.Ratio && absolute is double ratioDelta
            ? ratioDelta * 100
            : null;
        return new MetricDelta(
            key,
            label,
            unit,
            kind,
            before,
            after,
            absolute,
            relative,
            percentagePoints);
    }

    private static double Normalize(double value) =>
        Math.Abs(value) <= 1e-12 ? 0 : value;
    private static void Validate(double? value, string parameterName)
    {
        if (value is double number && !double.IsFinite(number))
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}
