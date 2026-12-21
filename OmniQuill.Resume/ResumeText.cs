using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace OmniQuill.Resume;

/// <summary>A single text line extracted from rich text (used by the editor and PDF renderer).</summary>
public sealed record ResumeTextLine(string Text, bool Bullet, int OrderNumber);

/// <summary>Represents a plain text string or a list of lines coming from JSON input.</summary>
public sealed class TextOrList
{
    public bool IsList { get; init; }
    public string? RawText { get; init; }
    public List<string> Items { get; init; } = new();

    public bool IsEmpty => IsList ? Items.Count == 0 : string.IsNullOrWhiteSpace(RawText);

    public static TextOrList FromText(string? text) => new() { IsList = false, RawText = text ?? "" };

    public static TextOrList FromList(IEnumerable<string?> items) =>
        new() { IsList = true, Items = items.Where(i => i != null).Select(i => i!.Trim()).Where(i => i.Length > 0).ToList() };

    public static TextOrList FromAny(string? value) => FromText(value);

    public static TextOrList FromLines(IEnumerable<string> lines) => FromList(lines);
}

/// <summary>Rich-text, link, date and markdown helpers shared by the renderers and MCP tools.</summary>
public static partial class ResumeText
{
    private static readonly HashSet<string> ForbiddenTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "iframe", "object", "embed", "form", "input", "button", "textarea",
        "select", "link", "meta", "base", "svg", "math", "noscript", "template",
    };

    public static string Text(string? value) => value?.Trim() ?? "";

    public static IEnumerable<string> SplitLines(string? value)
    {
        if (string.IsNullOrEmpty(value)) yield break;
        foreach (var raw in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length > 0) yield return line;
        }
    }

    public static bool LooksLikeHtml(string? value) =>
        !string.IsNullOrWhiteSpace(value) && HtmlTagRegex().IsMatch(value);

    public static string EscapeHtml(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }

    // ---------------------------------------------------------------------
    // HTML construction helpers (ported from magic-resume-mcp)
    // ---------------------------------------------------------------------

    public static string ToBulletHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        if (LooksLikeHtml(raw)) return raw;
        var lines = raw.Split('\n', '\r').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0) return "";
        if (lines.Count > 1)
            return "<ul>" + string.Concat(lines.Select(l => $"<li>{EscapeHtml(l)}</li>")) + "</ul>";
        return $"<p>{EscapeHtml(raw)}</p>";
    }

    public static string ToBulletHtml(IEnumerable<string?> items)
    {
        var list = items.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => EscapeHtml(i!.Trim())).ToList();
        return list.Count == 0 ? "" : "<ul>" + string.Concat(list.Select(i => $"<li>{i}</li>")) + "</ul>";
    }

    public static string ToBulletHtml(TextOrList? value)
    {
        if (value == null) return "";
        if (value.IsList) return ToBulletHtml(value.Items);
        return ToBulletHtml(value.RawText);
    }

    public static string ToParagraphHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        if (LooksLikeHtml(raw)) return raw;
        return string.Concat(raw
            .Split(new[] { "\n\n", "\r\n\r\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => $"<p>{EscapeHtml(p).Replace("\r\n", "\n").Replace("\n", "<br/>")}</p>"));
    }

    public static string ToParagraphHtml(IEnumerable<string?> items)
    {
        var list = items.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => EscapeHtml(i!.Trim())).ToList();
        return list.Count == 0 ? "" : "<ul>" + string.Concat(list.Select(i => $"<li>{i}</li>")) + "</ul>";
    }

    public static string ToParagraphHtml(TextOrList? value)
    {
        if (value == null) return "";
        if (value.IsList) return ToParagraphHtml(value.Items);
        return ToParagraphHtml(value.RawText);
    }

    public static string ToSkillHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        if (LooksLikeHtml(raw)) return raw;
        return $"<div class=\"skill-content\">{ToParagraphHtml(raw)}</div>";
    }

    public static string ToSkillHtml(IEnumerable<string?> items)
    {
        var inner = ToBulletHtml(items);
        return inner.Length == 0 ? "" : $"<div class=\"skill-content\">{inner}</div>";
    }

    public static string ToSkillHtml(TextOrList? value)
    {
        if (value == null) return "";
        if (value.IsList) return ToSkillHtml(value.Items);
        return ToSkillHtml(value.RawText);
    }

    /// <summary>Converts editor lines back into bullet HTML (&lt;ul&gt;&lt;li&gt;…).</summary>
    public static string LinesToBulletHtml(string? multilineText)
    {
        var lines = SplitLines(multilineText).ToList();
        return lines.Count == 0 ? "" : ToBulletHtml(lines.Select(l => (string?)l));
    }

    /// <summary>Converts editor lines back into skill HTML (&lt;div class="skill-content"&gt;…).</summary>
    public static string LinesToSkillHtml(string? multilineText)
    {
        var lines = SplitLines(multilineText).ToList();
        return lines.Count == 0 ? "" : ToSkillHtml(lines.Select(l => (string?)l));
    }

    // ---------------------------------------------------------------------
    // HTML sanitising / rendering for export
    // ---------------------------------------------------------------------

    public static string SanitizeHtmlFragment(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        CleanNodes(doc.DocumentNode);
        return doc.DocumentNode.InnerHtml;
    }

    private static void CleanNodes(HtmlNode node)
    {
        for (int i = node.ChildNodes.Count - 1; i >= 0; i--)
        {
            var child = node.ChildNodes[i];
            if (child.NodeType != HtmlNodeType.Element) continue;
            var name = child.Name.ToLowerInvariant();
            if (ForbiddenTags.Contains(name))
            {
                child.Remove();
                continue;
            }
            foreach (var attr in child.Attributes.ToList())
            {
                var attrName = attr.Name.ToLowerInvariant();
                var attrValue = (attr.Value ?? "").Trim();
                var remove = attrName.StartsWith("on", StringComparison.Ordinal) ||
                             attrName is "srcdoc" or "id" or "name";
                if (!remove && (attrName == "href" || attrName == "src" || attrName == "xlink:href"))
                    remove = IsUnsafeUrl(attrValue);
                if (!remove && attrName == "style" && UnsafeStyleRegex().IsMatch(attrValue))
                    remove = true;
                if (remove) child.Attributes.Remove(attr.Name);
            }
            CleanNodes(child);
        }
    }

    private static bool IsUnsafeUrl(string value)
    {
        var url = value.Trim().ToLowerInvariant();
        if (url.StartsWith("javascript:", StringComparison.Ordinal) ||
            url.StartsWith("vbscript:", StringComparison.Ordinal) ||
            url.StartsWith("data:text/html", StringComparison.Ordinal) ||
            url.StartsWith("data:image/svg", StringComparison.Ordinal))
            return true;
        return false;
    }

    /// <summary>Renders a bullet-style rich text field as safe HTML for export.</summary>
    public static string RichBulletHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        return LooksLikeHtml(raw) ? SanitizeHtmlFragment(raw) : ToBulletHtml(raw);
    }

    /// <summary>Renders a paragraph-style rich text field as safe HTML for export.</summary>
    public static string RichParagraphHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        return LooksLikeHtml(raw) ? SanitizeHtmlFragment(raw) : ToParagraphHtml(raw);
    }

    /// <summary>Renders a skills rich text field as safe HTML for export.</summary>
    public static string RichSkillHtml(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        return LooksLikeHtml(raw) ? SanitizeHtmlFragment(raw) : ToSkillHtml(raw);
    }

    // ---------------------------------------------------------------------
    // HTML → text / markdown
    // ---------------------------------------------------------------------

    public static string HtmlToPlainText(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        if (!LooksLikeHtml(raw)) return raw;
        var doc = new HtmlDocument();
        doc.LoadHtml(raw);
        var sb = new StringBuilder();
        ExtractPlain(doc.DocumentNode, sb);
        return Regex.Replace(sb.ToString(), @"[ \t]+\n", "\n").Trim();
    }

    private static void ExtractPlain(HtmlNode node, StringBuilder sb)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == HtmlNodeType.Text)
            {
                sb.Append(WebUtility.HtmlDecode(child.InnerText));
            }
            else if (child.NodeType == HtmlNodeType.Element)
            {
                var name = child.Name.ToLowerInvariant();
                if (name == "br") { sb.Append('\n'); continue; }
                if (name is "p" or "div" or "li" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "tr")
                {
                    if (sb.Length > 0 && sb[^1] != '\n') sb.Append('\n');
                    ExtractPlain(child, sb);
                    if (name == "li" && sb.Length > 0 && sb[^1] != '\n') sb.Append('\n');
                    continue;
                }
                ExtractPlain(child, sb);
            }
        }
    }

    /// <summary>Converts stored rich-text HTML into Markdown (list items, bold, italic, links).</summary>
    public static string HtmlToMarkdown(string? value)
    {
        var raw = Text(value);
        if (raw.Length == 0) return "";
        if (!LooksLikeHtml(raw)) return NormalizeMarkdownText(raw);
        var doc = new HtmlDocument();
        doc.LoadHtml(raw);
        var blocks = new List<string>();
        CollectMarkdownBlocks(doc.DocumentNode, blocks);
        return NormalizeMarkdownBlocks(string.Join("\n\n", blocks.Where(b => !string.IsNullOrWhiteSpace(b))));
    }

    private static bool HasBlockChildren(HtmlNode node)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == HtmlNodeType.Element &&
                child.Name.ToLowerInvariant() is "ul" or "ol" or "p" or "div" or "section" or "article" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "blockquote" or "hr")
                return true;
        }
        return false;
    }

    private static void CollectMarkdownBlocks(HtmlNode node, List<string> blocks)
    {
        var inlineBuffer = new StringBuilder();
        void FlushInline()
        {
            var t = Regex.Replace(inlineBuffer.ToString(), @"\s+", " ").Trim();
            if (t.Length > 0) blocks.Add(t);
            inlineBuffer.Clear();
        }

        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == HtmlNodeType.Text)
            {
                var t = WebUtility.HtmlDecode(child.InnerText);
                if (!string.IsNullOrWhiteSpace(t)) inlineBuffer.Append(t);
                continue;
            }
            if (child.NodeType != HtmlNodeType.Element) continue;
            var name = child.Name.ToLowerInvariant();
            switch (name)
            {
                case "ul":
                case "ol":
                    FlushInline();
                    {
                        var list = RenderMarkdownList(child, name == "ol");
                        if (!string.IsNullOrWhiteSpace(list)) blocks.Add(list);
                    }
                    break;
                case "p":
                case "div":
                case "section":
                case "article":
                    FlushInline();
                    if (HasBlockChildren(child)) CollectMarkdownBlocks(child, blocks);
                    else
                    {
                        var para = CollapseInline(RenderInlineMarkdown(child));
                        if (para.Length > 0) blocks.Add(para);
                    }
                    break;
                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                    FlushInline();
                    {
                        var heading = CollapseInline(RenderInlineMarkdown(child));
                        if (heading.Length > 0) blocks.Add("### " + heading);
                    }
                    break;
                case "blockquote":
                    FlushInline();
                    {
                        var quote = CollapseInline(RenderInlineMarkdown(child));
                        if (quote.Length > 0) blocks.Add("> " + quote.Replace("\n", "\n> "));
                    }
                    break;
                case "hr":
                    FlushInline();
                    blocks.Add("---");
                    break;
                case "br":
                    inlineBuffer.Append('\n');
                    break;
                case "table":
                    FlushInline();
                    {
                        var rows = new List<string>();
                        var trNodes = child.SelectNodes(".//tr");
                        if (trNodes != null)
                        {
                            foreach (var tr in trNodes)
                            {
                                var cellNodes = tr.SelectNodes("./td|./th");
                                if (cellNodes == null) continue;
                                var cells = cellNodes.Select(c => CollapseInline(RenderInlineMarkdown(c))).Where(t => t.Length > 0).ToList();
                                if (cells.Count > 0) rows.Add(string.Join(" | ", cells));
                            }
                        }
                        if (rows.Count > 0) blocks.Add(string.Join("\n", rows));
                    }
                    break;
                default:
                    inlineBuffer.Append(RenderInlineMarkdownNode(child));
                    break;
            }
        }
        FlushInline();
    }

    private static string RenderMarkdownList(HtmlNode listNode, bool ordered)
    {
        var lines = new List<string>();
        int index = 1;
        foreach (var li in listNode.ChildNodes.Where(n => n.NodeType == HtmlNodeType.Element && n.Name.Equals("li", StringComparison.OrdinalIgnoreCase)))
        {
            var sb = new StringBuilder();
            var nested = new List<HtmlNode>();
            foreach (var c in li.ChildNodes)
            {
                if (c.NodeType == HtmlNodeType.Element)
                {
                    var cname = c.Name.ToLowerInvariant();
                    if (cname == "ul" || cname == "ol") { nested.Add(c); continue; }
                    if (cname == "p" || cname == "div")
                    {
                        var part = CollapseInline(RenderInlineMarkdown(c));
                        if (part.Length > 0)
                        {
                            if (sb.Length > 0) sb.Append(' ');
                            sb.Append(part);
                        }
                        continue;
                    }
                    if (cname == "br") { sb.Append(' '); continue; }
                    sb.Append(RenderInlineMarkdownNode(c));
                }
                else if (c.NodeType == HtmlNodeType.Text)
                {
                    var t = Regex.Replace(WebUtility.HtmlDecode(c.InnerText), @"\s+", " ");
                    sb.Append(t);
                }
            }
            var itemText = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            var prefix = ordered ? $"{index}. " : "- ";
            lines.Add(prefix + itemText);
            foreach (var n in nested)
            {
                var nestedLines = RenderMarkdownList(n, n.Name.Equals("ol", StringComparison.OrdinalIgnoreCase));
                foreach (var sub in nestedLines.Split('\n'))
                {
                    if (!string.IsNullOrWhiteSpace(sub)) lines.Add("  " + sub);
                }
            }
            index++;
        }
        return string.Join("\n", lines);
    }

    private static string CollapseInline(string value)
    {
        var lines = value.Replace("\r\n", "\n").Split('\n').Select(l => Regex.Replace(l, @"[ \t]+", " ").Trim());
        return string.Join("\n", lines).Trim();
    }

    private static string RenderInlineMarkdown(HtmlNode node)
    {
        var sb = new StringBuilder();
        foreach (var child in node.ChildNodes)
            AppendInlineMarkdown(child, sb);
        return sb.ToString();
    }

    private static string RenderInlineMarkdownNode(HtmlNode node)
    {
        var sb = new StringBuilder();
        AppendInlineMarkdown(node, sb);
        return sb.ToString();
    }

    private static void AppendInlineMarkdown(HtmlNode node, StringBuilder sb)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            var decoded = WebUtility.HtmlDecode(node.InnerText);
            sb.Append(Regex.Replace(decoded, @"\s+", " "));
            return;
        }
        if (node.NodeType != HtmlNodeType.Element) return;
        var name = node.Name.ToLowerInvariant();
        switch (name)
        {
            case "br":
                sb.Append('\n');
                return;
            case "strong":
            case "b":
                {
                    var inner = RenderInlineMarkdown(node).Trim();
                    if (inner.Length > 0) sb.Append("**").Append(inner).Append("**");
                }
                return;
            case "em":
            case "i":
                {
                    var inner = RenderInlineMarkdown(node).Trim();
                    if (inner.Length > 0) sb.Append('*').Append(inner).Append('*');
                }
                return;
            case "code":
                {
                    var inner = WebUtility.HtmlDecode(node.InnerText).Trim();
                    if (inner.Length > 0) sb.Append('`').Append(inner).Append('`');
                }
                return;
            case "a":
                {
                    var inner = RenderInlineMarkdown(node).Trim();
                    var href = node.GetAttributeValue("href", "").Trim();
                    if (inner.Length == 0) inner = href;
                    if (inner.Length == 0) return;
                    if (href.Length > 0 && !href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
                        sb.Append('[').Append(inner).Append("](").Append(href).Append(')');
                    else
                        sb.Append(inner);
                }
                return;
            case "img":
                return;
            default:
                foreach (var child in node.ChildNodes) AppendInlineMarkdown(child, sb);
                return;
        }
    }

    private static string NormalizeMarkdownText(string content) =>
        content.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    private static string NormalizeMarkdownBlocks(string content)
    {
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n').Select(l => l.TrimEnd()).ToList();
        normalized = string.Join("\n", lines);
        normalized = Regex.Replace(normalized, @"\n{3,}", "\n\n");
        return normalized.Trim();
    }

    /// <summary>Extracts editable plain text lines from stored rich text.</summary>
    public static List<ResumeTextLine> ExtractLines(string? value)
    {
        var result = new List<ResumeTextLine>();
        var markdown = HtmlToMarkdown(value);
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal) ||
                line.StartsWith("• ", StringComparison.Ordinal) || line.StartsWith("· ", StringComparison.Ordinal))
            {
                var text = CleanInlineMarkers(line[2..].Trim());
                if (text.Length > 0) result.Add(new ResumeTextLine(text, true, 0));
                continue;
            }
            var ordered = OrderedLineRegex().Match(line);
            if (ordered.Success)
            {
                var text = CleanInlineMarkers(ordered.Groups[2].Value.Trim());
                if (text.Length > 0 && int.TryParse(ordered.Groups[1].Value, out var num))
                    result.Add(new ResumeTextLine(text, false, num));
                continue;
            }
            result.Add(new ResumeTextLine(CleanInlineMarkers(line), false, 0));
        }
        return result;
    }

    private static string CleanInlineMarkers(string text)
    {
        var value = Regex.Replace(text, @"\*\*(.+?)\*\*", "$1");
        value = Regex.Replace(value, @"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", "$1");
        value = Regex.Replace(value, @"`(.+?)`", "$1");
        value = Regex.Replace(value, @"\[([^\]]+)\]\(([^)\s]+)\)", m =>
        {
            var label = m.Groups[1].Value;
            var href = m.Groups[2].Value;
            return label == href || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? label : $"{label} ({href})";
        });
        return value.Trim();
    }

    /// <summary>Returns plain lines suitable for editing in the desktop form.</summary>
    public static List<string> HtmlToPlainLines(string? value) =>
        ExtractLines(value).Select(l => l.Text).ToList();

    public static string LinesToPlainText(string? value) =>
        string.Join("\n", HtmlToPlainLines(value));

    // ---------------------------------------------------------------------
    // Links
    // ---------------------------------------------------------------------

    public static string? GetProjectLinkHref(string? link)
    {
        var value = link?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (SafeProtocolRegex().IsMatch(value)) return value;
        if (AbsoluteProtocolRegex().IsMatch(value)) return null;
        return "https://" + value;
    }

    public static string GetProjectLinkLabel(string? link, string? linkLabel, bool preferFullUrl = false)
    {
        var customLabel = linkLabel?.Trim();
        if (!string.IsNullOrEmpty(customLabel)) return customLabel;
        var originalLink = link?.Trim();
        if (string.IsNullOrEmpty(originalLink)) return "";
        if (preferFullUrl) return originalLink;
        var href = GetProjectLinkHref(originalLink);
        if (href == null) return originalLink;
        if (Uri.TryCreate(href, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            return Regex.Replace(uri.Host, "^www\\.", "", RegexOptions.IgnoreCase);
        return originalLink;
    }

    public static string? GetPublicationLink(string? value)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length == 0) return null;
        var doi = Regex.Replace(trimmed, @"^doi:\s*", "", RegexOptions.IgnoreCase);
        if (doi.Length == 0 || Regex.IsMatch(doi, @"[\s\u0000-\u001f\u007f]")) return null;
        string candidate;
        if (Regex.IsMatch(doi, @"^10\.\d{4,9}/.+", RegexOptions.IgnoreCase))
            candidate = "https://doi.org/" + doi;
        else if (Regex.IsMatch(trimmed, @"^[a-z][a-z\d+.-]*:", RegexOptions.IgnoreCase))
            candidate = trimmed;
        else
            candidate = "https://" + trimmed;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)) return null;
        return uri.AbsoluteUri;
    }

    public static string? GetCustomFieldHref(string? value, bool? displayLabel)
    {
        if (displayLabel != true) return null;
        return GetProjectLinkHref(value);
    }

    public static string GetCustomFieldDisplayText(string? label, string? value, bool? displayLabel)
    {
        var l = Text(label);
        var v = Text(value);
        if (displayLabel == true) return l.Length > 0 ? l : v;
        return v;
    }

    public static bool ShouldShowCustomFieldLabelPrefix(string? label, bool? displayLabel) =>
        displayLabel != true && Text(label).Length > 0;

    // ---------------------------------------------------------------------
    // Publications helpers
    // ---------------------------------------------------------------------

    public static string GetPublicationStatusLabel(string? status, string? locale)
    {
        var zh = string.IsNullOrEmpty(locale) || !locale.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        var key = (status ?? "").Trim().ToLowerInvariant();
        return key switch
        {
            "published" => zh ? "已发表" : "Published",
            "accepted" => zh ? "已录用" : "Accepted",
            "preprint" => zh ? "预印本" : "Preprint",
            "submitted" => zh ? "在投" : "Submitted",
            _ => "",
        };
    }

    public static string CleanAuthorName(string? name) =>
        Regex.Replace(name ?? "", @"[\s*†‡#]+$", "").Trim();

    public static List<string> SplitAuthors(string? authors)
    {
        if (string.IsNullOrWhiteSpace(authors)) return new List<string>();
        if (Regex.IsMatch(authors, @"[;；\n]"))
            return authors.Split(new[] { ';', '；', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (Regex.IsMatch(authors, @"[，、]"))
            return authors.Split(new[] { '，', '、' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (authors.Contains(','))
            return authors.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        return new List<string> { authors.Trim() };
    }

    public static string GetAuthorDelimiter(string? authors)
    {
        var a = authors ?? "";
        if (a.Contains('、')) return "、";
        if (a.Contains('，')) return "，";
        if (a.Contains('；')) return "；";
        return "; ";
    }

    public static List<(string Name, bool Highlighted)> GetPublicationAuthors(string? authors, string? highlightedAuthor)
    {
        var highlight = CleanAuthorName(highlightedAuthor).ToLowerInvariant();
        return SplitAuthors(authors).Select(name => (name, highlight.Length > 0 && CleanAuthorName(name).ToLowerInvariant() == highlight)).ToList();
    }

    public static bool HasPublicationContent(Models.PublicationItem item) =>
        new[] { item.Title, item.Authors, item.Venue, item.Date, item.Link, item.Description }.Any(v => !string.IsNullOrWhiteSpace(v));

    // ---------------------------------------------------------------------
    // Dates (ported from magic-resume lib/utils.ts)
    // ---------------------------------------------------------------------

    private static readonly string[] DateFormats = { "YYYY/MM", "YYYY.MM", "YYYY-MM", "MM/YYYY", "short-month" };

    public static string? NormalizeDateFormat(string? value) =>
        value != null && DateFormats.Contains(value) ? value : null;

    private static DateTime? ParseToDate(string value)
    {
        Match m;
        if ((m = Regex.Match(value, @"^(\d{4})-(\d{2})$")).Success ||
            (m = Regex.Match(value, @"^(\d{4})-(\d{2})-\d{2}$")).Success ||
            (m = Regex.Match(value, @"^(\d{4})\.(\d{2})$")).Success ||
            (m = Regex.Match(value, @"^(\d{4})/(\d{2})$")).Success)
        {
            if (int.TryParse(m.Groups[1].Value, out var y) && int.TryParse(m.Groups[2].Value, out var mo) && mo >= 1 && mo <= 12)
                return new DateTime(y, mo, 1);
        }
        return null;
    }

    private static string GetRangeSeparator(string? dateFormat) =>
        dateFormat == "YYYY-MM" ? " – " : " - ";

    private static string FormatWithPreset(DateTime date, string original, string locale, string preset)
    {
        var year = date.Year;
        var month = date.Month.ToString("00", CultureInfo.InvariantCulture);
        return preset switch
        {
            "YYYY/MM" => $"{year}/{month}",
            "YYYY.MM" => $"{year}.{month}",
            "YYYY-MM" => $"{year}-{month}",
            "MM/YYYY" => $"{month}/{year}",
            "short-month" => locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? $"{year}年{month}月"
                : date.ToString("MMM yyyy", CultureInfo.InvariantCulture),
            _ => original,
        };
    }

    public static string FormatDateString(string? dateStr, string? locale = "zh", string? dateFormat = null)
    {
        if (string.IsNullOrEmpty(dateStr)) return "";
        if (dateStr.Contains(" - "))
        {
            var parts = dateStr.Split(" - ", 2);
            return FormatDateRange(parts[0], parts.Length > 1 ? parts[1] : "", locale, dateFormat);
        }
        var date = ParseToDate(dateStr);
        if (date == null) return dateStr;
        var preset = NormalizeDateFormat(dateFormat);
        if (preset != null) return FormatWithPreset(date.Value, dateStr, locale ?? "zh", preset);
        if (string.IsNullOrEmpty(locale) || locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return $"{date.Value.Year}/{date.Value.Month:00}";
        return $"{date.Value.Month:00}/{date.Value.Year}";
    }

    public static string FormatDateRange(string? startDate, string? endDate, string? locale = "zh", string? dateFormat = null)
    {
        var start = FormatDateString(startDate, locale, dateFormat).Trim();
        var end = FormatDateString(endDate, locale, dateFormat).Trim();
        return string.Join(GetRangeSeparator(NormalizeDateFormat(dateFormat)), new[] { start, end }.Where(s => s.Length > 0));
    }

    public static string NormalizeDateRangeText(string? value) =>
        string.Join(" - ", Regex.Split(Text(value), @"\s+-\s*").Select(p => p.Trim()).Where(p => p.Length > 0));

    [GeneratedRegex(@"^\s*<", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"^(\d+)[.)]\s+(.*)$", RegexOptions.Compiled)]
    private static partial Regex OrderedLineRegex();

    [GeneratedRegex(@"^[a-z][a-z\d+\-.]*:", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AbsoluteProtocolRegex();

    [GeneratedRegex(@"^https?:", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SafeProtocolRegex();

    [GeneratedRegex(@"url\s*\(|expression\s*\(|javascript:", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UnsafeStyleRegex();
}
