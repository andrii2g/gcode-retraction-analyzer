using System.Globalization;
using System.Text;
using GCode.RetractionAnalyzer.Reporting.Comparison;

namespace GCode.RetractionAnalyzer.Reporting.Html;

public sealed class HtmlComparisonReportWriter : IComparisonReportWriter
{
    public async ValueTask WriteAsync(ComparisonReportModel report, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(destination);
        byte[] bytes = Encoding.UTF8.GetBytes(Render(report));
        await destination.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Render(ComparisonReportModel report)
    {
        StringBuilder html = new();
        html.Append("""<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>G-code retraction comparison</title><style>:root{color-scheme:light dark;font-family:system-ui,sans-serif}body{max-width:1200px;margin:auto;padding:2rem;line-height:1.45}h1,h2{line-height:1.15}table{border-collapse:collapse;width:100%;overflow-wrap:anywhere}th,td{border:1px solid #8886;padding:.55rem;text-align:right}th:first-child,td:first-child{text-align:left}.card{border:1px solid #8886;border-radius:.6rem;padding:1rem;margin:1rem 0}.muted{opacity:.75}.outcome{font-weight:650}</style></head><body><header><h1>G-code retraction comparison</h1><p>""");
        html.Append(HtmlEncoder.EncodeText(report.BeforeSource));
        html.Append(" &rarr; ");
        html.Append(HtmlEncoder.EncodeText(report.AfterSource));
        html.Append("""</p><p class="muted">Objective changes are reported separately from recommendation-specific interpretation.</p></header><main><section aria-labelledby="objective"><h2 id="objective">Objective metric deltas</h2><div class="card"><table><thead><tr><th>Metric</th><th>Before</th><th>After</th><th>Absolute delta</th><th>Relative change</th></tr></thead><tbody>""");
        foreach (ComparisonMetricReport metric in report.ObjectiveDeltas)
        {
            html.Append("<tr><td>");
            html.Append(HtmlEncoder.EncodeText(metric.Label));
            html.Append("</td><td>");
            html.Append(Format(metric.Before));
            html.Append("</td><td>");
            html.Append(Format(metric.After));
            html.Append("</td><td>");
            html.Append(metric.PercentagePointDelta is double points
                ? $"{Format(points)} percentage points"
                : metric.AbsoluteDelta is double absolute ? $"{Format(absolute)} {HtmlEncoder.EncodeText(metric.Unit)}" : "n/a");
            html.Append("</td><td>");
            html.Append(metric.RelativeChangePercent is double relative ? $"{Format(relative)}%" : "n/a");
            html.Append("</td></tr>");
        }

        html.Append("""</tbody></table></div></section><section aria-labelledby="interpretation"><h2 id="interpretation">Recommendation interpretation</h2><div class="card"><ul>""");
        if (report.RecommendationInterpretation.IsEmpty)
        {
            html.Append("<li>No recommendations were present in the baseline analysis.</li>");
        }
        else
        {
            foreach (ComparisonVerificationReport verification in report.RecommendationInterpretation)
            {
                html.Append("<li><span class=\"outcome\">");
                html.Append(HtmlEncoder.EncodeText(verification.RecommendationId));
                html.Append(": ");
                html.Append(HtmlEncoder.EncodeText(verification.Outcome));
                html.Append("</span> — ");
                html.Append(HtmlEncoder.EncodeText(verification.Interpretation));
                html.Append("</li>");
            }
        }

        html.Append("""</ul></div></section><section aria-labelledby="tradeoffs"><h2 id="tradeoffs">Trade-offs</h2><div class="card"><ul>""");
        if (report.TradeOffs.IsEmpty)
        {
            html.Append("<li>No defined cross-metric trade-off was detected.</li>");
        }
        else
        {
            foreach (string tradeOff in report.TradeOffs)
            {
                html.Append("<li>");
                html.Append(HtmlEncoder.EncodeText(tradeOff));
                html.Append("</li>");
            }
        }

        html.Append("</ul></div></section></main><footer class=\"muted\"><p>Schema ");
        html.Append(HtmlEncoder.EncodeText(report.SchemaVersion));
        html.Append(" · Tool ");
        html.Append(HtmlEncoder.EncodeText(report.ToolVersion));
        html.Append("</p></footer></body></html>");
        return html.ToString();
    }

    private static string Format(double? value) =>
        value is double number ? number.ToString("0.###", CultureInfo.InvariantCulture) : "n/a";
}
