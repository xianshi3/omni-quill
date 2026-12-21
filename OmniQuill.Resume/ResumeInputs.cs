using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>Reads either a JSON string or a JSON array of strings into <see cref="TextOrList"/>.</summary>
public sealed class TextOrListConverter : JsonConverter<TextOrList?>
{
    public override TextOrList? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String) return TextOrList.FromText(reader.GetString());
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var items = new List<string>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    var value = reader.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) items.Add(value.Trim());
                }
                else if (reader.TokenType == JsonTokenType.Number)
                {
                    items.Add(System.Text.Encoding.UTF8.GetString(reader.ValueSpan));
                }
                else
                {
                    reader.Skip();
                }
            }
            return new TextOrList { IsList = true, Items = items };
        }
        throw new JsonException("Expected a string or an array of strings.");
    }

    public override void Write(Utf8JsonWriter writer, TextOrList? value, JsonSerializerOptions options)
    {
        if (value == null) { writer.WriteNullValue(); return; }
        if (value.IsList)
        {
            writer.WriteStartArray();
            foreach (var item in value.Items) writer.WriteStringValue(item);
            writer.WriteEndArray();
        }
        else
        {
            writer.WriteStringValue(value.RawText ?? "");
        }
    }
}

public sealed class CustomFieldInput
{
    public string? Id { get; set; }
    public string? Label { get; set; }
    public string? Value { get; set; }
    public string? Icon { get; set; }
    public bool? Visible { get; set; }
    public bool? DisplayLabel { get; set; }
}

public sealed class PhotoConfigInput
{
    public double? Width { get; set; }
    public double? Height { get; set; }
    public string? AspectRatio { get; set; }
    public string? BorderRadius { get; set; }
    public double? CustomBorderRadius { get; set; }
    public bool? Visible { get; set; }
}

public sealed class BasicInput
{
    public string? Name { get; set; }
    public string? Title { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Location { get; set; }
    public string? BirthDate { get; set; }
    public string? EmployementStatus { get; set; }
    public bool? EmailUnderline { get; set; }
    public string? Photo { get; set; }
    public PhotoConfigInput? PhotoConfig { get; set; }
    public List<BasicField>? FieldOrder { get; set; }
    public List<CustomFieldInput>? CustomFields { get; set; }
    public Dictionary<string, string>? Icons { get; set; }
    public string? Layout { get; set; }
    public string? GithubKey { get; set; }
    public string? GithubUseName { get; set; }
    public bool? GithubContributionsVisible { get; set; }
}

public sealed class EducationInput
{
    public string? Id { get; set; }
    public string? School { get; set; }
    public string? Major { get; set; }
    public string? Degree { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public string? Gpa { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Description { get; set; }
    public bool? Visible { get; set; }
    public string? Logo { get; set; }
    public PhotoConfigInput? LogoConfig { get; set; }
}

public sealed class ExperienceInput
{
    public string? Id { get; set; }
    public string? Company { get; set; }
    public string? Position { get; set; }
    public string? Date { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Details { get; set; }
    public bool? Visible { get; set; }
    public string? Logo { get; set; }
    public PhotoConfigInput? LogoConfig { get; set; }
}

public sealed class ProjectInput
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Role { get; set; }
    public string? Date { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Description { get; set; }
    public bool? Visible { get; set; }
    public string? Link { get; set; }
    public string? LinkLabel { get; set; }
}

public sealed class PublicationInput
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Authors { get; set; }
    public string? HighlightedAuthor { get; set; }
    public string? Venue { get; set; }
    public string? Date { get; set; }
    public string? Status { get; set; }
    public string? Link { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Description { get; set; }
    public bool? Visible { get; set; }
}

public sealed class CustomItemInput
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Subtitle { get; set; }
    public string? DateRange { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Description { get; set; }
    public bool? Visible { get; set; }
}

public sealed class CustomSectionInput
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public List<CustomItemInput>? Items { get; set; }
}

public sealed class MenuSectionInput
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Icon { get; set; }
    public bool? Enabled { get; set; }
}

/// <summary>
/// Structured content accepted by create_resume / update_resume (same shape as magic-resume-mcp).
/// Null properties mean "omitted, keep the existing value"; empty strings clear fields.
/// </summary>
public sealed class ResumeContentInput
{
    public string? Title { get; set; }
    public string? Language { get; set; }
    public string? TemplateId { get; set; }
    public string? ThemeColor { get; set; }
    public BasicInput? Basic { get; set; }
    public List<EducationInput>? Education { get; set; }
    public List<ExperienceInput>? Experience { get; set; }
    public List<ProjectInput>? Projects { get; set; }
    public List<PublicationInput>? Publications { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? Skills { get; set; }
    [JsonConverter(typeof(TextOrListConverter))]
    public TextOrList? SelfEvaluation { get; set; }
    public List<CustomSectionInput>? CustomSections { get; set; }
    public List<MenuSectionInput>? MenuSections { get; set; }
    public JsonObject? GlobalSettings { get; set; }
    public string? ActiveSection { get; set; }

    public static ResumeContentInput FromJson(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
            ? JsonSerializer.Deserialize<ResumeContentInput>(element.GetRawText(), ResumeJson.Options) ?? new ResumeContentInput()
            : new ResumeContentInput();

    public static ResumeContentInput FromJson(string json) =>
        JsonSerializer.Deserialize<ResumeContentInput>(json, ResumeJson.Options) ?? new ResumeContentInput();
}
