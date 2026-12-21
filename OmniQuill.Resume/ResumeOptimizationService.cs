using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>Outcome of one optimization operation.</summary>
public sealed record ResumeOptimizationResult(bool Changed, string Message);

/// <summary>
/// One-click resume optimization helpers: fit to one page, polish layout/typography,
/// normalize formatting and condense redundant bullet points.
/// </summary>
public static class ResumeOptimizationService
{
    private static readonly ResumePdfService PdfService = new();

    /// <summary>
    /// Checks whether the resume prints on a single page using the real PDF exporter, because
    /// its printable area is narrower than the WYSIWYG preview so text wraps onto more lines.
    /// Runs off the UI thread safely (no Avalonia layout involved).
    /// </summary>
    private static bool FitsOnePage(ResumeDocument doc, string pageSize, double pageMargin)
    {
        try
        {
            return PdfService.CountPages(doc, pageSize, pageMargin, null) <= 1;
        }
        catch
        {
            // If the PDF exporter is unavailable, avoid stripping content blindly.
            return true;
        }
    }

    /// <summary>Shrinks typography/spacing and, if needed, condenses content so the resume prints on a single page.</summary>
    public static ResumeOptimizationResult FitToOnePage(ResumeDocument doc, string? language = null,
        string? pageSize = null, double pageMargin = 20)
    {
        var en = IsEnglish(language);
        var size = string.IsNullOrWhiteSpace(pageSize) ? "A4" : pageSize;
        bool Fits(ResumeDocument d) => FitsOnePage(d, size, pageMargin);
        ResumeOperations.NormalizeDocument(doc);
        var gs = doc.GlobalSettings;
        if (Fits(doc))
            return new ResumeOptimizationResult(false, en ? "The resume already fits on one page." : "当前内容已经在一页以内，无需压缩");

        var origSection = gs.SectionSpacing;
        var origParagraph = gs.ParagraphSpacing;
        var origPadding = gs.PagePadding;
        var origLine = gs.LineHeight;
        var origBase = gs.BaseFontSize;
        var origHeader = gs.HeaderSize;
        var origSub = gs.SubheaderSize;

        // Phase 1: tighten spacing, line height and page padding while keeping fonts unchanged.
        var minSection = Math.Min(origSection, 6);
        var minParagraph = Math.Min(origParagraph, 4);
        var minPadding = Math.Min(origPadding, 18);
        var minLine = Math.Min(origLine, 1.24);
        void ApplySpacing(double t)
        {
            gs.SectionSpacing = Lerp(origSection, minSection, t);
            gs.ParagraphSpacing = Lerp(origParagraph, minParagraph, t);
            gs.PagePadding = Lerp(origPadding, minPadding, t);
            gs.LineHeight = Lerp(origLine, minLine, t);
        }

        ApplySpacing(1);
        if (Fits(doc))
        {
            FindMinimalT(doc, ApplySpacing, Fits);
            return new ResumeOptimizationResult(true, en
                ? "Fitted to one page by adjusting spacing, line height and page padding."
                : "已优化为一页：调整了间距、行高与页边距");
        }

        // Phase 2: additionally reduce font sizes down to a readable minimum.
        var minBase = Math.Min(origBase, 9.5);
        var minHeader = Math.Min(origHeader, 11.5);
        var minSub = Math.Min(origSub, 10.5);
        void ApplyFonts(double t)
        {
            gs.BaseFontSize = Lerp(origBase, minBase, t);
            gs.HeaderSize = Lerp(origHeader, minHeader, t);
            gs.SubheaderSize = Lerp(origSub, minSub, t);
        }

        ApplyFonts(1);
        if (Fits(doc))
        {
            FindMinimalT(doc, ApplyFonts, Fits);
            return new ResumeOptimizationResult(true, en
                ? "Fitted to one page by shrinking font sizes, spacing and line height."
                : "已优化为一页：同时调整了字号、间距与行高");
        }

        // Phase 3: keep the tight typography and condense redundant bullet points.
        var removedBullets = CondenseInPlace(doc, 4, 6, 3);
        if (Fits(doc))
        {
            return new ResumeOptimizationResult(true, en
                ? $"Fitted to one page by condensing {removedBullets} bullet point(s)."
                : $"已优化为一页：压缩排版并精简了 {removedBullets} 条要点");
        }

        removedBullets += CondenseInPlace(doc, 3, 5, 2);
        if (Fits(doc))
        {
            return new ResumeOptimizationResult(true, en
                ? $"Fitted to one page by condensing {removedBullets} bullet point(s)."
                : $"已优化为一页：压缩排版并精简了 {removedBullets} 条要点");
        }

        // Phase 4: keep all entries if possible — trim each entry to its two strongest bullets and use compact typography.
        removedBullets += CondenseInPlace(doc, 2, 4, 1);
        gs.SectionSpacing = Math.Min(gs.SectionSpacing, 4);
        gs.ParagraphSpacing = Math.Min(gs.ParagraphSpacing, 3);
        gs.PagePadding = Math.Min(gs.PagePadding, 14);
        gs.LineHeight = Math.Min(gs.LineHeight, 1.18);
        gs.BaseFontSize = Math.Min(gs.BaseFontSize, 8.5);
        gs.HeaderSize = Math.Min(gs.HeaderSize, 10);
        gs.SubheaderSize = Math.Min(gs.SubheaderSize, 9.2);
        if (Fits(doc))
        {
            return new ResumeOptimizationResult(true, en
                ? $"Fitted to one page with compact typography after condensing {removedBullets} bullet point(s)."
                : $"已优化为一页：使用紧凑排版并精简了 {removedBullets} 条要点");
        }

        // Phase 5: last resort — drop the oldest extra entries until the content fits on one page.
        var removedEntries = RemoveEntriesUntilFit(doc, Fits);
        if (removedEntries > 0 && Fits(doc))
        {
            return new ResumeOptimizationResult(true, en
                ? $"Fitted to one page: condensed {removedBullets} bullet(s) and removed {removedEntries} older entry/entries."
                : $"已优化为一页：精简 {removedBullets} 条要点并移除 {removedEntries} 个较早条目");
        }

        return new ResumeOptimizationResult(true, en
            ? "Condensed as much as possible, but the content still slightly exceeds one page. Please trim some content manually."
            : "已尽量精简，但仍略超一页，请手动删减部分内容");
    }

    /// <summary>Applies a polished font hierarchy and balanced spacing based on the current template.</summary>
    public static ResumeOptimizationResult BeautifyLayout(ResumeDocument doc, string? language = null)
    {
        var en = IsEnglish(language);
        ResumeOperations.NormalizeDocument(doc);
        var template = ResumeTemplates.Resolve(doc.TemplateId);
        ResumeOperations.ApplyTemplate(doc, template.Id, null);
        var gs = doc.GlobalSettings;

        gs.FontFamily = template.Id switch
        {
            "editorial" => "Noto Serif SC, Songti SC, SimSun, serif",
            "swiss" => "Helvetica Neue, Arial, Microsoft YaHei, sans-serif",
            _ => "Microsoft YaHei, PingFang SC, Hiragino Sans GB, Noto Sans SC, sans-serif",
        };
        gs.BaseFontSize = 14;
        gs.LineHeight = 1.42;
        gs.HeaderSize = template.Id == "editorial" ? 19 : 17;
        gs.SubheaderSize = 14;
        gs.SectionSpacing = Math.Clamp(Math.Max(template.SectionGap, 10), 4, 40);
        gs.ParagraphSpacing = Math.Clamp(Math.Max(template.ItemGap, 6), 2, 24);
        gs.PagePadding = template.ContentPadding > 0 ? Math.Clamp(template.ContentPadding, 20, 40) : 0;
        gs.UseIconMode = true;
        gs.CenterSubtitle = true;
        gs.ThemeColor = template.Primary;
        ResumeOperations.EnsureMenuSections(doc, ResumeOperations.DetectLanguage(doc));
        return new ResumeOptimizationResult(true, en
            ? "Applied the recommended font hierarchy and layout for the current template."
            : "已按当前模板应用推荐字体与版式");
    }

    /// <summary>Cleans empty entries, duplicate bullets, redundant whitespace and date separators.</summary>
    public static ResumeOptimizationResult NormalizeFormatting(ResumeDocument doc, string? language = null)
    {
        var en = IsEnglish(language);
        ResumeOperations.NormalizeDocument(doc);
        var changes = 0;

        string Clean(string? value)
        {
            var cleaned = Regex.Replace((value ?? "").Trim(), @"[ \t]{2,}", " ");
            if (!string.Equals(value ?? "", cleaned, StringComparison.Ordinal)) changes++;
            return cleaned;
        }

        string CleanDate(string? value)
        {
            var cleaned = ResumeText.NormalizeDateRangeText(value);
            if (!string.Equals(value ?? "", cleaned, StringComparison.Ordinal)) changes++;
            return cleaned;
        }

        string CleanRich(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return "";
            var lines = ResumeText.ExtractLines(html);
            if (lines.Count == 0) return "";
            var unique = new List<ResumeTextLine>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in lines)
            {
                var text = line.Text.Trim();
                if (text.Length == 0) { changes++; continue; }
                if (!seen.Add(text)) { changes++; continue; }
                unique.Add(line with { Text = text });
            }
            if (unique.Count == lines.Count) return html;
            return BuildRichHtml(unique);
        }

        static string BuildRichHtml(List<ResumeTextLine> lines)
        {
            var sb = new StringBuilder();
            var bulletLines = new List<ResumeTextLine>();
            void FlushBullets()
            {
                if (bulletLines.Count == 0) return;
                var ordered = bulletLines.Any(l => l.OrderNumber > 0);
                sb.Append(ordered ? "<ol>" : "<ul>");
                foreach (var l in bulletLines)
                    sb.Append("<li>").Append(ResumeText.EscapeHtml(l.Text)).Append("</li>");
                sb.Append(ordered ? "</ol>" : "</ul>");
                bulletLines.Clear();
            }
            foreach (var line in lines)
            {
                if (line.Bullet || line.OrderNumber > 0) bulletLines.Add(line);
                else
                {
                    FlushBullets();
                    sb.Append("<p>").Append(ResumeText.EscapeHtml(line.Text)).Append("</p>");
                }
            }
            FlushBullets();
            return sb.ToString();
        }

        var basic = doc.Basic;
        basic.Name = Clean(basic.Name);
        basic.Title = Clean(basic.Title);
        basic.Email = Clean(basic.Email);
        basic.Phone = Clean(basic.Phone);
        basic.Location = Clean(basic.Location);
        basic.BirthDate = CleanDate(basic.BirthDate);
        basic.EmployementStatus = Clean(basic.EmployementStatus);
        if (basic.PhotoConfig != null)
        {
            basic.PhotoConfig.Width = Math.Clamp(basic.PhotoConfig.Width, 24, 400);
            basic.PhotoConfig.Height = Math.Clamp(basic.PhotoConfig.Height, 24, 500);
        }
        var originalCustomCount = basic.CustomFields.Count;
        foreach (var field in basic.CustomFields)
        {
            field.Label = Clean(field.Label);
            field.Value = Clean(field.Value);
        }
        basic.CustomFields.RemoveAll(f => string.IsNullOrWhiteSpace(f.Label) && string.IsNullOrWhiteSpace(f.Value));
        changes += originalCustomCount - basic.CustomFields.Count;
        var originalFieldsCount = basic.FieldOrder.Count;
        foreach (var field in basic.FieldOrder) field.Label = Clean(field.Label);
        basic.FieldOrder.RemoveAll(f => string.IsNullOrWhiteSpace(f.Key));
        changes += originalFieldsCount - basic.FieldOrder.Count;

        foreach (var item in doc.Experience)
        {
            item.Company = Clean(item.Company);
            item.Position = Clean(item.Position);
            item.Date = CleanDate(item.Date);
            item.Details = CleanRich(item.Details);
        }
        changes += doc.Experience.RemoveAll(e =>
            string.IsNullOrWhiteSpace(e.Company) && string.IsNullOrWhiteSpace(e.Position) &&
            string.IsNullOrWhiteSpace(e.Date) && string.IsNullOrWhiteSpace(ResumeText.HtmlToPlainText(e.Details)));

        foreach (var item in doc.Projects)
        {
            item.Name = Clean(item.Name);
            item.Role = Clean(item.Role);
            item.Date = CleanDate(item.Date);
            item.Description = CleanRich(item.Description);
            item.Link = Clean(item.Link);
            item.LinkLabel = Clean(item.LinkLabel);
        }
        changes += doc.Projects.RemoveAll(p =>
            string.IsNullOrWhiteSpace(p.Name) && string.IsNullOrWhiteSpace(p.Role) &&
            string.IsNullOrWhiteSpace(p.Date) && string.IsNullOrWhiteSpace(ResumeText.HtmlToPlainText(p.Description)));

        foreach (var item in doc.Education)
        {
            item.School = Clean(item.School);
            item.Major = Clean(item.Major);
            item.Degree = Clean(item.Degree);
            item.StartDate = CleanDate(item.StartDate);
            item.EndDate = CleanDate(item.EndDate);
            item.Gpa = Clean(item.Gpa);
            item.Description = CleanRich(item.Description);
        }
        changes += doc.Education.RemoveAll(e =>
            string.IsNullOrWhiteSpace(e.School) && string.IsNullOrWhiteSpace(e.Major) &&
            string.IsNullOrWhiteSpace(e.Degree) && string.IsNullOrWhiteSpace(ResumeText.HtmlToPlainText(e.Description)));

        foreach (var item in doc.Publications)
        {
            item.Title = Clean(item.Title);
            item.Authors = Clean(item.Authors);
            item.HighlightedAuthor = Clean(item.HighlightedAuthor);
            item.Venue = Clean(item.Venue);
            item.Date = CleanDate(item.Date);
            item.Status = Clean(item.Status).ToLowerInvariant();
            item.Link = Clean(item.Link);
            item.Description = CleanRich(item.Description);
        }
        changes += doc.Publications.RemoveAll(p => !ResumeText.HasPublicationContent(p));

        foreach (var key in doc.CustomData.Keys.ToList())
        {
            var items = doc.CustomData[key];
            foreach (var item in items)
            {
                item.Title = Clean(item.Title);
                item.Subtitle = Clean(item.Subtitle);
                item.DateRange = CleanDate(item.DateRange);
                item.Description = CleanRich(item.Description);
            }
            var before = items.Count;
            items.RemoveAll(i => string.IsNullOrWhiteSpace(i.Title) && string.IsNullOrWhiteSpace(i.Subtitle) &&
                                 string.IsNullOrWhiteSpace(i.DateRange) && string.IsNullOrWhiteSpace(ResumeText.HtmlToPlainText(i.Description)));
            changes += before - items.Count;
            if (items.Count == 0)
            {
                doc.CustomData.Remove(key);
                changes++;
            }
        }

        // Sections that no longer have data are removed from the menu as well.
        var customIds = new HashSet<string>(doc.CustomData.Keys, StringComparer.Ordinal);
        changes += doc.MenuSections.RemoveAll(s =>
            s.Id.StartsWith("custom", StringComparison.OrdinalIgnoreCase) && !customIds.Contains(s.Id));

        var skillLines = ResumeText.ExtractLines(doc.SkillContent);
        var normalizedSkills = CleanRich(doc.SkillContent);
        if (!string.Equals(normalizedSkills, doc.SkillContent, StringComparison.Ordinal))
            doc.SkillContent = string.IsNullOrWhiteSpace(normalizedSkills)
                ? ""
                : $"<div class=\"skill-content\">{ResumeText.ToBulletHtml(skillLines.Select(l => (string?)l.Text))}</div>";
        doc.SelfEvaluationContent = CleanRich(doc.SelfEvaluationContent);

        foreach (var section in doc.MenuSections) section.Title = Clean(section.Title);
        ResumeOperations.EnsureMenuSections(doc, ResumeOperations.DetectLanguage(doc));

        return changes == 0
            ? new ResumeOptimizationResult(false, en ? "Formatting is already clean. Nothing to fix." : "格式已经很规范，无需清理")
            : new ResumeOptimizationResult(true, en ? $"Formatting normalized: cleaned {changes} item(s)." : $"格式已规范：清理了 {changes} 项");
    }

    /// <summary>Trims each section to its most important bullet points without changing typography.</summary>
    public static ResumeOptimizationResult CondenseContent(ResumeDocument doc, string? language = null)
    {
        var en = IsEnglish(language);
        ResumeOperations.NormalizeDocument(doc);
        var removed = CondenseInPlace(doc, 4, 6, 3);
        if (removed == 0)
            return new ResumeOptimizationResult(false, en ? "No redundant bullet points to condense." : "没有可精简的冗余要点");
        ResumeOperations.EnsureMenuSections(doc, ResumeOperations.DetectLanguage(doc));
        return new ResumeOptimizationResult(true, en ? $"Content condensed: removed {removed} bullet point(s)." : $"已精简内容：移除 {removed} 条要点");
    }

    // ---------------------------------------------------------------------
    // Internal helpers
    // ---------------------------------------------------------------------

    private static bool IsEnglish(string? language) =>
        !string.IsNullOrWhiteSpace(language) && language.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;

    private static void FindMinimalT(ResumeDocument doc, Action<double> apply, Func<ResumeDocument, bool> fits)
    {
        double lo = 0, hi = 1;
        for (int i = 0; i < 10; i++)
        {
            var mid = (lo + hi) / 2;
            apply(mid);
            if (fits(doc)) hi = mid;
            else lo = mid;
        }
        apply(hi);
    }

    private static int CondenseInPlace(ResumeDocument doc, int maxBullets, int maxSkills, int maxSelfEval)
    {
        var removed = 0;
        foreach (var item in doc.Experience)
            removed += TrimRich(item.Details, maxBullets, html => item.Details = html);
        foreach (var item in doc.Projects)
            removed += TrimRich(item.Description, maxBullets, html => item.Description = html);
        foreach (var item in doc.Education)
            removed += TrimRich(item.Description, maxBullets, html => item.Description = html);
        foreach (var item in doc.Publications)
            removed += TrimRich(item.Description, maxBullets, html => item.Description = html);
        foreach (var list in doc.CustomData.Values)
            foreach (var item in list)
                removed += TrimRich(item.Description, maxBullets, html => item.Description = html);

        var skillLines = ResumeText.ExtractLines(doc.SkillContent);
        if (skillLines.Count > maxSkills)
        {
            removed += skillLines.Count - maxSkills;
            doc.SkillContent = $"<div class=\"skill-content\">{ResumeText.ToBulletHtml(skillLines.Take(maxSkills).Select(l => (string?)l.Text))}</div>";
        }
        var selfLines = ResumeText.ExtractLines(doc.SelfEvaluationContent);
        if (selfLines.Count > maxSelfEval)
        {
            removed += selfLines.Count - maxSelfEval;
            doc.SelfEvaluationContent = ResumeText.ToBulletHtml(selfLines.Take(maxSelfEval).Select(l => (string?)l.Text));
        }
        return removed;
    }

    private static int TrimRich(string? html, int maxLines, Action<string> assign)
    {
        if (string.IsNullOrWhiteSpace(html)) return 0;
        var lines = ResumeText.ExtractLines(html);
        if (lines.Count <= maxLines) return 0;
        var kept = lines.Take(maxLines).ToList();
        var ordered = kept.Any(l => l.OrderNumber > 0);
        var sb = new StringBuilder();
        sb.Append(ordered ? "<ol>" : "<ul>");
        foreach (var line in kept)
            sb.Append("<li>").Append(ResumeText.EscapeHtml(line.Text)).Append("</li>");
        sb.Append(ordered ? "</ol>" : "</ul>");
        assign(sb.ToString());
        return lines.Count - maxLines;
    }

    private static int RemoveEntriesUntilFit(ResumeDocument doc, Func<ResumeDocument, bool> fits)
    {
        var removed = 0;
        bool Fits() => fits(doc);
        while (!Fits())
        {
            var any = false;
            var experience = doc.Experience.Where(e => e.Visible).ToList();
            if (experience.Count > 1)
            {
                doc.Experience.Remove(experience[^1]);
                removed++;
                any = true;
                if (Fits()) break;
            }
            var projects = doc.Projects.Where(e => e.Visible).ToList();
            if (projects.Count > 1)
            {
                doc.Projects.Remove(projects[^1]);
                removed++;
                any = true;
                if (Fits()) break;
            }
            var education = doc.Education.Where(e => e.Visible).ToList();
            if (education.Count > 1)
            {
                doc.Education.Remove(education[^1]);
                removed++;
                any = true;
                if (Fits()) break;
            }
            foreach (var list in doc.CustomData.Values)
            {
                var visible = list.Where(i => i.Visible).ToList();
                if (visible.Count > 2)
                {
                    list.Remove(visible[^1]);
                    removed++;
                    any = true;
                    break;
                }
            }
            if (any)
            {
                if (Fits()) break;
                continue;
            }
            var publications = doc.Publications.Where(p => p.Visible).ToList();
            if (publications.Count > 1)
            {
                doc.Publications.Remove(publications[^1]);
                removed++;
                continue;
            }
            break;
        }
        return removed;
    }
}
