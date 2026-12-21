using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>Central System.Text.Json configuration for resume files.</summary>
public static class ResumeJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string Serialize(ResumeDocument resume) =>
        JsonSerializer.Serialize(resume, Options);

    public static ResumeDocument? Deserialize(string json) =>
        JsonSerializer.Deserialize<ResumeDocument>(json, Options);

    /// <summary>Deep-clones a resume through JSON serialization.</summary>
    public static ResumeDocument Clone(ResumeDocument resume) =>
        Deserialize(Serialize(resume)) ?? throw new InvalidOperationException("Failed to clone resume.");
}
