using System.Text.RegularExpressions;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

public sealed class ResumeMarkdownOptions
{
    /// <summary>"zh" or "en"; auto-detected from section titles when omitted.</summary>
    public string? Locale { get; set; }
    public Dictionary<string, string>? BasicFieldLabels { get; set; }
}

/// <summary>Renders a structured resume to Markdown (ported from magic-resume's markdown exporter).</summary>
public static class ResumeMarkdownRenderer
{
    private static readonly HashSet<string> BasicKeys = new(StringComparer.Ordinal)
    {
        "name", "title", "employementStatus", "birthDate", "email", "phone", "location",
    };

    private sealed record DateContext(string Locale, string? DateFormat)
    {
        public string Apply(string? text)
        {
            var value = ResumeText.Text(text);
            if (value.Length == 0) return "";
            return DateFormat != null ? ResumeText.FormatDateString(value, Locale, DateFormat) : value;
        }
    }

    public static string Render(ResumeDocument resume, ResumeMarkdownOptions? options = null)
    {
        ResumeOperations.NormalizeDocument(resume);
        var locale = options?.Locale ?? ResumeOperations.DetectLanguage(resume);
        var dateContext = new DateContext(locale, ResumeText.NormalizeDateFormat(resume.GlobalSettings.DateFormat));
        var title = ResumeText.Text(resume.Title).Length > 0 ? ResumeText.Text(resume.Title) : "Resume";

        var sections = (resume.MenuSections ?? new List<MenuSection>())
            .Where(s => s.Enabled)
            .OrderBy(s => s.Order)
            .ToList();
        if (sections.Count == 0)
        {
            sections = new List<MenuSection>
            {
                NewSection("basic", locale), NewSection("skills", locale), NewSection("experience", locale),
                NewSection("projects", locale), NewSection("education", locale), NewSection("selfEvaluation", locale),
                NewSection("publications", locale), NewSection("certificates", locale),
            };
        }

        var blocks = new List<string> { $"# {title}" };
        foreach (var section in sections)
        {
            var sectionTitle = ResumeText.Text(section.Title);
            if (sectionTitle.Length == 0) sectionTitle = section.Id;
            var content = section.Id switch
            {
                "basic" => RenderBasic(sectionTitle, resume, options, dateContext, locale),
                "skills" => RenderBodySection(sectionTitle, ResumeText.HtmlToMarkdown(resume.SkillContent)),
                "selfEvaluation" => RenderBodySection(sectionTitle, ResumeText.HtmlToMarkdown(resume.SelfEvaluationContent)),
                "experience" => RenderExperience(sectionTitle, resume, dateContext),
                "projects" => RenderProjects(sectionTitle, resume, dateContext),
                "education" => RenderEducation(sectionTitle, resume, dateContext),
                "publications" => RenderPublications(sectionTitle, resume, dateContext, locale),
                "certificates" => RenderCertificates(sectionTitle, resume, locale),
                _ => RenderCustom(sectionTitle, resume.CustomData != null && resume.CustomData.TryGetValue(section.Id, out var items) ? items : new List<CustomItem>(), dateContext, locale),
            };
            if (!string.IsNullOrWhiteSpace(content)) blocks.Add(content);
        }
        return Normalize(string.Join("\n\n", blocks));
    }

    private static MenuSection NewSection(string id, string locale) => new()
    {
        Id = id,
        Title = ResumeOperations.LocalSectionTitle(id, locale),
        Icon = ResumeOperations.SectionIcon(id),
        Enabled = true,
        Order = 0,
    };

    private static string RenderBodySection(string title, string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return "";
        return $"## {title}\n\n{content}";
    }

    private static string DefaultLabel(string key, string locale)
    {
        var en = ResumeOperations.IsEnglish(locale);
        return key switch
        {
            "name" => en ? "Name" : "姓名",
            "title" => en ? "Title" : "职位",
            "employementStatus" => en ? "Employment Status" : "状态",
            "birthDate" => en ? "Birth Date" : "生日",
            "email" => en ? "Email" : "邮箱",
            "phone" => en ? "Phone" : "电话",
            "location" => en ? "Location" : "所在地",
            _ => key,
        };
    }

    private static string RenderBasic(string title, ResumeDocument resume, ResumeMarkdownOptions? options, DateContext dateContext, string locale)
    {
        var basic = resume.Basic;
        var fieldOrder = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(locale);
        var lines = new List<string>();

        BasicField? FindField(string key) => fieldOrder.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.Ordinal));
        var nameField = FindField("name");
        var titleField = FindField("title");
        var name = ResumeText.Text(basic.Name);
        var headline = ResumeText.Text(basic.Title);
        if (name.Length > 0 && nameField?.Visible != false) lines.Add($"### {name}");
        if (headline.Length > 0 && titleField?.Visible != false) lines.Add(headline);

        foreach (var field in fieldOrder)
        {
            var key = field.Key ?? "";
            if (!BasicKeys.Contains(key)) continue;
            if (field.Visible == false) continue;
            if (key == "name" || key == "title") continue;

            var raw = key switch
            {
                "employementStatus" => ResumeText.Text(basic.EmployementStatus),
                "birthDate" => ResumeText.Text(basic.BirthDate),
                "email" => ResumeText.Text(basic.Email),
                "phone" => ResumeText.Text(basic.Phone),
                "location" => ResumeText.Text(basic.Location),
                _ => "",
            };
            var value = key == "birthDate" ? dateContext.Apply(raw) : raw;
            if (value.Length == 0) continue;

            var label = options?.BasicFieldLabels != null && options.BasicFieldLabels.TryGetValue(key, out var customLabel) && !string.IsNullOrWhiteSpace(customLabel)
                ? customLabel.Trim()
                : ResumeText.Text(field.Label);
            if (label.Length == 0) label = DefaultLabel(key, locale);
            lines.Add($"- {label}: {value}");
        }

        foreach (var field in basic.CustomFields)
        {
            if (!field.Visible) continue;
            var display = ResumeText.GetCustomFieldDisplayText(field.Label, field.Value, field.DisplayLabel);
            if (display.Length == 0) continue;
            var href = ResumeText.GetCustomFieldHref(field.Value, field.DisplayLabel);
            var markdownValue = href != null ? $"[{display}]({href})" : display;
            var showPrefix = ResumeText.ShouldShowCustomFieldLabelPrefix(field.Label, field.DisplayLabel);
            lines.Add(showPrefix ? $"- {ResumeText.Text(field.Label)}: {markdownValue}" : $"- {markdownValue}");
        }

        if (lines.Count == 0) return "";
        return $"## {title}\n\n{string.Join("\n", lines)}";
    }

    private static string RenderExperience(string title, ResumeDocument resume, DateContext dateContext)
    {
        var blocks = resume.Experience.Where(item => item.Visible).Select(item =>
        {
            var heading = string.Join(" | ", new[] { ResumeText.Text(item.Company), ResumeText.Text(item.Position) }.Where(s => s.Length > 0));
            var date = dateContext.Apply(ResumeText.NormalizeDateRangeText(item.Date));
            var details = ResumeText.HtmlToMarkdown(item.Details);
            var lines = new List<string>();
            if (heading.Length > 0) lines.Add($"### {heading}");
            if (date.Length > 0) lines.Add($"_{date}_");
            if (details.Length > 0) lines.Add(details);
            return string.Join("\n\n", lines);
        }).Where(s => s.Length > 0).ToList();
        if (blocks.Count == 0) return "";
        return $"## {title}\n\n{string.Join("\n\n", blocks)}";
    }

    private static string RenderProjects(string title, ResumeDocument resume, DateContext dateContext)
    {
        var blocks = resume.Projects.Where(item => item.Visible).Select(item =>
        {
            var heading = ResumeText.Text(item.Name);
            var meta = string.Join(" | ", new[]
            {
                ResumeText.Text(item.Role),
                dateContext.Apply(ResumeText.NormalizeDateRangeText(item.Date)),
            }.Where(s => s.Length > 0));
            var description = ResumeText.HtmlToMarkdown(item.Description);
            var href = ResumeText.GetProjectLinkHref(item.Link);
            var lines = new List<string>();
            if (heading.Length > 0) lines.Add($"### {heading}");
            if (meta.Length > 0) lines.Add($"_{meta}_");
            if (description.Length > 0) lines.Add(description);
            if (href != null)
            {
                var label = ResumeText.Text(item.LinkLabel);
                if (label.Length == 0) label = ResumeText.Text(item.Link);
                if (label.Length == 0) label = href;
                lines.Add($"[{label}]({href})");
            }
            return string.Join("\n\n", lines);
        }).Where(s => s.Length > 0).ToList();
        if (blocks.Count == 0) return "";
        return $"## {title}\n\n{string.Join("\n\n", blocks)}";
    }

    private static string RenderEducation(string title, ResumeDocument resume, DateContext dateContext)
    {
        var blocks = resume.Education.Where(item => item.Visible).Select(item =>
        {
            var heading = string.Join(" | ", new[] { ResumeText.Text(item.School), ResumeText.Text(item.Major) }.Where(s => s.Length > 0));
            var duration = dateContext.DateFormat != null
                ? ResumeText.FormatDateRange(ResumeText.Text(item.StartDate), ResumeText.Text(item.EndDate), dateContext.Locale, dateContext.DateFormat)
                : string.Join(" - ", new[] { ResumeText.Text(item.StartDate), ResumeText.Text(item.EndDate) }.Where(s => s.Length > 0));
            var metadata = string.Join(" | ", new[]
            {
                ResumeText.Text(item.Degree),
                duration,
                item.Gpa.Length > 0 ? $"GPA: {ResumeText.Text(item.Gpa)}" : "",
            }.Where(s => s.Length > 0));
            var description = ResumeText.HtmlToMarkdown(item.Description);
            var lines = new List<string>();
            if (heading.Length > 0) lines.Add($"### {heading}");
            if (metadata.Length > 0) lines.Add($"_{metadata}_");
            if (description.Length > 0) lines.Add(description);
            return string.Join("\n\n", lines);
        }).Where(s => s.Length > 0).ToList();
        if (blocks.Count == 0) return "";
        return $"## {title}\n\n{string.Join("\n\n", blocks)}";
    }

    private static string RenderCertificates(string title, ResumeDocument resume, string locale)
    {
        var lines = new List<string>();
        for (int i = 0; i < resume.Certificates.Count; i++)
        {
            var url = ResumeText.Text(resume.Certificates[i].Url);
            if (url.Length == 0) continue;
            if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var label = ResumeOperations.IsEnglish(locale) ? $"Certificate {i + 1} (embedded image omitted)" : $"证书 {i + 1}（内嵌图片已省略）";
                lines.Add($"- {label}");
            }
            else
            {
                var label = ResumeOperations.IsEnglish(locale) ? $"Certificate {i + 1}" : $"证书 {i + 1}";
                lines.Add($"- ![{label}]({url})");
            }
        }
        if (lines.Count == 0) return "";
        return $"## {title}\n\n{string.Join("\n", lines)}";
    }

    private static string EscapeMarkdown(string text) =>
        Regex.Replace(text, @"([\\`*_{}\[\]<>#])", "\\$1");

    private static string RenderPublications(string title, ResumeDocument resume, DateContext dateContext, string locale)
    {
        var blocks = new List<string>();
        foreach (var item in resume.Publications.Where(p => p.Visible && ResumeText.HasPublicationContent(p)))
        {
            var delimiter = ResumeText.GetAuthorDelimiter(item.Authors);
            var authors = string.Join(delimiter, ResumeText.GetPublicationAuthors(item.Authors, item.HighlightedAuthor)
                .Select(a => a.Highlighted ? $"**{EscapeMarkdown(a.Name)}**" : EscapeMarkdown(a.Name)));
            var date = dateContext.DateFormat != null ? dateContext.Apply(item.Date) : ResumeText.Text(item.Date);
            var status = ResumeText.GetPublicationStatusLabel(item.Status, locale);
            var meta = string.Join(" | ", new[] { ResumeText.Text(item.Venue), date, status }.Where(s => s.Length > 0));
            var link = ResumeText.GetPublicationLink(item.Link);
            var linkLabel = ResumeOperations.IsEnglish(locale) ? "Paper" : "论文链接";
            var lines = new List<string>
            {
                item.Title.Length > 0 ? $"### {EscapeMarkdown(ResumeText.Text(item.Title))}" : "",
                authors,
                meta.Length > 0 ? EscapeMarkdown(meta) : "",
                link != null ? $"[{linkLabel}](<{link.Replace("<", "%3C").Replace(">", "%3E")}>)" : "",
                item.Description.Length > 0 ? EscapeMarkdown(ResumeText.Text(item.Description)) : "",
            };
            var block = string.Join("\n\n", lines.Where(s => s.Length > 0));
            if (block.Length > 0) blocks.Add(block);
        }
        return blocks.Count == 0 ? "" : $"## {title}\n\n{string.Join("\n\n", blocks)}";
    }

    private static string RenderCustom(string title, List<CustomItem> items, DateContext dateContext, string locale)
    {
        var blocks = new List<string>();
        int index = 0;
        foreach (var item in items.Where(i => i.Visible))
        {
            index++;
            var heading = ResumeText.Text(item.Title);
            if (heading.Length == 0) heading = ResumeText.Text(item.Subtitle);
            if (heading.Length == 0) heading = ResumeOperations.IsEnglish(locale) ? $"Item {index}" : $"条目 {index}";
            var subtitle = ResumeText.Text(item.Subtitle);
            var dateRange = dateContext.Apply(ResumeText.NormalizeDateRangeText(item.DateRange));
            var details = ResumeText.HtmlToMarkdown(item.Description);
            var metadata = string.Join(" | ", new[]
            {
                subtitle != heading ? subtitle : "",
                dateRange,
            }.Where(s => s.Length > 0));
            var lines = new List<string> { $"### {heading}" };
            if (metadata.Length > 0) lines.Add($"_{metadata}_");
            if (details.Length > 0) lines.Add(details);
            blocks.Add(string.Join("\n\n", lines));
        }
        return blocks.Count == 0 ? "" : $"## {title}\n\n{string.Join("\n\n", blocks)}";
    }

    private static string Normalize(string content)
    {
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
        normalized = string.Join("\n", normalized.Split('\n').Select(l => l.TrimEnd()));
        normalized = Regex.Replace(normalized, @"\n{3,}", "\n\n");
        return normalized.Trim();
    }
}
