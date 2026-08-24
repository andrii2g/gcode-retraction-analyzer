using WebHtmlEncoder = System.Text.Encodings.Web.HtmlEncoder;

namespace GCode.RetractionAnalyzer.Reporting.Html;

public static class HtmlEncoder
{
    public static string EncodeText(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return WebHtmlEncoder.Default.Encode(value);
    }

    public static string EscapeEmbeddedJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return json
            .Replace("<", "\\u003C", StringComparison.Ordinal)
            .Replace(">", "\\u003E", StringComparison.Ordinal)
            .Replace("&", "\\u0026", StringComparison.Ordinal)
            .Replace("\u2028", "\\u2028", StringComparison.Ordinal)
            .Replace("\u2029", "\\u2029", StringComparison.Ordinal);
    }
}
