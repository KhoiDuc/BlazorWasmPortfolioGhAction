using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Components;

namespace BlazorWasmPortfolioGhAction.Services;

public interface IHtmlSanitizerService
{
    string Sanitize(string? html);
    MarkupString ToSafeMarkup(string? html);
}

/// <summary>
/// DOM-based allowlist HTML sanitizer (AngleSharp). Parses the fragment, keeps only
/// allowed tags/attributes, drops dangerous elements entirely and unwraps unknown ones.
/// </summary>
public class HtmlSanitizerService : IHtmlSanitizerService
{
    private static readonly HashSet<string> AllowedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "br", "strong", "b", "em", "i", "u", "s", "sub", "sup",
        "h1", "h2", "h3", "h4", "h5", "h6",
        "ul", "ol", "li", "blockquote", "pre", "code",
        "a", "img", "table", "thead", "tbody", "tr", "th", "td",
        "div", "span", "hr", "small", "figure", "figcaption", "details", "summary", "mark"
    };

    private static readonly HashSet<string> DangerousTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "iframe", "object", "embed", "form", "input", "button", "textarea",
        "select", "option", "svg", "math", "link", "meta", "base", "video", "audio", "source",
        "canvas", "template", "noscript", "frame", "frameset", "applet"
    };

    private static readonly HashSet<string> AllowedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "href", "src", "alt", "title", "target", "rel", "class", "colspan", "rowspan",
        "width", "height", "open", "start", "align", "start"
    };

    private static readonly HashSet<string> UrlAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "href", "src"
    };

    public string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var parser = new HtmlParser();
        var document = parser.ParseDocument(html);
        var body = document.Body;
        if (body is null)
            return string.Empty;

        foreach (var element in body.QuerySelectorAll("*").ToList())
        {
            if (element.Parent is null)
                continue;

            var tag = element.LocalName;

            if (DangerousTags.Contains(tag))
            {
                element.Remove();
                continue;
            }

            if (!AllowedTags.Contains(tag))
            {
                Unwrap(element);
                continue;
            }

            foreach (var attribute in element.Attributes.ToList())
            {
                var name = attribute.Name;
                if (!AllowedAttributes.Contains(name))
                {
                    element.RemoveAttribute(name);
                    continue;
                }

                if (UrlAttributes.Contains(name) && !IsSafeUrl(attribute.Value))
                    element.RemoveAttribute(name);
            }

            if (tag == "a" && string.Equals(element.GetAttribute("target"), "_blank", StringComparison.OrdinalIgnoreCase))
                element.SetAttribute("rel", "noopener noreferrer");
        }

        return body.InnerHtml;
    }

    public MarkupString ToSafeMarkup(string? html) => new(Sanitize(html));

    private static void Unwrap(IElement element)
    {
        var parent = element.Parent;
        if (parent is null)
        {
            element.Remove();
            return;
        }

        foreach (var child in element.ChildNodes.ToList())
            parent.InsertBefore(child, element);

        element.Remove();
    }

    internal static bool IsSafeUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        // Decode HTML entities and strip control characters/whitespace before checking the scheme.
        var decoded = System.Net.WebUtility.HtmlDecode(value);
        var cleaned = Regex.Replace(decoded, @"[\s\u0000-\u001F\u200B-\u200D\uFEFF]+", string.Empty).ToLowerInvariant();

        if (cleaned.StartsWith("javascript:", StringComparison.Ordinal)
            || cleaned.StartsWith("vbscript:", StringComparison.Ordinal)
            || cleaned.StartsWith("data:", StringComparison.Ordinal)
            || cleaned.StartsWith("blob:", StringComparison.Ordinal))
        {
            return false;
        }

        // Anchor and relative URLs are fine; protocol-relative //host is fine.
        return true;
    }
}
