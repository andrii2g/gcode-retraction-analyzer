using System.Globalization;
using System.Text.Json;
using GCode.RetractionAnalyzer.Benchmarks;

BenchmarkOptions options;
try
{
    options = BenchmarkOptions.Parse(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine(BenchmarkOptions.Usage);
    return 2;
}

string directory = Path.Combine(
    Path.GetTempPath(),
    "gcode-retraction-analyzer-benchmarks",
    Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
Directory.CreateDirectory(directory);
List<BenchmarkMeasurement> measurements = [];
try
{
    foreach (int size in options.SizesMebibytes)
    {
        Console.WriteLine($"Generating deterministic ~{size} MiB fixture...");
        BenchmarkFixture fixture = await BenchmarkFixture.CreateAsync(
            directory,
            size,
            CancellationToken.None);
        Console.WriteLine(
            $"Fixture: {fixture.SizeBytes / 1024d / 1024d:0.00} MiB, " +
            $"{fixture.CommandCount:N0} commands, {fixture.RetractionCount:N0} retractions");

        measurements.Add(await ParserBenchmarks.MeasureAsync(
            fixture,
            options.Warmups,
            options.Iterations));
        AnalyzerBenchmarks analyzer = new();
        measurements.Add(await analyzer.MeasureAsync(
            fixture,
            options.Warmups,
            options.Iterations));
        AnalysisResultOrThrow(analyzer);
        measurements.Add(await ReportBenchmarks.MeasureJsonAsync(
            fixture,
            analyzer.LastResult!,
            options.Warmups,
            options.Iterations));
        measurements.Add(await ReportBenchmarks.MeasureHtmlAsync(
            fixture,
            analyzer.LastResult!,
            options.Warmups,
            options.Iterations));
    }

    Print(measurements);
    if (options.JsonPath is not null)
    {
        string fullPath = Path.GetFullPath(options.JsonPath);
        string? parent = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        await File.WriteAllTextAsync(
            fullPath,
            JsonSerializer.Serialize(
                measurements,
                new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"JSON results: {fullPath}");
    }

    return 0;
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void AnalysisResultOrThrow(AnalyzerBenchmarks analyzer)
{
    if (analyzer.LastResult is null)
    {
        throw new InvalidOperationException("Analyzer benchmark did not produce a result.");
    }
}

static void Print(IEnumerable<BenchmarkMeasurement> measurements)
{
    Console.WriteLine();
    Console.WriteLine("Operation    Input MiB  Mean ms   MiB/s    Commands/s  B/cmd   B/retract  Output B");
    Console.WriteLine("----------- ---------- --------- -------- ------------ ------- ---------- --------");
    foreach (BenchmarkMeasurement item in measurements)
    {
        string perRetraction = item.AllocatedBytesPerRetraction?.ToString(
            "0.0",
            CultureInfo.InvariantCulture) ?? "n/a";
        Console.WriteLine(
            $"{item.Operation,-11} {item.InputBytes / 1024d / 1024d,10:0.00} " +
            $"{item.ElapsedMilliseconds,9:0.0} {item.MebibytesPerSecond,8:0.0} " +
            $"{item.CommandsPerSecond,12:0} {item.AllocatedBytesPerCommand,7:0.0} " +
            $"{perRetraction,10} {item.OutputBytes,8}");
    }
}

internal sealed record BenchmarkOptions(
    IReadOnlyList<int> SizesMebibytes,
    int Warmups,
    int Iterations,
    string? JsonPath)
{
    public const string Usage =
        "Usage: dotnet run -c Release --project benchmarks/GCode.RetractionAnalyzer.Benchmarks -- " +
        "[--sizes 10,100] [--warmups N] [--iterations N] [--json path] [--quick]";

    public static BenchmarkOptions Parse(IReadOnlyList<string> arguments)
    {
        List<int> sizes = [10, 100];
        int warmups = 1;
        int iterations = 3;
        string? json = null;
        for (int index = 0; index < arguments.Count; index++)
        {
            switch (arguments[index])
            {
                case "--quick":
                    sizes = [10];
                    warmups = 0;
                    iterations = 1;
                    break;
                case "--sizes":
                    sizes = ParseSizes(ReadValue(arguments, ref index));
                    break;
                case "--warmups":
                    warmups = ParseNonNegative(ReadValue(arguments, ref index), "--warmups");
                    break;
                case "--iterations":
                    iterations = ParsePositive(ReadValue(arguments, ref index), "--iterations");
                    break;
                case "--json":
                    json = ReadValue(arguments, ref index);
                    break;
                case "-h":
                case "--help":
                    Console.WriteLine(Usage);
                    Environment.Exit(0);
                    break;
                default:
                    throw new ArgumentException($"Unknown benchmark option '{arguments[index]}'.");
            }
        }

        return new BenchmarkOptions(sizes, warmups, iterations, json);
    }

    private static string ReadValue(IReadOnlyList<string> arguments, ref int index)
    {
        if (++index >= arguments.Count || string.IsNullOrWhiteSpace(arguments[index]))
        {
            throw new ArgumentException($"Option '{arguments[index - 1]}' requires a value.");
        }

        return arguments[index];
    }

    private static List<int> ParseSizes(string value)
    {
        List<int> sizes = [];
        foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            sizes.Add(ParsePositive(part, "--sizes"));
        }

        return sizes.Count == 0
            ? throw new ArgumentException("Option '--sizes' requires at least one positive size.")
            : sizes;
    }

    private static int ParsePositive(string value, string option)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ||
            parsed <= 0)
        {
            throw new ArgumentException($"Option '{option}' requires a positive integer.");
        }

        return parsed;
    }

    private static int ParseNonNegative(string value, string option)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ||
            parsed < 0)
        {
            throw new ArgumentException($"Option '{option}' requires a non-negative integer.");
        }

        return parsed;
    }
}
