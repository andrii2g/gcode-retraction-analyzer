using System.Globalization;
using System.Text;
using GCode.RetractionAnalyzer.Analysis;

namespace GCode.RetractionAnalyzer.Cli.Output;

public sealed class ProgressRenderer : IProgress<AnalysisProgress>, IDisposable
{
    private readonly object _gate = new();
    private readonly StreamWriter _writer;
    private long _lastReportedLines = -1;

    public ProgressRenderer(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        _writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 1024,
            leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n",
        };
    }

    public void Report(AnalysisProgress value)
    {
        lock (_gate)
        {
            if (value.ParsedLines == _lastReportedLines)
            {
                return;
            }

            _lastReportedLines = value.ParsedLines;
            string fraction = value.FractionComplete is double complete
                ? $" ({complete.ToString("P0", CultureInfo.InvariantCulture)})"
                : string.Empty;
            _writer.WriteLine(
                $"Analyzed {value.ParsedLines.ToString(CultureInfo.InvariantCulture)} lines{fraction}.");
        }
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
