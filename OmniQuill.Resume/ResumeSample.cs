using System.IO;
using System.Reflection;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

/// <summary>
/// Built-in sample resume content. Used to seed a ready-to-edit “测试简历” the first
/// time OmniQuill opens a resume folder that has no sample yet.
/// </summary>
public static class ResumeSample
{
    public const string ZhSampleId = "omniquill-sample-zh";
    public const string EnSampleId = "omniquill-sample-en";
    private const string MarkerFileName = ".sample-seeded";

    public static ResumeDocument Create(string? language = "zh")
    {
        var lang = ResumeOperations.NormalizeLanguage(language);
        var isEn = lang == "en";
        var resourceName = isEn
            ? "OmniQuill.Resume.Resources.sample-resume-en.json"
            : "OmniQuill.Resume.Resources.sample-resume-zh.json";
        var assembly = typeof(ResumeSample).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing sample resume resource: {resourceName}");
        using var reader = new StreamReader(stream);
        var document = ResumeJson.Deserialize(reader.ReadToEnd())
            ?? throw new InvalidOperationException("Failed to parse the built-in sample resume.");

        document.Id = isEn ? EnSampleId : ZhSampleId;
        document.TemplateId = "classic";
        var now = ResumeOperations.NowIso();
        document.CreatedAt = now;
        document.UpdatedAt = now;
        ResumeOperations.NormalizeDocument(document);
        ResumeOperations.EnsureMenuSections(document, lang);
        return document;
    }

    /// <summary>
    /// Seeds the built-in test resume once per data folder (controlled by a marker file).
    /// Returns the seeded document, or null when seeding was skipped or failed.
    /// </summary>
    public static ResumeDocument? EnsureSeeded(ResumeStore store, string? language = null)
    {
        try
        {
            store.EnsureDirectory();
            var marker = Path.Combine(store.DataDir, MarkerFileName);
            if (File.Exists(marker)) return null;

            var existing = store.ReadAll();
            if (existing.Any(r => r.Document.Id is ZhSampleId or EnSampleId))
            {
                File.WriteAllText(marker, ResumeOperations.NowIso());
                return null;
            }

            var sample = Create(language);
            store.Save(sample);
            File.WriteAllText(marker, ResumeOperations.NowIso());
            return sample;
        }
        catch
        {
            return null;
        }
    }
}
