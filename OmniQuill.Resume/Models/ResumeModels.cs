using System.Text.Json;
using System.Text.Json.Serialization;

namespace OmniQuill.Resume.Models;

/// <summary>
/// A resume document using the same JSON shape as Magic Resume files.
/// Unknown properties are preserved in <see cref="Extra"/> so files round-trip cleanly.
/// </summary>
public sealed class ResumeDocument
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public string? TemplateId { get; set; } = "classic";
    public BasicInfo Basic { get; set; } = new();
    public List<EducationItem> Education { get; set; } = new();
    public List<ExperienceItem> Experience { get; set; } = new();
    public List<ProjectItem> Projects { get; set; } = new();
    public List<PublicationItem> Publications { get; set; } = new();
    public List<CertificateItem> Certificates { get; set; } = new();
    public Dictionary<string, List<CustomItem>> CustomData { get; set; } = new();
    public string SkillContent { get; set; } = "";
    public string SelfEvaluationContent { get; set; } = "";
    public string ActiveSection { get; set; } = "basic";
    public string? DraggingProjectId { get; set; }
    public List<MenuSection> MenuSections { get; set; } = new();
    public GlobalSettings GlobalSettings { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Basic header information and contact fields.</summary>
public sealed class BasicInfo
{
    public string BirthDate { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Email { get; set; } = "";
    public bool? EmailUnderline { get; set; }
    public string Phone { get; set; } = "";
    public string Location { get; set; } = "";
    public Dictionary<string, string> Icons { get; set; } = new();
    public string EmployementStatus { get; set; } = "";
    public string Photo { get; set; } = "";
    public PhotoConfig PhotoConfig { get; set; } = new();
    public List<BasicField> FieldOrder { get; set; } = new();
    public List<CustomField> CustomFields { get; set; } = new();
    public string GithubKey { get; set; } = "";
    public string GithubUseName { get; set; } = "";
    public bool GithubContributionsVisible { get; set; }
    public string? Layout { get; set; } = "left";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Size and shape options for the photo or a section logo.</summary>
public sealed class PhotoConfig
{
    public double Width { get; set; } = 90;
    public double Height { get; set; } = 120;
    public string AspectRatio { get; set; } = "1:1";
    public string BorderRadius { get; set; } = "none";
    public double CustomBorderRadius { get; set; }
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public bool? Visible { get; set; } = true;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Describes ordering and visibility of a built-in basic field.</summary>
public sealed class BasicField
{
    public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Type { get; set; } = "text";
    public bool? Visible { get; set; } = true;
    public bool? Custom { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A user-defined contact field such as GitHub or personal website.</summary>
public sealed class CustomField
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string? Icon { get; set; } = "Globe";
    public bool Visible { get; set; } = true;
    public bool Custom { get; set; } = true;
    public bool? DisplayLabel { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class EducationItem
{
    public string Id { get; set; } = "";
    public string School { get; set; } = "";
    public string Major { get; set; } = "";
    public string Degree { get; set; } = "";
    public string StartDate { get; set; } = "";
    public string EndDate { get; set; } = "";
    public string Gpa { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string Logo { get; set; } = "";
    public PhotoConfig? LogoConfig { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class ExperienceItem
{
    public string Id { get; set; } = "";
    public string Company { get; set; } = "";
    public string Position { get; set; } = "";
    public string Date { get; set; } = "";
    public string Details { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string Logo { get; set; } = "";
    public PhotoConfig? LogoConfig { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class ProjectItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string Date { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string Link { get; set; } = "";
    public string LinkLabel { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class PublicationItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Authors { get; set; } = "";
    public string HighlightedAuthor { get; set; } = "";
    public string Venue { get; set; } = "";
    public string Date { get; set; } = "";
    public string Status { get; set; } = "";
    public string Link { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Visible { get; set; } = true;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class CertificateItem
{
    public string Id { get; set; } = "";
    public string Url { get; set; } = "";
    public double Width { get; set; } = 100;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class CustomItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string DateRange { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Visible { get; set; } = true;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class MenuSection
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Icon { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int Order { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Template typography and spacing settings.</summary>
public sealed class GlobalSettings
{
    public string ThemeColor { get; set; } = "#000000";
    public string? FontFamily { get; set; }
    public double BaseFontSize { get; set; } = 16;
    public double PagePadding { get; set; } = 32;
    public double ParagraphSpacing { get; set; } = 12;
    public double LineHeight { get; set; } = 1.5;
    public double SectionSpacing { get; set; } = 10;
    public double HeaderSize { get; set; } = 18;
    public double SubheaderSize { get; set; } = 16;
    public bool UseIconMode { get; set; } = true;
    public bool CenterSubtitle { get; set; } = true;
    public bool? FlexibleHeaderLayout { get; set; }
    public bool? AutoOnePage { get; set; }
    public string? DateFormat { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
