using System.Net;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace Dernek.Business.Services;

/// <summary>
/// Rich article storage is tagged to distinguish it from legacy plain text, with a strict HTML allowlist.
/// Use ToHtml for display and PlainText for summaries.
/// </summary>
public static class ArticleContent
{
    public const int MaxStoredLength = 32000;
    public const int MaxTextLength = 10000;
    public const string Marker = "<!--dernekotomasyonu-article-v1-->";

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        foreach (var tag in new[] { "p", "div", "br", "h1", "h2", "h3", "strong", "b", "em", "i", "u", "s", "strike", "del",
            "ul", "ol", "li", "blockquote", "pre", "code", "a", "hr", "table", "thead", "tbody", "tr", "th", "td", "span" })
            sanitizer.AllowedTags.Add(tag);
        sanitizer.AllowedAttributes.Clear();
        foreach (var attr in new[] { "href", "colspan", "rowspan" }) sanitizer.AllowedAttributes.Add(attr);
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("http");
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedCssProperties.Clear();
        return sanitizer;
    }

    public static string ToHtml(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        if (value.StartsWith(Marker, StringComparison.Ordinal))
            return CreateSanitizer().Sanitize(value[Marker.Length..]);
        return "<p>" + WebUtility.HtmlEncode(value).Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "<br>") + "</p>";
    }

    public static string PlainText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        if (!value.StartsWith(Marker, StringComparison.Ordinal)) return value;
        var html = System.Text.RegularExpressions.Regex.Replace(ToHtml(value), @"</(?:p|div|h[1-3]|li|td|th|blockquote|pre)>|<br\s*/?>", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return (new HtmlParser().ParseDocument(html).Body?.TextContent ?? "").Trim();
    }

    public static string Normalize(string? value, string label)
    {
        var raw = value?.Trim() ?? "";
        if (raw.Length > MaxStoredLength) throw new InvalidOperationException($"{label} çok uzun. İçeriği kısaltınız.");
        if (!raw.StartsWith(Marker, StringComparison.Ordinal))
        {
            if (raw.Length > MaxTextLength) throw new InvalidOperationException($"{label} en fazla {MaxTextLength} karakter olabilir.");
            return raw;
        }
        var html = ToHtml(raw);
        var text = new HtmlParser().ParseDocument(html).Body?.TextContent ?? "";
        if (text.Length > MaxTextLength) throw new InvalidOperationException($"{label} en fazla {MaxTextLength} karakter olabilir.");
        if (string.IsNullOrWhiteSpace(text)) return "";
        var normalized = Marker + html;
        if (normalized.Length > MaxStoredLength) throw new InvalidOperationException($"{label} çok uzun. İçeriği kısaltınız.");
        return normalized;
    }
}
