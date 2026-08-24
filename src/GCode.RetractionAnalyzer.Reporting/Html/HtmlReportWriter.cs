using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GCode.RetractionAnalyzer.Analysis;
using GCode.RetractionAnalyzer.Reporting.Json;

namespace GCode.RetractionAnalyzer.Reporting.Html;

public sealed class HtmlReportWriter : IReportWriter
{
    private const string CssResource =
        "GCode.RetractionAnalyzer.Reporting.Html.Assets.report.css";
    private const string JavaScriptResource =
        "GCode.RetractionAnalyzer.Reporting.Html.Assets.report.js";

    public async ValueTask WriteAsync(
        AnalysisResult result,
        ReportMetadata metadata,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(destination);

        HtmlReportModel model = HtmlReportModel.Create(result, metadata);
        string json = JsonSerializer.Serialize(
            model,
            ReportJsonContext.Default.HtmlReportModel);
        string safeJson = HtmlEncoder.EscapeEmbeddedJson(json);
        string css = ReadAsset(CssResource);
        string javaScript = ReadAsset(JavaScriptResource);
        string sourceName = HtmlEncoder.EncodeText(metadata.SourceName);
        string sourceSize = metadata.SourceLength is long bytes
            ? bytes.ToString("N0", CultureInfo.InvariantCulture) + " bytes"
            : "unknown size";
        string statusClass = model.Source.Status == "Critical"
            ? "critical"
            : model.Source.Status == "Warnings"
                ? "warning"
                : "ok";

        using StreamWriter writer = new(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16_384,
            leaveOpen: true)
        {
            NewLine = "\n",
        };
        await writer.WriteAsync($$"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src data:; connect-src 'none'; font-src 'none'; base-uri 'none'; form-action 'none'">
              <title>Retraction analysis — {{sourceName}}</title>
              <style>{{css}}</style>
            </head>
            <body>
              <a class="skip-link" href="#main">Skip to analysis</a>
              <header class="report-header">
                <div>
                  <p class="eyebrow">G-code retraction analysis</p>
                  <h1>{{sourceName}}</h1>
                  <p class="metadata">{{sourceSize}} · tool {{HtmlEncoder.EncodeText(metadata.ToolVersion)}} · schema {{HtmlEncoder.EncodeText(model.Source.SchemaVersion)}}</p>
                </div>
                <span class="status status-{{statusClass}}">{{HtmlEncoder.EncodeText(model.Source.Status)}}</span>
              </header>
              <main id="main">
                <section aria-labelledby="kpi-heading">
                  <h2 id="kpi-heading">Overview</h2>
                  <div id="kpi-grid" class="kpi-grid"></div>
                </section>

                <section aria-labelledby="findings-heading">
                  <div class="section-heading">
                    <div><h2 id="findings-heading">Findings and experiments</h2><p>Evidence first, with cautious experiments and verification metrics.</p></div>
                    <label>Severity <select id="severity-filter"><option value="all">All</option><option value="Information">Information</option><option value="Warning">Warning</option><option value="Critical">Critical</option></select></label>
                  </div>
                  <div id="findings" class="findings"></div>
                </section>

                <section class="filters" aria-labelledby="filter-heading">
                  <h2 id="filter-heading">Chart filters</h2>
                  <label>Minimum layer <input id="layer-min" type="number" step="1"></label>
                  <label>Maximum layer <input id="layer-max" type="number" step="1"></label>
                  <button id="reset-filters" type="button">Reset filters</button>
                </section>

                <section class="chart-grid" aria-label="Analysis charts">
                  <figure class="chart-card chart-wide"><h2>Retractions per layer</h2><canvas id="layer-chart" tabindex="0" aria-label="Retractions per layer chart"></canvas><figcaption id="layer-caption"></figcaption></figure>
                  <figure class="chart-card chart-wide"><div class="section-heading"><h2>Frequency timeline</h2><label>Window <select id="frequency-window"><option value="1">1 second</option><option value="5">5 seconds</option><option value="30">30 seconds</option></select></label></div><canvas id="frequency-chart" tabindex="0" aria-label="Estimated retraction frequency timeline"></canvas><figcaption id="frequency-caption"></figcaption></figure>
                  <figure class="chart-card"><h2>Protected-travel histogram</h2><canvas id="travel-histogram" tabindex="0" aria-label="Protected travel histogram"></canvas><figcaption>Exact counts from the complete stream.</figcaption></figure>
                  <figure class="chart-card"><h2>Retraction-distance histogram</h2><canvas id="retraction-histogram" tabindex="0" aria-label="Retraction distance histogram"></canvas><figcaption>Exact counts from the complete stream.</figcaption></figure>
                  <figure class="chart-card"><h2>Layer vs protected travel</h2><canvas id="scatter-chart" tabindex="0" aria-label="Layer versus protected travel scatter plot"></canvas><figcaption id="scatter-caption"></figcaption></figure>
                  <figure class="chart-card"><div class="section-heading"><h2>XY retraction locations</h2><label>Show <select id="spatial-filter"><option value="all">All</option><option value="short">Short travel</option><option value="bursts">Bursts</option><option value="outliers">Distance outliers</option></select></label></div><canvas id="spatial-chart" tabindex="0" aria-label="XY retraction location plot"></canvas><figcaption id="spatial-caption"></figcaption></figure>
                </section>

                <section aria-labelledby="threshold-heading">
                  <h2 id="threshold-heading">Threshold simulation</h2>
                  <div class="table-wrap"><table><thead><tr><th>Candidate threshold</th><th>Existing retracts below</th><th>Share</th></tr></thead><tbody id="threshold-table"></tbody></table></div>
                  <p id="threshold-caveat" class="callout"></p>
                </section>

                <details class="methodology">
                  <summary>Limitations and methodology</summary>
                  <ul id="methodology-list"></ul>
                </details>
              </main>
              <div id="chart-tooltip" class="tooltip" role="status" aria-live="polite"></div>
              <script id="report-data" type="application/json">{{safeJson}}</script>
              <script>{{javaScript}}</script>
            </body>
            </html>
            """).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ReadAsset(string resourceName)
    {
        Assembly assembly = typeof(HtmlReportWriter).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded report asset '{resourceName}' was not found.");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
