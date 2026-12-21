using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>Summary information returned by list/update endpoints.</summary>
public sealed record ResumeSummary(
    string Id,
    string Title,
    string Name,
    string TitleLine,
    string TemplateId,
    string UpdatedAt,
    string CreatedAt,
    int Education,
    int Experience,
    int Projects,
    int Publications,
    int CustomSections);

/// <summary>
/// Resume construction, merging and normalisation. Mirrors the logic of magic-resume-mcp
/// so AI clients get the same behaviour while producing files OmniQuill can edit.
/// </summary>
public static class ResumeOperations
{
    public static readonly IReadOnlyList<string> SectionOrder = new[]
    {
        "skills", "experience", "projects", "education", "selfEvaluation", "publications", "certificates",
    };

    private static readonly Dictionary<string, (string Zh, string En, string Icon)> SectionMeta = new()
    {
        ["basic"] = ("基本信息", "Profile", "👤"),
        ["skills"] = ("专业技能", "Skills", "⚡"),
        ["experience"] = ("工作经验", "Experience", "💼"),
        ["projects"] = ("项目经历", "Projects", "🚀"),
        ["education"] = ("教育经历", "Education", "🎓"),
        ["selfEvaluation"] = ("自我评价", "Summary", "💬"),
        ["publications"] = ("发表成果", "Publications", "📄"),
        ["certificates"] = ("证书", "Certificates", "🏅"),
    };

    public static string NewId() => Guid.NewGuid().ToString();

    /// <summary>Repairs null collections/properties that may appear in externally written JSON.</summary>
    public static void NormalizeDocument(ResumeDocument doc)
    {
        doc.Id ??= "";
        doc.Title ??= "";
        doc.CreatedAt ??= "";
        doc.UpdatedAt ??= "";
        doc.TemplateId ??= "classic";
        doc.Basic ??= new BasicInfo();
        doc.Basic.BirthDate ??= "";
        doc.Basic.Name ??= "";
        doc.Basic.Title ??= "";
        doc.Basic.Email ??= "";
        doc.Basic.Phone ??= "";
        doc.Basic.Location ??= "";
        doc.Basic.EmployementStatus ??= "";
        doc.Basic.Photo ??= "";
        doc.Basic.Icons ??= DefaultIcons();
        doc.Basic.PhotoConfig ??= DefaultPhotoConfig();
        if (doc.Basic.PhotoConfig.Width <= 0) doc.Basic.PhotoConfig.Width = 90;
        if (doc.Basic.PhotoConfig.Height <= 0) doc.Basic.PhotoConfig.Height = 120;
        doc.Basic.PhotoConfig.AspectRatio ??= "1:1";
        doc.Basic.PhotoConfig.BorderRadius ??= "none";
        doc.Basic.FieldOrder ??= new List<BasicField>();
        doc.Basic.CustomFields ??= new List<CustomField>();
        doc.Basic.GithubKey ??= "";
        doc.Basic.GithubUseName ??= "";
        doc.Basic.Layout ??= "left";
        doc.Education ??= new List<EducationItem>();
        doc.Experience ??= new List<ExperienceItem>();
        doc.Projects ??= new List<ProjectItem>();
        doc.Publications ??= new List<PublicationItem>();
        doc.Certificates ??= new List<CertificateItem>();
        doc.CustomData ??= new Dictionary<string, List<CustomItem>>();
        foreach (var key in doc.CustomData.Keys.ToList())
            doc.CustomData[key] ??= new List<CustomItem>();
        doc.SkillContent ??= "";
        doc.SelfEvaluationContent ??= "";
        doc.MenuSections ??= new List<MenuSection>();
        doc.ActiveSection ??= "basic";
        doc.GlobalSettings ??= new GlobalSettings();
        if (string.IsNullOrWhiteSpace(doc.GlobalSettings.ThemeColor)) doc.GlobalSettings.ThemeColor = "#000000";
        if (doc.GlobalSettings.BaseFontSize <= 0) doc.GlobalSettings.BaseFontSize = 16;
        if (doc.GlobalSettings.HeaderSize <= 0) doc.GlobalSettings.HeaderSize = 18;
        if (doc.GlobalSettings.SubheaderSize <= 0) doc.GlobalSettings.SubheaderSize = 16;
        if (doc.GlobalSettings.LineHeight <= 0) doc.GlobalSettings.LineHeight = 1.5;
        if (doc.GlobalSettings.PagePadding < 0) doc.GlobalSettings.PagePadding = 32;
        if (doc.GlobalSettings.SectionSpacing < 0) doc.GlobalSettings.SectionSpacing = 10;
        if (doc.GlobalSettings.ParagraphSpacing < 0) doc.GlobalSettings.ParagraphSpacing = 12;
        foreach (var item in doc.Education) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.School ??= ""; item.Major ??= ""; item.Degree ??= ""; item.StartDate ??= ""; item.EndDate ??= ""; item.Gpa ??= ""; item.Description ??= ""; item.Logo ??= ""; }
        foreach (var item in doc.Experience) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.Company ??= ""; item.Position ??= ""; item.Date ??= ""; item.Details ??= ""; item.Logo ??= ""; }
        foreach (var item in doc.Projects) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.Name ??= ""; item.Role ??= ""; item.Date ??= ""; item.Description ??= ""; item.Link ??= ""; item.LinkLabel ??= ""; }
        foreach (var item in doc.Publications) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.Title ??= ""; item.Authors ??= ""; item.HighlightedAuthor ??= ""; item.Venue ??= ""; item.Date ??= ""; item.Status ??= ""; item.Link ??= ""; item.Description ??= ""; }
        foreach (var item in doc.Certificates) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.Url ??= ""; }
        foreach (var list in doc.CustomData.Values)
            foreach (var item in list) { if (string.IsNullOrWhiteSpace(item.Id)) item.Id = NewId(); item.Title ??= ""; item.Subtitle ??= ""; item.DateRange ??= ""; item.Description ??= ""; }
        foreach (var section in doc.MenuSections) { section.Id ??= ""; section.Title ??= ""; section.Icon ??= ""; }
    }

    public static string NowIso() =>
        DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    public static string NormalizeLanguage(string? language) =>
        !string.IsNullOrWhiteSpace(language) && language.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "zh";

    public static bool IsEnglish(string? language) => NormalizeLanguage(language) == "en";

    public static string LocalSectionTitle(string sectionId, string language)
    {
        if (sectionId.StartsWith("custom", StringComparison.OrdinalIgnoreCase))
            return IsEnglish(language) ? "Custom Section" : "自定义模块";
        return SectionMeta.TryGetValue(sectionId, out var meta)
            ? (IsEnglish(language) ? meta.En : meta.Zh)
            : sectionId;
    }

    public static string SectionIcon(string sectionId) =>
        SectionMeta.TryGetValue(sectionId, out var meta) ? meta.Icon : "📌";

    public static string DefaultSectionTitle(string sectionId) => LocalSectionTitle(sectionId, "zh");

    public static Dictionary<string, string> DefaultIcons() => new()
    {
        ["email"] = "Mail",
        ["phone"] = "Phone",
        ["birthDate"] = "CalendarRange",
        ["employementStatus"] = "Briefcase",
        ["location"] = "MapPin",
    };

    public static List<BasicField> DefaultFieldOrder(string language)
    {
        var en = IsEnglish(language);
        return new List<BasicField>
        {
            new() { Id = "1", Key = "name", Label = en ? "Name" : "姓名", Type = "text", Visible = true },
            new() { Id = "2", Key = "title", Label = en ? "Title" : "职位", Type = "text", Visible = true },
            new() { Id = "3", Key = "employementStatus", Label = en ? "Status" : "状态", Type = "text", Visible = true },
            new() { Id = "4", Key = "birthDate", Label = en ? "Birth Date" : "生日", Type = "date", Visible = true },
            new() { Id = "5", Key = "email", Label = en ? "Email" : "邮箱", Type = "text", Visible = true },
            new() { Id = "6", Key = "phone", Label = en ? "Phone" : "电话", Type = "text", Visible = true },
            new() { Id = "7", Key = "location", Label = en ? "Location" : "所在地", Type = "text", Visible = true },
        };
    }

    public static GlobalSettings DefaultGlobalSettings() => new()
    {
        ThemeColor = "#000000",
        BaseFontSize = 16,
        PagePadding = 32,
        ParagraphSpacing = 12,
        LineHeight = 1.5,
        SectionSpacing = 10,
        HeaderSize = 18,
        SubheaderSize = 16,
        UseIconMode = true,
        CenterSubtitle = true,
    };

    public static PhotoConfig DefaultPhotoConfig() => new()
    {
        Width = 90,
        Height = 120,
        AspectRatio = "1:1",
        BorderRadius = "none",
        CustomBorderRadius = 0,
        Visible = true,
    };

    public static MenuSection BasicSection(string language) => new()
    {
        Id = "basic",
        Title = LocalSectionTitle("basic", language),
        Icon = SectionIcon("basic"),
        Enabled = true,
        Order = 0,
    };

    public static ResumeDocument CreateBaseResume(string? language, string? title = null)
    {
        var lang = NormalizeLanguage(language);
        var now = NowIso();
        return new ResumeDocument
        {
            Id = NewId(),
            Title = string.IsNullOrWhiteSpace(title) ? (IsEnglish(lang) ? "New Resume" : "新建简历") : title!.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
            TemplateId = "classic",
            Basic = new BasicInfo
            {
                BirthDate = "",
                Name = "",
                Title = "",
                Email = "",
                Phone = "",
                Location = "",
                Icons = DefaultIcons(),
                EmployementStatus = "",
                Photo = "",
                PhotoConfig = DefaultPhotoConfig(),
                FieldOrder = DefaultFieldOrder(lang),
                CustomFields = new List<CustomField>(),
                GithubKey = "",
                GithubUseName = "",
                GithubContributionsVisible = false,
                Layout = "left",
            },
            Education = new List<EducationItem>(),
            Experience = new List<ExperienceItem>(),
            Projects = new List<ProjectItem>(),
            Publications = new List<PublicationItem>(),
            Certificates = new List<CertificateItem>(),
            CustomData = new Dictionary<string, List<CustomItem>>(),
            SkillContent = "",
            SelfEvaluationContent = "",
            ActiveSection = "basic",
            DraggingProjectId = null,
            MenuSections = new List<MenuSection> { BasicSection(lang) },
            GlobalSettings = DefaultGlobalSettings(),
        };
    }

    public static void ApplyTemplate(ResumeDocument resume, string? templateId, string? themeColor = null)
    {
        var template = ResumeTemplates.Resolve(templateId);
        resume.TemplateId = template.Id;
        var settings = resume.GlobalSettings ??= new GlobalSettings();
        settings.ThemeColor = string.IsNullOrWhiteSpace(themeColor) ? template.Primary : themeColor!.Trim();
        settings.SectionSpacing = template.SectionGap;
        settings.ParagraphSpacing = template.ItemGap;
        settings.PagePadding = template.ContentPadding;
        resume.Basic ??= new BasicInfo();
        resume.Basic.Layout = template.Layout;
    }

    public static string DetectLanguage(ResumeDocument resume)
    {
        var englishTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Profile", "Basic Info", "Skills", "Experience", "Projects", "Education",
            "Summary", "Self Evaluation", "Publications", "Certificates",
        };
        var titles = (resume.MenuSections ?? new List<MenuSection>()).Select(s => Text(s.Title)).Where(t => t.Length > 0).ToList();
        return titles.Any(englishTitles.Contains) ? "en" : "zh";
    }

    public static void ApplyContent(ResumeDocument resume, ResumeContentInput content, string language)
    {
        var existingById = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var item in resume.Education) if (!string.IsNullOrEmpty(item.Id)) existingById[item.Id] = item;
        foreach (var item in resume.Experience) if (!string.IsNullOrEmpty(item.Id)) existingById[item.Id] = item;
        foreach (var item in resume.Projects) if (!string.IsNullOrEmpty(item.Id)) existingById[item.Id] = item;
        foreach (var item in resume.Publications) if (!string.IsNullOrEmpty(item.Id)) existingById[item.Id] = item;

        if (content.Basic != null) resume.Basic = MergeBasic(resume.Basic, content.Basic);

        if (content.Education != null)
        {
            resume.Education = content.Education.Select((entry, index) =>
            {
                var prev = (index < resume.Education.Count ? resume.Education[index] : null) ??
                           (entry.Id != null && existingById.TryGetValue(entry.Id, out var found) ? found as EducationItem : null);
                return ToEducation(entry, prev);
            }).ToList();
        }
        if (content.Experience != null)
        {
            resume.Experience = content.Experience.Select((entry, index) =>
            {
                var prev = (index < resume.Experience.Count ? resume.Experience[index] : null) ??
                           (entry.Id != null && existingById.TryGetValue(entry.Id, out var found) ? found as ExperienceItem : null);
                return ToExperience(entry, prev);
            }).ToList();
        }
        if (content.Projects != null)
        {
            resume.Projects = content.Projects.Select((entry, index) =>
            {
                var prev = (index < resume.Projects.Count ? resume.Projects[index] : null) ??
                           (entry.Id != null && existingById.TryGetValue(entry.Id, out var found) ? found as ProjectItem : null);
                return ToProject(entry, prev);
            }).ToList();
        }
        if (content.Publications != null)
        {
            resume.Publications = content.Publications.Select((entry, index) =>
            {
                var prev = (index < resume.Publications.Count ? resume.Publications[index] : null) ??
                           (entry.Id != null && existingById.TryGetValue(entry.Id, out var found) ? found as PublicationItem : null);
                return ToPublication(entry, prev);
            }).ToList();
        }
        if (content.Skills != null) resume.SkillContent = ResumeText.ToSkillHtml(content.Skills);
        if (content.SelfEvaluation != null) resume.SelfEvaluationContent = ResumeText.ToParagraphHtml(content.SelfEvaluation);

        if (content.CustomSections != null)
        {
            var customData = new Dictionary<string, List<CustomItem>>();
            var existingByTitle = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var section in resume.MenuSections ?? new List<MenuSection>())
            {
                if (IsCustomSectionId(section.Id) && !string.IsNullOrWhiteSpace(section.Title) && !existingByTitle.ContainsKey(section.Title))
                    existingByTitle[section.Title] = section.Id;
            }

            var newMenuSections = (resume.MenuSections ?? new List<MenuSection>())
                .Where(s => !IsCustomSectionId(s.Id))
                .Select(CloneMenuSection)
                .ToList();

            foreach (var section in content.CustomSections)
            {
                var title = ResumeText.Text(section.Title);
                if (title.Length == 0) title = LocalSectionTitle("custom", language);
                string? sectionId = !string.IsNullOrWhiteSpace(section.Id) ? section.Id!.Trim() : null;
                if (sectionId == null && existingByTitle.TryGetValue(title, out var foundId)) sectionId = foundId;
                sectionId ??= "custom-" + NewId()[..8];

                customData[sectionId] = (section.Items ?? new List<CustomItemInput>()).Select(item => new CustomItem
                {
                    Id = !string.IsNullOrWhiteSpace(item.Id) ? item.Id!.Trim() : NewId(),
                    Title = ResumeText.Text(item.Title),
                    Subtitle = ResumeText.Text(item.Subtitle),
                    DateRange = ResumeText.Text(item.DateRange),
                    Description = item.Description != null ? ResumeText.ToBulletHtml(item.Description) : "",
                    Visible = item.Visible ?? true,
                }).ToList();

                newMenuSections.Add(new MenuSection
                {
                    Id = sectionId,
                    Title = title,
                    Icon = "📌",
                    Enabled = true,
                    Order = newMenuSections.Count,
                });
            }

            resume.CustomData = customData;
            resume.MenuSections = newMenuSections;
        }

        if (content.GlobalSettings != null)
        {
            MergeGlobalSettings(resume.GlobalSettings ??= new GlobalSettings(), content.GlobalSettings);
        }

        if (content.MenuSections != null)
        {
            resume.MenuSections = NormalizeMenuSections(content.MenuSections, language);
        }

        resume.MenuSections = EnsureMenuSections(resume, language);

        if (!string.IsNullOrWhiteSpace(content.ActiveSection)) resume.ActiveSection = content.ActiveSection!.Trim();
        else if (string.IsNullOrWhiteSpace(resume.ActiveSection)) resume.ActiveSection = "basic";
    }

    private static bool IsCustomSectionId(string? id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return id.StartsWith("custom", StringComparison.OrdinalIgnoreCase);
    }

    private static MenuSection CloneMenuSection(MenuSection section) => new()
    {
        Id = section.Id,
        Title = section.Title,
        Icon = section.Icon,
        Enabled = section.Enabled,
        Order = section.Order,
    };

    public static string Text(string? value) => ResumeText.Text(value);

    public static BasicInfo MergeBasic(BasicInfo existingBasic, BasicInput incoming)
    {
        var basic = existingBasic ?? new BasicInfo();
        if (incoming.Name != null) basic.Name = incoming.Name.Trim();
        if (incoming.Title != null) basic.Title = incoming.Title.Trim();
        if (incoming.Email != null) basic.Email = incoming.Email.Trim();
        if (incoming.Phone != null) basic.Phone = incoming.Phone.Trim();
        if (incoming.Location != null) basic.Location = incoming.Location.Trim();
        if (incoming.BirthDate != null) basic.BirthDate = incoming.BirthDate.Trim();
        if (incoming.EmployementStatus != null) basic.EmployementStatus = incoming.EmployementStatus.Trim();
        if (incoming.EmailUnderline != null) basic.EmailUnderline = incoming.EmailUnderline;
        if (incoming.Layout != null) basic.Layout = incoming.Layout.Trim();

        var icons = new Dictionary<string, string>(DefaultIcons());
        foreach (var kv in basic.Icons ?? new Dictionary<string, string>()) icons[kv.Key] = kv.Value;
        if (incoming.Icons != null)
            foreach (var kv in incoming.Icons) icons[kv.Key] = kv.Value;
        basic.Icons = icons;

        basic.PhotoConfig = MergePhotoConfig(basic.PhotoConfig ?? DefaultPhotoConfig(), incoming.PhotoConfig);

        if (incoming.FieldOrder != null)
            basic.FieldOrder = incoming.FieldOrder;

        if (incoming.CustomFields != null)
        {
            basic.CustomFields = incoming.CustomFields.Select(field => new CustomField
            {
                Id = !string.IsNullOrWhiteSpace(field.Id) ? field.Id!.Trim() : NewId(),
                Label = ResumeText.Text(field.Label),
                Value = ResumeText.Text(field.Value),
                Icon = string.IsNullOrWhiteSpace(field.Icon) ? "Globe" : field.Icon!.Trim(),
                Visible = field.Visible ?? true,
                Custom = true,
                DisplayLabel = field.DisplayLabel,
            }).ToList();
        }

        if (incoming.Photo != null) basic.Photo = incoming.Photo.Trim();
        if (incoming.GithubKey != null) basic.GithubKey = incoming.GithubKey;
        if (incoming.GithubUseName != null) basic.GithubUseName = incoming.GithubUseName;
        if (incoming.GithubContributionsVisible != null) basic.GithubContributionsVisible = incoming.GithubContributionsVisible.Value;
        return basic;
    }

    public static PhotoConfig MergePhotoConfig(PhotoConfig existing, PhotoConfigInput? incoming)
    {
        if (incoming == null) return existing;
        if (incoming.Width != null) existing.Width = incoming.Width.Value;
        if (incoming.Height != null) existing.Height = incoming.Height.Value;
        if (incoming.AspectRatio != null) existing.AspectRatio = incoming.AspectRatio;
        if (incoming.BorderRadius != null) existing.BorderRadius = incoming.BorderRadius;
        if (incoming.CustomBorderRadius != null) existing.CustomBorderRadius = incoming.CustomBorderRadius.Value;
        if (incoming.Visible != null) existing.Visible = incoming.Visible;
        return existing;
    }

    private static EducationItem ToEducation(EducationInput entry, EducationItem? previous) => new()
    {
        Id = !string.IsNullOrWhiteSpace(entry.Id) ? entry.Id!.Trim() : previous?.Id ?? NewId(),
        School = ResumeText.Text(entry.School ?? previous?.School ?? ""),
        Major = ResumeText.Text(entry.Major ?? previous?.Major ?? ""),
        Degree = ResumeText.Text(entry.Degree ?? previous?.Degree ?? ""),
        StartDate = ResumeText.Text(entry.StartDate ?? previous?.StartDate ?? ""),
        EndDate = ResumeText.Text(entry.EndDate ?? previous?.EndDate ?? ""),
        Gpa = ResumeText.Text(entry.Gpa ?? previous?.Gpa ?? ""),
        Description = entry.Description != null ? ResumeText.ToBulletHtml(entry.Description) : previous?.Description ?? "",
        Visible = entry.Visible ?? previous?.Visible ?? true,
        Logo = entry.Logo != null ? entry.Logo : previous?.Logo ?? "",
        LogoConfig = entry.LogoConfig != null
            ? MergePhotoConfig(previous?.LogoConfig ?? new PhotoConfig(), entry.LogoConfig)
            : previous?.LogoConfig,
    };

    private static ExperienceItem ToExperience(ExperienceInput entry, ExperienceItem? previous) => new()
    {
        Id = !string.IsNullOrWhiteSpace(entry.Id) ? entry.Id!.Trim() : previous?.Id ?? NewId(),
        Company = ResumeText.Text(entry.Company ?? previous?.Company ?? ""),
        Position = ResumeText.Text(entry.Position ?? previous?.Position ?? ""),
        Date = ResumeText.Text(entry.Date ?? previous?.Date ?? ""),
        Details = entry.Details != null ? ResumeText.ToBulletHtml(entry.Details) : previous?.Details ?? "",
        Visible = entry.Visible ?? previous?.Visible ?? true,
        Logo = entry.Logo != null ? entry.Logo : previous?.Logo ?? "",
        LogoConfig = entry.LogoConfig != null
            ? MergePhotoConfig(previous?.LogoConfig ?? new PhotoConfig(), entry.LogoConfig)
            : previous?.LogoConfig,
    };

    private static ProjectItem ToProject(ProjectInput entry, ProjectItem? previous) => new()
    {
        Id = !string.IsNullOrWhiteSpace(entry.Id) ? entry.Id!.Trim() : previous?.Id ?? NewId(),
        Name = ResumeText.Text(entry.Name ?? previous?.Name ?? ""),
        Role = ResumeText.Text(entry.Role ?? previous?.Role ?? ""),
        Date = ResumeText.Text(entry.Date ?? previous?.Date ?? ""),
        Description = entry.Description != null ? ResumeText.ToBulletHtml(entry.Description) : previous?.Description ?? "",
        Visible = entry.Visible ?? previous?.Visible ?? true,
        Link = ResumeText.Text(entry.Link ?? previous?.Link ?? ""),
        LinkLabel = ResumeText.Text(entry.LinkLabel ?? previous?.LinkLabel ?? ""),
    };

    private static PublicationItem ToPublication(PublicationInput entry, PublicationItem? previous) => new()
    {
        Id = !string.IsNullOrWhiteSpace(entry.Id) ? entry.Id!.Trim() : previous?.Id ?? NewId(),
        Title = ResumeText.Text(entry.Title ?? previous?.Title ?? ""),
        Authors = ResumeText.Text(entry.Authors ?? previous?.Authors ?? ""),
        HighlightedAuthor = ResumeText.Text(entry.HighlightedAuthor ?? previous?.HighlightedAuthor ?? ""),
        Venue = ResumeText.Text(entry.Venue ?? previous?.Venue ?? ""),
        Date = ResumeText.Text(entry.Date ?? previous?.Date ?? ""),
        Status = ResumeText.Text(entry.Status ?? previous?.Status ?? ""),
        Link = ResumeText.Text(entry.Link ?? previous?.Link ?? ""),
        Description = entry.Description != null ? ResumeText.ToBulletHtml(entry.Description) : previous?.Description ?? "",
        Visible = entry.Visible ?? previous?.Visible ?? true,
    };

    public static List<MenuSection> NormalizeMenuSections(IEnumerable<MenuSectionInput> sections, string language)
    {
        var normalized = new List<MenuSection>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        normalized.Add(BasicSection(language));
        seen.Add("basic");
        foreach (var section in sections)
        {
            if (section == null || string.IsNullOrWhiteSpace(section.Id) || section.Id == "basic" || seen.Contains(section.Id)) continue;
            seen.Add(section.Id);
            normalized.Add(new MenuSection
            {
                Id = section.Id!.Trim(),
                Title = ResumeText.Text(section.Title).Length > 0 ? ResumeText.Text(section.Title) : LocalSectionTitle(section.Id, language),
                Icon = string.IsNullOrWhiteSpace(section.Icon) ? SectionIcon(section.Id) : section.Icon!,
                Enabled = section.Enabled ?? true,
                Order = normalized.Count,
            });
        }
        return normalized;
    }

    public static List<MenuSection> EnsureMenuSections(ResumeDocument resume, string language)
    {
        var existing = resume.MenuSections ?? new List<MenuSection>();
        var byId = new Dictionary<string, MenuSection>(StringComparer.Ordinal);
        foreach (var section in existing)
        {
            if (!string.IsNullOrEmpty(section.Id) && !byId.ContainsKey(section.Id)) byId[section.Id] = section;
        }

        var has = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            ["skills"] = !string.IsNullOrWhiteSpace(resume.SkillContent),
            ["experience"] = resume.Experience.Count > 0,
            ["projects"] = resume.Projects.Count > 0,
            ["education"] = resume.Education.Count > 0,
            ["selfEvaluation"] = !string.IsNullOrWhiteSpace(resume.SelfEvaluationContent),
            ["publications"] = resume.Publications.Count > 0,
            ["certificates"] = resume.Certificates.Count > 0,
        };

        var result = new List<MenuSection>();
        var basic = byId.TryGetValue("basic", out var existingBasic) ? existingBasic : BasicSection(language);
        result.Add(new MenuSection
        {
            Id = "basic",
            Title = ResumeText.Text(basic.Title).Length > 0 ? ResumeText.Text(basic.Title) : LocalSectionTitle("basic", language),
            Icon = string.IsNullOrWhiteSpace(basic.Icon) ? SectionIcon("basic") : basic.Icon,
            Enabled = basic.Enabled,
            Order = 0,
        });
        byId.Remove("basic");

        // Keep the existing section order (user may have reordered sections in the UI).
        foreach (var section in existing)
        {
            if (string.IsNullOrEmpty(section.Id) || section.Id == "basic" || result.Any(r => r.Id == section.Id)) continue;
            result.Add(new MenuSection
            {
                Id = section.Id,
                Title = ResumeText.Text(section.Title).Length > 0 ? ResumeText.Text(section.Title) : LocalSectionTitle(section.Id, language),
                Icon = string.IsNullOrWhiteSpace(section.Icon) ? SectionIcon(section.Id) : section.Icon,
                Enabled = section.Enabled,
                Order = result.Count,
            });
            byId.Remove(section.Id);
        }

        // Append built-in sections that have content but no menu entry yet.
        foreach (var sectionId in SectionOrder)
        {
            if (result.Any(r => r.Id == sectionId)) continue;
            if (!has.GetValueOrDefault(sectionId)) continue;
            result.Add(new MenuSection
            {
                Id = sectionId,
                Title = LocalSectionTitle(sectionId, language),
                Icon = SectionIcon(sectionId),
                Enabled = true,
                Order = result.Count,
            });
            byId.Remove(sectionId);
        }

        // Append custom data sections that have no menu entry yet.
        foreach (var dataKey in resume.CustomData.Keys)
        {
            if (result.Any(r => r.Id == dataKey)) continue;
            byId.TryGetValue(dataKey, out var section);
            result.Add(new MenuSection
            {
                Id = dataKey,
                Title = ResumeText.Text(section?.Title).Length > 0 ? ResumeText.Text(section!.Title) : LocalSectionTitle("custom", language),
                Icon = string.IsNullOrWhiteSpace(section?.Icon) ? "📌" : section!.Icon,
                Enabled = section?.Enabled ?? true,
                Order = result.Count,
            });
            byId.Remove(dataKey);
        }

        for (int i = 0; i < result.Count; i++) result[i].Order = i;
        resume.MenuSections = result;
        return result;
    }

    private static void MergeGlobalSettings(GlobalSettings target, JsonObject incoming)
    {
        var node = JsonSerializer.SerializeToNode(target, ResumeJson.Options) as JsonObject ?? new JsonObject();
        foreach (var kv in incoming)
        {
            if (string.IsNullOrEmpty(kv.Key) || kv.Value == null) continue;
            var key = char.ToLowerInvariant(kv.Key[0]) + kv.Key[1..];
            node[key] = kv.Value.DeepClone();
        }
        var merged = node.Deserialize<GlobalSettings>(ResumeJson.Options);
        if (merged == null) return;
        target.ThemeColor = merged.ThemeColor;
        target.FontFamily = merged.FontFamily;
        target.BaseFontSize = merged.BaseFontSize;
        target.PagePadding = merged.PagePadding;
        target.ParagraphSpacing = merged.ParagraphSpacing;
        target.LineHeight = merged.LineHeight;
        target.SectionSpacing = merged.SectionSpacing;
        target.HeaderSize = merged.HeaderSize;
        target.SubheaderSize = merged.SubheaderSize;
        target.UseIconMode = merged.UseIconMode;
        target.CenterSubtitle = merged.CenterSubtitle;
        target.FlexibleHeaderLayout = merged.FlexibleHeaderLayout;
        target.AutoOnePage = merged.AutoOnePage;
        target.DateFormat = merged.DateFormat;
        target.Extra = merged.Extra;
    }

    public static ResumeSummary GetSummary(ResumeDocument resume) => new(
        resume.Id,
        resume.Title,
        resume.Basic?.Name ?? "",
        resume.Basic?.Title ?? "",
        ResumeTemplates.Resolve(resume.TemplateId).Id,
        resume.UpdatedAt,
        resume.CreatedAt,
        resume.Education?.Count ?? 0,
        resume.Experience?.Count ?? 0,
        resume.Projects?.Count ?? 0,
        resume.Publications?.Count ?? 0,
        resume.CustomData?.Count ?? 0);
}
