namespace OmniQuill.Resume;

/// <summary>Visual metadata for one resume template (mirrors Magic Resume's template configs).</summary>
public sealed record ResumeTemplateInfo(
    string Id,
    string NameZh,
    string NameEn,
    string DescriptionZh,
    string DescriptionEn,
    string Primary,
    string Secondary,
    string Background,
    string TextColor,
    string Layout,
    double SectionGap,
    double ItemGap,
    double ContentPadding)
{
    public string DisplayName(string? language) =>
        IsEnglish(language) ? NameEn : NameZh;

    public string Description(string? language) =>
        IsEnglish(language) ? DescriptionEn : DescriptionZh;

    private static bool IsEnglish(string? language) =>
        !string.IsNullOrEmpty(language) && language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
}

/// <summary>The nine built-in resume templates ported from Magic Resume.</summary>
public static class ResumeTemplates
{
    public static readonly IReadOnlyList<ResumeTemplateInfo> All = new List<ResumeTemplateInfo>
    {
        new("classic", "经典模板", "Classic",
            "传统简约的经典样式，适合大多数求职场景", "Traditional, clean and professional — fits most roles.",
            "#000000", "#4b5563", "#ffffff", "#212529", "left", 16, 12, 32),
        new("modern", "现代双栏", "Modern",
            "现代双栏布局，侧边栏使用主题色，突出个人信息", "Two-column layout with a theme-coloured sidebar.",
            "#000000", "#6b7280", "#ffffff", "#212529", "center", 8, 4, 0),
        new("left-right", "左右分栏", "Left-Right",
            "模块侧边栏配色，突出主题色", "Section bars tinted with the theme colour.",
            "#000000", "#9ca3af", "#ffffff", "#212529", "left", 24, 16, 32),
        new("timeline", "时间线风格", "Timeline",
            "时间线布局，突出经历的时间顺序", "Timeline markers emphasising career progression.",
            "#18181b", "#64748b", "#ffffff", "#212529", "left", 1, 12, 24),
        new("minimalist", "极简模板", "Minimalist",
            "干净利落的极简排版，突出重点", "Minimal, restrained and easy to scan.",
            "#171717", "#737373", "#ffffff", "#171717", "center", 32, 24, 40),
        new("elegant", "优雅模板", "Elegant",
            "居中标题与高级感分隔线", "Centred headings with refined divider lines.",
            "#18181b", "#71717a", "#ffffff", "#27272a", "center", 28, 18, 32),
        new("creative", "创意模板", "Creative",
            "视觉更活泼，顶部彩色标题区", "A bold coloured header block with rounded corners.",
            "#18181b", "#64748b", "#ffffff", "#1e293b", "left", 16, 16, 14),
        new("editorial", "杂志编辑", "Editorial",
            "高端化杂志模板，大标题和留白，适合学术研究、艺术设计、高端职位", "Editorial magazine style with generous whitespace.",
            "#000000", "#666666", "#FFFFFF", "#1a1a1a", "left", 32, 16, 36),
        new("swiss", "瑞士学院", "Swiss",
            "瑞士国际主义排版，强调对比与几何色块", "Swiss typography with strong contrast and geometric accents.",
            "#0f172a", "#64748b", "#ffffff", "#0f172a", "left", 36, 20, 36),
    };

    public static ResumeTemplateInfo Resolve(string? templateId)
    {
        if (!string.IsNullOrWhiteSpace(templateId))
        {
            var match = All.FirstOrDefault(t => string.Equals(t.Id, templateId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return All[0];
    }

    public static bool Exists(string? templateId) =>
        !string.IsNullOrWhiteSpace(templateId) &&
        All.Any(t => string.Equals(t.Id, templateId.Trim(), StringComparison.OrdinalIgnoreCase));
}
