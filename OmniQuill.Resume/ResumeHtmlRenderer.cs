using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>
/// Renders a structured resume to a standalone, print-ready HTML document with one
/// of the nine templates from Magic Resume (approximated with CSS layouts).
/// </summary>
public static class ResumeHtmlRenderer
{
    private sealed class RenderContext
    {
        public required ResumeDocument Resume { get; init; }
        public required GlobalSettings Settings { get; init; }
        public required ResumeTemplateInfo Template { get; init; }
        public required string Locale { get; init; }
        public bool Sidebar { get; init; }
    }

    public static string RenderDocument(ResumeDocument resume, string? locale = null)
    {
        ResumeOperations.NormalizeDocument(resume);
        var lang = ResumeOperations.NormalizeLanguage(locale ?? ResumeOperations.DetectLanguage(resume));
        var template = ResumeTemplates.Resolve(resume.TemplateId);
        var settings = resume.GlobalSettings;
        var theme = SafeCssColor(settings.ThemeColor, template.Primary);
        var secondary = SafeCssColor(template.Secondary, "#4b5563");
        var background = SafeCssColor(template.Background, "#ffffff");
        var textColor = SafeCssColor(template.TextColor, "#212529");

        var enabled = (resume.MenuSections ?? new List<MenuSection>())
            .Where(s => s.Enabled)
            .OrderBy(s => s.Order)
            .ToList();
        if (enabled.Count == 0)
        {
            enabled = ResumeOperations.SectionOrder
                .Select((id, i) => new MenuSection { Id = id, Title = ResumeOperations.LocalSectionTitle(id, lang), Enabled = true, Order = i })
                .Prepend(new MenuSection { Id = "basic", Title = ResumeOperations.LocalSectionTitle("basic", lang), Enabled = true, Order = 0 })
                .Select((s, i) => { s.Order = i; return s; }).ToList();
        }

        var ctx = new RenderContext { Resume = resume, Settings = settings, Template = template, Locale = lang };
        var sidebarCtx = new RenderContext { Resume = resume, Settings = settings, Template = template, Locale = lang, Sidebar = true };

        string RenderSection(MenuSection section, RenderContext c)
        {
            var title = string.IsNullOrWhiteSpace(section.Title) ? section.Id : section.Title;
            return section.Id switch
            {
                "basic" => RenderBasic(resume, c),
                "skills" => WrapSection(section.Id, title, ResumeText.RichSkillHtml(resume.SkillContent), c),
                "selfEvaluation" => WrapSection(section.Id, title, ResumeText.RichParagraphHtml(resume.SelfEvaluationContent), c),
                "experience" => WrapSection(section.Id, title, RenderExperience(resume, c), c),
                "projects" => WrapSection(section.Id, title, RenderProjects(resume, c), c),
                "education" => WrapSection(section.Id, title, RenderEducation(resume, c), c),
                "publications" => WrapSection(section.Id, title, RenderPublications(resume, c), c),
                "certificates" => WrapSection(section.Id, title, RenderCertificates(resume), c),
                _ => WrapSection(section.Id, title,
                    resume.CustomData != null && resume.CustomData.TryGetValue(section.Id, out var items)
                        ? RenderCustom(items, c)
                        : "", c),
            };
        }

        var body = new StringBuilder();
        if (template.Id == "modern")
        {
            var sideSections = enabled.Where(s => s.Id == "basic" || s.Id == "education").ToList();
            var mainSections = enabled.Where(s => s.Id != "basic" && s.Id != "education").ToList();
            body.Append("<div class=\"modern-shell\"><aside class=\"modern-side\">");
            foreach (var section in sideSections)
                body.Append(section.Id == "basic" ? RenderBasic(resume, sidebarCtx) : RenderSection(section, sidebarCtx));
            body.Append("</aside><main class=\"modern-main\">");
            foreach (var section in mainSections) body.Append(RenderSection(section, ctx));
            body.Append("</main></div>");
        }
        else if (template.Id == "creative")
        {
            var basic = enabled.FirstOrDefault(s => s.Id == "basic");
            var others = enabled.Where(s => s.Id != "basic").ToList();
            if (basic != null) body.Append("<div class=\"creative-header\">").Append(RenderBasic(resume, ctx)).Append("</div>");
            body.Append("<div class=\"creative-body\">");
            foreach (var section in others) body.Append(RenderSection(section, ctx));
            body.Append("</div>");
        }
        else
        {
            foreach (var section in enabled) body.Append(RenderSection(section, ctx));
        }

        var css = BuildCss(template, settings, theme, secondary, background, textColor);
        var title = ResumeText.Text(resume.Title).Length > 0 ? ResumeText.Text(resume.Title) : (ResumeOperations.IsEnglish(lang) ? "Resume" : "简历");
        var htmlLang = ResumeOperations.IsEnglish(lang) ? "en" : "zh-CN";
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html>\n<html lang=\"").Append(htmlLang).Append("\">\n<head>\n<meta charset=\"utf-8\"/>\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"/>\n")
            .Append("<title>").Append(ResumeText.EscapeHtml(title)).Append("</title>\n")
            .Append("<style>\n").Append(css).Append("\n</style>\n</head>\n<body class=\"tpl-").Append(template.Id).Append("\">\n")
            .Append("<main class=\"resume-page\">\n").Append(body).Append("\n</main>\n</body>\n</html>");
        return sb.ToString();
    }

    private static string WrapSection(string id, string title, string innerHtml, RenderContext ctx)
    {
        if (string.IsNullOrWhiteSpace(innerHtml)) return "";
        var sb = new StringBuilder();
        sb.Append("<section class=\"resume-section section-").Append(id).Append("\" data-section=\"").Append(id).Append("\">");
        if (!string.IsNullOrWhiteSpace(title))
            sb.Append("<h2 class=\"section-title\">").Append(ResumeText.EscapeHtml(title)).Append("</h2>");
        sb.Append(innerHtml).Append("</section>\n");
        return sb.ToString();
    }

    private static string FormatDate(string? value, RenderContext ctx)
    {
        var raw = ResumeText.Text(value);
        if (raw.Length == 0) return "";
        return ResumeText.FormatDateString(raw, ctx.Locale, ctx.Settings.DateFormat);
    }

    private static string BuildSvgIcon(string? icon)
    {
        var key = (icon ?? "").Trim().ToLowerInvariant();
        var body = key switch
        {
            "mail" => "<rect x=\"1.5\" y=\"3.5\" width=\"13\" height=\"9\" rx=\"1.5\"/><path d=\"M2 4.8l6 4.2 6-4.2\"/>",
            "phone" => "<rect x=\"4.3\" y=\"1\" width=\"7.4\" height=\"14\" rx=\"1.8\"/><path d=\"M6.6 12.4h2.8M6.4 4h3.2\"/>",
            "calendarrange" or "calendar" => "<rect x=\"1.5\" y=\"3\" width=\"13\" height=\"11.5\" rx=\"1.5\"/><path d=\"M1.5 6.5h13M5 1.5v3M11 1.5v3\"/>",
            "briefcase" => "<rect x=\"1.5\" y=\"5\" width=\"13\" height=\"9\" rx=\"1.5\"/><path d=\"M5.5 5V3.2h5V5M1.5 8.5h13\"/>",
            "mappin" or "location" => "<path d=\"M8 14.5s4.3-4.7 4.3-7.7a4.3 4.3 0 1 0-8.6 0C3.7 9.8 8 14.5 8 14.5z\"/><circle cx=\"8\" cy=\"6.8\" r=\"1.6\"/>",
            "globe" => "<circle cx=\"8\" cy=\"8\" r=\"6.2\"/><ellipse cx=\"8\" cy=\"8\" rx=\"2.8\" ry=\"6.2\"/><path d=\"M1.8 8h12.4\"/>",
            "github" => "<circle cx=\"8\" cy=\"8\" r=\"6.2\"/><circle cx=\"8\" cy=\"7.2\" r=\"1.8\" fill=\"currentColor\" stroke=\"none\"/>",
            "link" => "<path d=\"M3 13l4-4M8.5 9.5l1-1M10 8l3.5-3.5\"/>",
            "user" => "<circle cx=\"8\" cy=\"5\" r=\"2.5\"/><path d=\"M3 14c0-3 2.2-4.5 5-4.5s5 1.5 5 4.5\"/>",
            _ => "<circle cx=\"8\" cy=\"8\" r=\"2\" fill=\"currentColor\" stroke=\"none\"/>",
        };
        return $"<svg class=\"icon-svg\" viewBox=\"0 0 16 16\" width=\"14\" height=\"14\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.35\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">{body}</svg>";
    }

    private static bool IsSafeImageSrc(string? src)
    {
        var value = src?.Trim() ?? "";
        if (value.Length == 0) return false;
        if (Regex.IsMatch(value, @"^https?://", RegexOptions.IgnoreCase)) return true;
        if (Regex.IsMatch(value, @"^data:image/(png|jpe?g|gif|webp);base64,", RegexOptions.IgnoreCase)) return true;
        return false;
    }

    private static string SafeCssColor(string? value, string fallback)
    {
        var v = value?.Trim() ?? "";
        if (Regex.IsMatch(v, @"^#[0-9a-fA-F]{3,8}$")) return v;
        if (Regex.IsMatch(v, @"^rgba?\(\s*[\d.\s,%]+\)$")) return v;
        if (Regex.IsMatch(v, @"^hsla?\(\s*[\d.\s,%deg]+\)$")) return v;
        return fallback;
    }

    private static string SoftColor(string theme)
    {
        var hex = theme.TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));
        if (hex.Length >= 6 && int.TryParse(hex[..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            var r = (rgb >> 16) & 0xFF;
            var g = (rgb >> 8) & 0xFF;
            var b = rgb & 0xFF;
            return $"rgba({r},{g},{b},0.1)";
        }
        return "rgba(0,0,0,0.06)";
    }

    private static (int R, int G, int B)? ParseRgb(string? color)
    {
        var hex = (color ?? "").Trim().TrimStart('#');
        if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));
        if (hex.Length >= 6 && int.TryParse(hex[..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            return ((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        return null;
    }

    private static double Luminance((int R, int G, int B) c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    private static string ToHex((int R, int G, int B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    private static (int R, int G, int B) Mix((int R, int G, int B) fg, (int R, int G, int B) bg, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return ((int)Math.Round(fg.R * amount + bg.R * (1 - amount)),
                (int)Math.Round(fg.G * amount + bg.G * (1 - amount)),
                (int)Math.Round(fg.B * amount + bg.B * (1 - amount)));
    }

    /// <summary>Theme colour that stays readable as heading/accent text on white.</summary>
    private static string AccentColor(string theme, string textColor)
    {
        if (ParseRgb(theme) is not { } t || Luminance(t) <= 0.72) return theme;
        var tx = ParseRgb(textColor) ?? (33, 37, 41);
        return ToHex(Mix(t, tx, 0.45));
    }

    /// <summary>Primary text colour on a theme-coloured panel (creative header, modern sidebar).</summary>
    private static string OnThemeColor(string theme, string textColor) =>
        ParseRgb(theme) is { } t && Luminance(t) > 0.68 ? textColor : "#ffffff";

    /// <summary>Muted text colour on a theme-coloured panel.</summary>
    private static string OnThemeSoftColor(string theme, string textColor)
    {
        var bg = ParseRgb(theme) ?? (0, 0, 0);
        var fg = OnThemeColor(theme, textColor) == "#ffffff" ? (255, 255, 255) : (ParseRgb(textColor) ?? (33, 37, 41));
        return ToHex(Mix(fg, bg, 0.82));
    }

    private static string RenderBasic(ResumeDocument resume, RenderContext ctx)
    {
        var basic = resume.Basic;
        var en = ResumeOperations.IsEnglish(ctx.Locale);
        var layout = (basic.Layout ?? "left").Trim().ToLowerInvariant();
        if (layout is not ("left" or "center" or "right")) layout = "left";

        var fieldOrder = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(ctx.Locale);
        var nameField = fieldOrder.FirstOrDefault(f => string.Equals(f.Key, "name", StringComparison.Ordinal));
        var titleField = fieldOrder.FirstOrDefault(f => string.Equals(f.Key, "title", StringComparison.Ordinal));
        var showName = nameField?.Visible != false && !string.IsNullOrWhiteSpace(basic.Name);
        var showTitle = titleField?.Visible != false && !string.IsNullOrWhiteSpace(basic.Title);

        var photoHtml = "";
        if (basic.PhotoConfig.Visible != false && IsSafeImageSrc(basic.Photo))
        {
            var w = Math.Clamp(basic.PhotoConfig.Width, 20, 400);
            var h = Math.Clamp(basic.PhotoConfig.Height, 20, 400);
            var radius = basic.PhotoConfig.BorderRadius switch
            {
                "medium" => "8px",
                "full" => "9999px",
                "custom" => $"{Math.Clamp(basic.PhotoConfig.CustomBorderRadius, 0, 400)}px",
                _ => "0",
            };
            var offsetX = basic.PhotoConfig.OffsetX;
            var offsetY = basic.PhotoConfig.OffsetY;
            var transform = Math.Abs(offsetX) > 0.01 || Math.Abs(offsetY) > 0.01
                ? $"transform:translate({offsetX.ToString("0.##", CultureInfo.InvariantCulture)}px,{offsetY.ToString("0.##", CultureInfo.InvariantCulture)}px);"
                : "";
            photoHtml = $"<div class=\"photo\" style=\"width:{w.ToString("0.##", CultureInfo.InvariantCulture)}px;height:{h.ToString("0.##", CultureInfo.InvariantCulture)}px;border-radius:{radius};{transform}\"><img src=\"{ResumeText.EscapeHtml(basic.Photo.Trim())}\" alt=\"{ResumeText.EscapeHtml(basic.Name)} photo\"/></div>";
        }

        var contacts = new List<string>();
        foreach (var field in fieldOrder)
        {
            var key = field.Key ?? "";
            if (key is "name" or "title") continue;
            if (field.Visible == false) continue;
            var raw = key switch
            {
                "employementStatus" => ResumeText.Text(basic.EmployementStatus),
                "birthDate" => ResumeText.Text(basic.BirthDate),
                "email" => ResumeText.Text(basic.Email),
                "phone" => ResumeText.Text(basic.Phone),
                "location" => ResumeText.Text(basic.Location),
                _ => "",
            };
            if (raw.Length == 0) continue;
            var value = key == "birthDate" ? FormatDate(raw, ctx) : raw;
            if (value.Length == 0) continue;
            var label = ResumeText.Text(field.Label);
            if (label.Length == 0) label = key switch
            {
                "employementStatus" => en ? "Status" : "状态",
                "birthDate" => en ? "Birth Date" : "生日",
                "email" => en ? "Email" : "邮箱",
                "phone" => en ? "Phone" : "电话",
                "location" => en ? "Location" : "所在地",
                _ => key,
            };
            contacts.Add(RenderContactItem(ctx, basic.Icons.TryGetValue(key, out var icon) ? icon : null, label, value, isEmail: key == "email", href: key == "email" ? $"mailto:{value}" : null, underline: key == "email" && basic.EmailUnderline == true, showLabel: true));
        }

        foreach (var field in basic.CustomFields)
        {
            if (!field.Visible) continue;
            var display = ResumeText.GetCustomFieldDisplayText(field.Label, field.Value, field.DisplayLabel);
            if (display.Length == 0) continue;
            var href = ResumeText.GetCustomFieldHref(field.Value, field.DisplayLabel);
            var showLabel = ResumeText.ShouldShowCustomFieldLabelPrefix(field.Label, field.DisplayLabel);
            contacts.Add(RenderContactItem(ctx, field.Icon, ResumeText.Text(field.Label), display, isEmail: false, href: href, underline: href != null, showLabel: showLabel));
        }

        if (!showName && !showTitle && photoHtml.Length == 0 && contacts.Count == 0) return "";

        var sb = new StringBuilder();
        sb.Append("<header class=\"resume-header layout-").Append(layout).Append("\">");
        sb.Append("<div class=\"header-main\">").Append(photoHtml).Append("<div class=\"identity\">");
        if (showName) sb.Append("<h1>").Append(ResumeText.EscapeHtml(basic.Name)).Append("</h1>");
        if (showTitle) sb.Append("<p class=\"headline\">").Append(ResumeText.EscapeHtml(basic.Title)).Append("</p>");
        sb.Append("</div></div>");
        if (contacts.Count > 0)
            sb.Append("<ul class=\"contact-list\">").Append(string.Concat(contacts)).Append("</ul>");
        sb.Append("</header>\n");
        return sb.ToString();
    }

    private static string RenderContactItem(RenderContext ctx, string? icon, string label, string value, bool isEmail, string? href, bool underline, bool showLabel)
    {
        var sb = new StringBuilder("<li>");
        if (ctx.Settings.UseIconMode)
            sb.Append("<span class=\"icon\">").Append(BuildSvgIcon(icon)).Append("</span>");
        else if (showLabel && label.Length > 0)
            sb.Append("<span class=\"contact-label\">").Append(ResumeText.EscapeHtml(label)).Append(":</span>");
        var text = ResumeText.EscapeHtml(value);
        if (!string.IsNullOrWhiteSpace(href))
        {
            var target = isEmail ? "" : " target=\"_blank\" rel=\"noopener noreferrer\"";
            var cls = underline ? " class=\"contact-link underline\"" : " class=\"contact-link\"";
            sb.Append("<a").Append(cls).Append(" href=\"").Append(ResumeText.EscapeHtml(href)).Append('"').Append(target).Append('>').Append(text).Append("</a>");
        }
        else
        {
            sb.Append("<span>").Append(text).Append("</span>");
        }
        sb.Append("</li>");
        return sb.ToString();
    }

    private static string RenderEntryHead(string title, string subtitle, string meta, string extraHtml = "")
    {
        var sb = new StringBuilder("<div class=\"entry-head\"><div class=\"entry-heading\">");
        if (title.Length > 0) sb.Append("<span class=\"entry-title\">").Append(ResumeText.EscapeHtml(title)).Append("</span>");
        if (subtitle.Length > 0) sb.Append("<span class=\"entry-subtitle\">").Append(ResumeText.EscapeHtml(subtitle)).Append("</span>");
        sb.Append(extraHtml);
        sb.Append("</div>");
        if (meta.Length > 0) sb.Append("<span class=\"entry-meta\">").Append(ResumeText.EscapeHtml(meta)).Append("</span>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static string RenderExperience(ResumeDocument resume, RenderContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var item in resume.Experience.Where(e => e.Visible))
        {
            var title = ResumeText.Text(item.Company);
            var subtitle = ResumeText.Text(item.Position);
            var date = FormatDate(item.Date, ctx);
            if (title.Length == 0 && subtitle.Length == 0 && date.Length == 0 && string.IsNullOrWhiteSpace(item.Details)) continue;
            sb.Append("<div class=\"entry\">").Append(RenderEntryHead(title, subtitle, date));
            var body = ResumeText.RichBulletHtml(item.Details);
            if (body.Length > 0) sb.Append("<div class=\"entry-body rich\">").Append(body).Append("</div>");
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string RenderProjects(ResumeDocument resume, RenderContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var item in resume.Projects.Where(p => p.Visible))
        {
            var title = ResumeText.Text(item.Name);
            var subtitle = ResumeText.Text(item.Role);
            var date = FormatDate(item.Date, ctx);
            var href = ResumeText.GetProjectLinkHref(item.Link);
            var linkHtml = "";
            if (href != null)
            {
                var label = ResumeText.GetProjectLinkLabel(item.Link, item.LinkLabel, ctx.Settings.CenterSubtitle);
                linkHtml = $"<a class=\"entry-link\" href=\"{ResumeText.EscapeHtml(href)}\" target=\"_blank\" rel=\"noopener noreferrer\">{ResumeText.EscapeHtml(label)}</a>";
            }
            if (title.Length == 0 && subtitle.Length == 0 && date.Length == 0 && href == null && string.IsNullOrWhiteSpace(item.Description)) continue;
            sb.Append("<div class=\"entry\">").Append(RenderEntryHead(title, subtitle, date));
            var body = ResumeText.RichBulletHtml(item.Description);
            if (body.Length > 0) sb.Append("<div class=\"entry-body rich\">").Append(body).Append("</div>");
            if (linkHtml.Length > 0) sb.Append("<div class=\"entry-link-row\">").Append(linkHtml).Append("</div>");
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string RenderEducation(ResumeDocument resume, RenderContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var item in resume.Education.Where(e => e.Visible))
        {
            var title = ResumeText.Text(item.School);
            var subtitle = ResumeText.Text(item.Major);
            var duration = ResumeText.FormatDateRange(item.StartDate, item.EndDate, ctx.Locale, ctx.Settings.DateFormat);
            var metaParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Degree)) metaParts.Add(ResumeText.Text(item.Degree));
            if (duration.Length > 0) metaParts.Add(duration);
            if (!string.IsNullOrWhiteSpace(item.Gpa)) metaParts.Add("GPA: " + ResumeText.Text(item.Gpa));
            var meta = string.Join(" · ", metaParts);
            if (title.Length == 0 && subtitle.Length == 0 && meta.Length == 0 && string.IsNullOrWhiteSpace(item.Description)) continue;
            sb.Append("<div class=\"entry\">").Append(RenderEntryHead(title, subtitle, meta));
            var body = ResumeText.RichBulletHtml(item.Description);
            if (body.Length > 0) sb.Append("<div class=\"entry-body rich\">").Append(body).Append("</div>");
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string RenderPublications(ResumeDocument resume, RenderContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var item in resume.Publications.Where(p => p.Visible && ResumeText.HasPublicationContent(p)))
        {
            var title = ResumeText.Text(item.Title);
            var href = ResumeText.GetPublicationLink(item.Link);
            var titleHtml = href != null
                ? $"<a href=\"{ResumeText.EscapeHtml(href)}\" target=\"_blank\" rel=\"noopener noreferrer\">{ResumeText.EscapeHtml(title)}</a>"
                : ResumeText.EscapeHtml(title);
            sb.Append("<div class=\"entry entry-publication\">");
            sb.Append("<div class=\"entry-head\"><div class=\"entry-heading\"><span class=\"entry-title\">").Append(titleHtml).Append("</span></div>");
            var metaParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Venue)) metaParts.Add(ResumeText.Text(item.Venue));
            var date = FormatDate(item.Date, ctx);
            if (date.Length > 0) metaParts.Add(date);
            var status = ResumeText.GetPublicationStatusLabel(item.Status, ctx.Locale);
            if (status.Length > 0) metaParts.Add(status);
            if (metaParts.Count > 0) sb.Append("<span class=\"entry-meta\">").Append(ResumeText.EscapeHtml(string.Join(" · ", metaParts))).Append("</span>");
            sb.Append("</div>");
            var authors = ResumeText.GetPublicationAuthors(item.Authors, item.HighlightedAuthor);
            if (authors.Count > 0)
            {
                var delimiter = ResumeText.GetAuthorDelimiter(item.Authors);
                sb.Append("<div class=\"authors\">")
                    .Append(string.Join(delimiter, authors.Select(a => a.Highlighted ? $"<strong>{ResumeText.EscapeHtml(a.Name)}</strong>" : ResumeText.EscapeHtml(a.Name))))
                    .Append("</div>");
            }
            var body = ResumeText.RichBulletHtml(item.Description);
            if (body.Length > 0) sb.Append("<div class=\"entry-body rich\">").Append(body).Append("</div>");
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string RenderCertificates(ResumeDocument resume)
    {
        var sb = new StringBuilder();
        foreach (var cert in resume.Certificates)
        {
            var url = ResumeText.Text(cert.Url);
            if (!IsSafeImageSrc(url)) continue;
            var width = Math.Clamp(cert.Width <= 0 ? 100 : cert.Width, 10, 100);
            sb.Append("<img src=\"").Append(ResumeText.EscapeHtml(url)).Append("\" alt=\"certificate\" loading=\"lazy\" style=\"width:")
                .Append(width.ToString("0.##", CultureInfo.InvariantCulture)).Append("%\"/>");
        }
        return sb.Length == 0 ? "" : $"<div class=\"cert-grid\">{sb}</div>";
    }

    private static string RenderCustom(List<CustomItem> items, RenderContext ctx)
    {
        var sb = new StringBuilder();
        int index = 0;
        foreach (var item in items.Where(i => i.Visible))
        {
            index++;
            var title = ResumeText.Text(item.Title);
            if (title.Length == 0) title = ResumeText.Text(item.Subtitle);
            if (title.Length == 0) title = ResumeOperations.IsEnglish(ctx.Locale) ? $"Item {index}" : $"条目 {index}";
            var subtitle = ResumeText.Text(item.Subtitle);
            var metaParts = new List<string>();
            if (subtitle.Length > 0 && subtitle != title) metaParts.Add(subtitle);
            var date = FormatDate(item.DateRange, ctx);
            if (date.Length > 0) metaParts.Add(date);
            var meta = string.Join(" · ", metaParts);
            sb.Append("<div class=\"entry\">").Append(RenderEntryHead(title, "", meta));
            var body = ResumeText.RichBulletHtml(item.Description);
            if (body.Length > 0) sb.Append("<div class=\"entry-body rich\">").Append(body).Append("</div>");
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string BuildCss(ResumeTemplateInfo template, GlobalSettings settings, string theme, string secondary, string background, string textColor)
    {
        var baseSize = Math.Clamp(settings.BaseFontSize <= 0 ? 16 : settings.BaseFontSize, 8, 40);
        var headerSize = Math.Clamp(settings.HeaderSize <= 0 ? 18 : settings.HeaderSize, 10, 60);
        var subheaderSize = Math.Clamp(settings.SubheaderSize <= 0 ? 16 : settings.SubheaderSize, 8, 48);
        var lineHeight = Math.Clamp(settings.LineHeight <= 0 ? 1.5 : settings.LineHeight, 1.0, 3.0);
        var sectionGap = Math.Clamp(settings.SectionSpacing, 0, 160);
        var itemGap = Math.Clamp(settings.ParagraphSpacing, 0, 120);
        var pagePadding = Math.Clamp(settings.PagePadding, 0, 160);
        var customFont = !string.IsNullOrWhiteSpace(settings.FontFamily);
        var font = !customFont
            ? "\"Inter\", \"Segoe UI\", \"PingFang SC\", \"Microsoft YaHei\", \"Noto Sans SC\", sans-serif"
            : settings.FontFamily!.Replace("<", "").Replace(">", "").Replace(";", "").Replace("{", "").Replace("}", "");
        var tokens = new Dictionary<string, string>
        {
            ["{{THEME}}"] = theme,
            ["{{THEME_SOFT}}"] = SoftColor(theme),
            ["{{ACCENT}}"] = AccentColor(theme, textColor),
            ["{{ON_THEME}}"] = OnThemeColor(theme, textColor),
            ["{{ON_THEME_SOFT}}"] = OnThemeSoftColor(theme, textColor),
            ["{{SECONDARY}}"] = secondary,
            ["{{BG}}"] = background,
            ["{{TEXT}}"] = textColor,
            ["{{FONT}}"] = font,
            ["{{EDITORIAL_FONT}}"] = customFont ? "var(--font)" : "Georgia, \"Songti SC\", \"SimSun\", serif",
            ["{{SWISS_FONT}}"] = customFont ? "var(--font)" : "\"Helvetica Neue\", Arial, \"Microsoft YaHei\", \"PingFang SC\", sans-serif",
            ["{{BASE_SIZE}}"] = baseSize.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{HEADER_SIZE}}"] = headerSize.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{SUBHEADER_SIZE}}"] = subheaderSize.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{LINE_HEIGHT}}"] = lineHeight.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{SECTION_GAP}}"] = sectionGap.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{ITEM_GAP}}"] = itemGap.ToString("0.##", CultureInfo.InvariantCulture),
            ["{{PAGE_PADDING}}"] = pagePadding.ToString("0.##", CultureInfo.InvariantCulture),
        };
        var css = BaseCss + "\n" + (TemplateCss.TryGetValue(template.Id, out var extra) ? extra : "");
        foreach (var kv in tokens) css = css.Replace(kv.Key, kv.Value);
        return css;
    }

    private const string BaseCss = """
        :root {
          --theme: {{THEME}};
          --theme-soft: {{THEME_SOFT}};
          --accent: {{ACCENT}};
          --on-theme: {{ON_THEME}};
          --on-theme-soft: {{ON_THEME_SOFT}};
          --secondary: {{SECONDARY}};
          --bg: {{BG}};
          --text: {{TEXT}};
          --font: {{FONT}};
          --base-size: {{BASE_SIZE}}px;
          --header-size: {{HEADER_SIZE}}px;
          --subheader-size: {{SUBHEADER_SIZE}}px;
          --line-height: {{LINE_HEIGHT}};
          --section-gap: {{SECTION_GAP}}px;
          --item-gap: {{ITEM_GAP}}px;
          --page-padding: {{PAGE_PADDING}}px;
        }
        * { box-sizing: border-box; }
        html { background: #e5e7eb; }
        body { margin: 0; font-family: var(--font); font-size: var(--base-size); line-height: var(--line-height); color: var(--text); background: #e5e7eb; -webkit-font-smoothing: antialiased; -moz-osx-font-smoothing: grayscale; text-rendering: optimizeLegibility; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
        .resume-page { width: 210mm; min-height: 297mm; margin: 20px auto; background: var(--bg); padding: var(--page-padding); box-shadow: 0 12px 34px rgba(15, 23, 42, .16); overflow-wrap: anywhere; }
        a { color: inherit; text-decoration: underline; text-underline-offset: 2px; }
        .rich p { margin: 3px 0; }
        .rich ul, .rich ol { margin: 3px 0 0; padding-left: 1.3em; }
        .rich li { margin: 2px 0; }
        .resume-header { display: flex; justify-content: space-between; align-items: center; gap: 24px; margin-bottom: calc(var(--section-gap) * .3); }
        .header-main { display: flex; align-items: center; gap: 18px; min-width: 0; }
        .identity { min-width: 0; }
        .identity h1 { font-size: 30px; line-height: 1.15; margin: 0; font-weight: 700; }
        .identity .headline { font-size: 18px; line-height: 1.35; margin: 4px 0 0; font-weight: 500; color: var(--secondary); }
        .photo { flex: none; overflow: hidden; }
        .photo img { width: 100%; height: 100%; object-fit: cover; display: block; }
        .contact-list { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px 24px; max-width: 600px; font-size: calc(var(--base-size) * .9); color: var(--secondary); }
        .contact-list li { display: flex; align-items: flex-start; gap: 6px; min-width: 0; }
        .contact-list .icon { flex: none; display: inline-flex; align-items: center; margin-top: 1px; }
        .contact-list .icon-svg { display: block; flex: none; }
        .contact-list .contact-label { flex: none; }
        .contact-link.underline { text-decoration: underline; }
        .resume-header.layout-center { flex-direction: column; align-items: center; text-align: center; gap: 12px; }
        .resume-header.layout-center .header-main { flex-direction: column; gap: 12px; }
        .resume-header.layout-center .contact-list { display: flex; flex-wrap: wrap; justify-content: center; max-width: none; }
        .resume-header.layout-right { flex-direction: row-reverse; }
        .resume-header.layout-right .header-main { flex-direction: row-reverse; }
        .resume-header.layout-right .identity { text-align: right; }
        .resume-header.layout-right .contact-list { justify-content: end; }
        .resume-section { margin-top: var(--section-gap); }
        .section-title { margin: 0 0 var(--item-gap); font-size: var(--header-size); font-weight: 700; line-height: 1.3; color: var(--accent); border-bottom: 1.5px solid var(--accent); padding-bottom: 4px; }
        .entry { margin-top: var(--item-gap); }
        .section-title + .entry, .section-title + .rich { margin-top: 0; }
        .entry-head { display: flex; justify-content: space-between; align-items: baseline; gap: 14px; flex-wrap: wrap; }
        .entry-heading { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 10px; min-width: 0; }
        .entry-title { font-size: var(--subheader-size); font-weight: 700; }
        .entry-title a { text-decoration: none; }
        .entry-subtitle { font-size: calc(var(--subheader-size) * .92); color: var(--secondary); }
        .entry-meta { font-size: calc(var(--base-size) * .9); color: var(--secondary); white-space: nowrap; margin-left: auto; }
        .entry-link-row { margin-top: 3px; }
        .entry-link { font-size: calc(var(--base-size) * .88); color: var(--secondary); word-break: break-all; }
        .entry-link:hover { color: var(--theme); }
        .entry-body { margin-top: 4px; }
        .entry-publication .authors { font-size: calc(var(--base-size) * .92); color: var(--secondary); margin-top: 2px; }
        .entry-publication .authors strong { color: var(--text); }
        .cert-grid { display: flex; flex-wrap: wrap; gap: 12px; }
        .cert-grid img { display: block; height: auto; border: 1px solid #e5e7eb; border-radius: 4px; }
        @media (max-width: 860px) { .resume-page { width: 100%; min-height: auto; margin: 0; box-shadow: none; } }
        @media print {
          html, body { background: #fff !important; }
          .resume-page { width: auto; min-height: auto; margin: 0; box-shadow: none; }
          @page { size: A4; margin: 0; }
        }
        """;

    private static readonly Dictionary<string, string> TemplateCss = new()
    {
        ["classic"] = "",
        ["modern"] = """
            .tpl-modern .resume-page { padding: 0; display: grid; grid-template-columns: 33.333% minmax(0, 1fr); }
            .modern-shell { display: contents; }
            .modern-side { background: var(--theme); color: var(--on-theme); padding: 28px 20px; min-width: 0; }
            .modern-main { padding: 28px 24px; min-width: 0; }
            .modern-side .resume-header { flex-direction: column; align-items: flex-start; gap: 14px; }
            .modern-side .header-main { flex-direction: column; align-items: flex-start; gap: 12px; }
            .modern-side .identity h1 { color: var(--on-theme); }
            .modern-side .identity .headline { color: var(--on-theme-soft); }
            .modern-side .contact-list { display: flex; flex-direction: column; gap: 6px; color: var(--on-theme-soft); max-width: none; }
            .modern-side .contact-list a { color: var(--on-theme); }
            .modern-side .section-title { color: var(--on-theme); border-color: var(--on-theme-soft); }
            .modern-side .entry-title, .modern-side .entry-subtitle, .modern-side .entry-meta { color: var(--on-theme); }
            .modern-side .entry-subtitle, .modern-side .entry-meta, .modern-side .entry-link { color: var(--on-theme-soft); }
            .modern-side .rich a { color: var(--on-theme); }
            .modern-side .resume-section { margin-top: 22px; }
            .modern-main .section-title { text-transform: uppercase; letter-spacing: .04em; }
            .modern-main .resume-section:first-child { margin-top: 0; }
            """,
        ["left-right"] = """
            .tpl-left-right .section-title { border-left: 3px solid var(--accent); border-bottom: none; background: var(--theme-soft); padding: 4px 0 4px 14px; }
            """,
        ["timeline"] = """
            .tpl-timeline .resume-header { margin-bottom: 18px; }
            .tpl-timeline .resume-section:not(.section-basic) { position: relative; padding-left: 22px; margin-left: 6px; border-left: 2px solid #e5e7eb; margin-top: 18px; }
            .tpl-timeline .resume-section:not(.section-basic)::before { content: ""; position: absolute; left: -8px; top: 4px; width: 13px; height: 13px; border-radius: 50%; background: var(--accent); }
            .tpl-timeline .section-title { border: none; padding: 0; color: var(--accent); }
            """,
        ["minimalist"] = """
            .tpl-minimalist .resume-header { flex-direction: column; text-align: center; gap: 12px; margin-bottom: 8px; }
            .tpl-minimalist .header-main { flex-direction: column; }
            .tpl-minimalist .contact-list { display: flex; flex-wrap: wrap; justify-content: center; max-width: none; color: var(--secondary); }
            .tpl-minimalist .section-title { text-transform: uppercase; letter-spacing: .14em; border: none; padding: 0; font-size: calc(var(--header-size) * .92); }
            """,
        ["elegant"] = """
            .tpl-elegant .resume-header { flex-direction: column; text-align: center; gap: 12px; }
            .tpl-elegant .header-main { flex-direction: column; }
            .tpl-elegant .contact-list { display: flex; flex-wrap: wrap; justify-content: center; max-width: none; }
            .tpl-elegant .section-title { display: flex; align-items: center; gap: 14px; text-align: center; border: none; padding: 0; color: var(--accent); }
            .tpl-elegant .section-title::before, .tpl-elegant .section-title::after { content: ""; flex: 1; height: 1px; background: var(--accent); opacity: .35; }
            """,
        ["creative"] = """
            .tpl-creative .resume-page { padding: 0 0 var(--page-padding); }
            .creative-header { background: var(--theme); color: var(--on-theme); padding: 30px var(--page-padding); border-radius: 0 0 24px 24px; margin-bottom: 22px; }
            .creative-body { padding: 0 var(--page-padding); }
            .creative-header .resume-header { margin-bottom: 0; }
            .creative-header .identity h1, .creative-header .identity .headline { color: var(--on-theme); }
            .creative-header .contact-list { color: var(--on-theme-soft); }
            .creative-header .contact-list a { color: var(--on-theme); }
            .tpl-creative .section-title { display: inline-block; background: var(--theme); color: var(--on-theme); padding: 3px 12px; border-radius: 5px; border: none; }
            .creative-body .resume-section:first-child { margin-top: 0; }
            """,
        ["editorial"] = """
            .tpl-editorial .resume-page { font-family: {{EDITORIAL_FONT}}; padding-top: calc(var(--page-padding) + 14px); }
            .tpl-editorial .resume-header { flex-direction: column; align-items: flex-start; gap: 10px; border-bottom: 3px solid var(--accent); padding-bottom: 16px; margin-bottom: 8px; }
            .tpl-editorial .identity h1 { font-size: calc(var(--header-size) * 2.1); letter-spacing: .08em; font-weight: 700; }
            .tpl-editorial .identity .headline { margin-top: 22px; font-size: var(--subheader-size); }
            .tpl-editorial .contact-list { align-self: flex-end; display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 6px 22px; max-width: none; }
            .tpl-editorial .section-title { text-transform: uppercase; letter-spacing: .2em; font-size: calc(var(--header-size) * .88); border: none; padding: 0; margin-bottom: 6px; }
            """,
        ["swiss"] = """
            .tpl-swiss .resume-page { font-family: {{SWISS_FONT}}; }
            .tpl-swiss .resume-header { flex-direction: column; align-items: flex-start; gap: 16px; }
            .tpl-swiss .identity { position: relative; padding-left: 18px; }
            .tpl-swiss .identity::before { content: ""; position: absolute; left: 0; top: 6px; bottom: 6px; width: 5px; border-radius: 2px; background: var(--accent); }
            .tpl-swiss .identity h1 { font-size: 38px; font-weight: 900; letter-spacing: -.02em; }
            .tpl-swiss .identity .headline { text-transform: uppercase; letter-spacing: .18em; font-size: calc(var(--base-size) * .8); color: #94a3b8; font-weight: 700; margin-top: 8px; }
            .tpl-swiss .contact-list { display: flex; flex-wrap: wrap; gap: 8px; max-width: none; }
            .tpl-swiss .contact-list li { background: #f1f5f9; padding: 3px 10px; border-radius: 4px; }
            .tpl-swiss .section-title { display: flex; align-items: center; gap: 10px; color: var(--text); text-transform: uppercase; letter-spacing: .05em; border-bottom: 1px solid rgba(15, 23, 42, .15); padding-bottom: 8px; }
            .tpl-swiss .section-title::before { content: ""; flex: none; width: 6px; height: 1.05em; border-radius: 2px; background: var(--accent); }
            """,
    };
}
