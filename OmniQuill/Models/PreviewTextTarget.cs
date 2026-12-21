namespace OmniQuill.Models;

/// <summary>Identifies an editable text element in the WYSIWYG resume preview.</summary>
public sealed class PreviewTextTarget
{
    /// <summary>
    /// Field identifier: name, headline, contact:&lt;key&gt;, custom:&lt;id&gt;:value, sectionTitle,
    /// skills, selfEvaluation, company, position, date, details, ...
    /// </summary>
    public string Field { get; init; } = "";

    /// <summary>Section id for entry-level fields (experience, projects, education, publications or custom-*).</summary>
    public string? SectionId { get; init; }

    /// <summary>Entry id for entry-level fields.</summary>
    public string? ItemId { get; init; }

    /// <summary>Current editable value (plain text; multi-line for rich text fields).</summary>
    public string Text { get; init; } = "";

    public bool Multiline { get; init; }
}
