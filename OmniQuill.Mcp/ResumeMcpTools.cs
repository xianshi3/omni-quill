using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using OmniQuill.Resume;
using OmniQuill.Resume.Models;

namespace OmniQuill.Mcp;

internal sealed record ToolCallResult(string Text, bool IsError)
{
    public static ToolCallResult Ok(string text) => new(text, false);
    public static ToolCallResult Error(string text) => new(text, true);
}

internal sealed class ResumeMcpTools
{
    private static readonly JsonSerializerOptions OutputJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly ResumeStore _store;

    public ResumeMcpTools(ResumeStore store) => _store = store;

    // ---------------------------------------------------------------------
    // Tool definitions
    // ---------------------------------------------------------------------

    public JsonArray BuildToolList()
    {
        var tools = new JsonArray();
        void Add(string name, string description, Dictionary<string, object?> inputSchema)
        {
            tools.Add(new JsonObject
            {
                ["name"] = name,
                ["description"] = description,
                ["inputSchema"] = JsonSerializer.SerializeToNode(inputSchema, OutputJson),
            });
        }

        Add("get_resume_schema",
            "Return the OmniQuill resume JSON field reference, templates, and a complete example. Read this before creating or updating a resume so you know the supported fields.",
            Schema.Obj(new Dictionary<string, object?>()));

        Add("list_resumes",
            "List all resumes in the shared OmniQuill resume folder with their ids, titles, names, updatedAt, and section counts.",
            Schema.Obj(new Dictionary<string, object?>()));

        Add("get_resume",
            "Read one complete resume by id or exact title. Returns the same JSON structure OmniQuill stores.",
            Schema.Obj(new Dictionary<string, object?>
            {
                ["id"] = Schema.Str("Resume id."),
                ["title"] = Schema.Str("Resume title (exact match)."),
            }));

        var contentShape = BuildContentShape();
        var createProps = new Dictionary<string, object?>
        {
            ["title"] = Schema.Str("Resume title. Also used as the JSON file name."),
        };
        foreach (var kv in contentShape) createProps[kv.Key] = kv.Value;
        Add("create_resume",
            "Create a new resume in OmniQuill. Pass structured content (arrays of strings for bullets). The server fills ids, timestamps, template styling, and menu sections.",
            Schema.Obj(createProps));

        var updateProps = new Dictionary<string, object?>
        {
            ["id"] = Schema.Str("Resume id to update."),
            ["title"] = Schema.Str("Existing resume title (exact match), used when id is omitted."),
            ["newTitle"] = Schema.Str("New resume title, if you want to rename it."),
        };
        foreach (var kv in contentShape) updateProps[kv.Key] = kv.Value;
        Add("update_resume",
            "Update an existing resume by id or exact title. Omitted fields are preserved. Arrays replace the whole section. Use newTitle to rename the resume.",
            Schema.Obj(updateProps));

        Add("delete_resume",
            "Delete a resume by id or exact title. The JSON file is removed from the shared resume folder.",
            Schema.Obj(new Dictionary<string, object?>
            {
                ["id"] = Schema.Str("Resume id."),
                ["title"] = Schema.Str("Resume title (exact match)."),
            }));

        Add("render_resume_markdown",
            "Render a resume as Markdown (titles, sections, bullet points) for review or sharing.",
            Schema.Obj(new Dictionary<string, object?>
            {
                ["id"] = Schema.Str("Resume id."),
                ["title"] = Schema.Str("Resume title (exact match)."),
                ["locale"] = Schema.Enum(new[] { "zh", "en" }, "Label language; detected from the resume when omitted."),
            }));

        Add("render_resume_html",
            "Render a resume as a complete standalone HTML document using its selected template (printable to PDF from a browser).",
            Schema.Obj(new Dictionary<string, object?>
            {
                ["id"] = Schema.Str("Resume id."),
                ["title"] = Schema.Str("Resume title (exact match)."),
                ["locale"] = Schema.Enum(new[] { "zh", "en" }, "Label language; detected from the resume when omitted."),
            }));

        Add("optimize_resume",
            "Optimize a saved resume in place and save it immediately (the app picks it up within ~2 seconds). " +
            "mode: 'one_page' fits the resume onto one printed page by tightening spacing/line height/page padding and font sizes, then condensing bullets and, as a last resort, removing older entries — verified against the real PDF exporter so it prints on a single sheet; " +
            "'beautify' applies the recommended font hierarchy, spacing and theme colour for the current template; " +
            "'format' removes empty entries, duplicate bullets and extra spaces and unifies date separators; " +
            "'condense' keeps the top 4 bullets per entry, 6 skill lines and 3 summary lines without changing typography. " +
            "Returns pagesBefore / pagesAfter (PDF page counts), changed, message and the updated summary.",
            Schema.Obj(new Dictionary<string, object?>
            {
                ["id"] = Schema.Str("Resume id."),
                ["title"] = Schema.Str("Resume title (exact match)."),
                ["mode"] = Schema.Enum(new[] { "one_page", "beautify", "format", "condense" }, "Optimization to apply."),
                ["pageSize"] = Schema.Enum(new[] { "A4", "Letter", "Legal", "A3", "A5" }, "Paper size used for one_page fitting and PDF page counts; defaults to A4."),
                ["pageMargin"] = Schema.Num("PDF page margin in millimetres used for one_page fitting and PDF page counts; defaults to 20."),
            }, required: new[] { "mode" }));

        return tools;
    }

    private static Dictionary<string, object?> BuildContentShape()
    {
        var customFieldSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["label"] = Schema.Str("Field label, for example 个人网站 or GitHub."),
            ["value"] = Schema.Str("Field value."),
            ["icon"] = Schema.Str("Optional icon name, for example Globe or Github."),
            ["visible"] = Schema.Bool(),
            ["displayLabel"] = Schema.Bool("When true the label is displayed as the text and the value becomes a link."),
        }, required: new[] { "label", "value" });

        var photoConfigSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["width"] = Schema.Num(),
            ["height"] = Schema.Num(),
            ["aspectRatio"] = Schema.Str("1:1 | 4:3 | 3:4 | 16:9 | custom"),
            ["borderRadius"] = Schema.Str("none | medium | full | custom"),
            ["customBorderRadius"] = Schema.Num(),
            ["visible"] = Schema.Bool(),
        });

        var basicSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["name"] = Schema.Str(),
            ["title"] = Schema.Str("Professional headline, for example 高级前端工程师."),
            ["email"] = Schema.Str(),
            ["phone"] = Schema.Str(),
            ["location"] = Schema.Str(),
            ["birthDate"] = Schema.Str(),
            ["employementStatus"] = Schema.Str("For example 在职, 离职, 求职中, 2027届应届生. (Yes, the field is spelled 'employement'.)"),
            ["emailUnderline"] = Schema.Bool(),
            ["customFields"] = Schema.Arr(customFieldSchema, "Custom contact fields such as GitHub or personal website."),
            ["icons"] = Schema.StringMap("Optional icon names keyed by field name."),
            ["photo"] = Schema.Str("Leave empty; photos are added in the desktop app UI."),
            ["photoConfig"] = photoConfigSchema,
            ["fieldOrder"] = new Dictionary<string, object?>
            {
                ["type"] = "array",
                ["description"] = "Optional basic-field order/visibility entries.",
                ["items"] = Schema.AnyObject("Basic field order entry."),
            },
            ["layout"] = Schema.Enum(new[] { "left", "center", "right" }, "Header layout."),
        });

        var educationSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str(),
            ["school"] = Schema.Str(),
            ["major"] = Schema.Str(),
            ["degree"] = Schema.Str(),
            ["startDate"] = Schema.Str(),
            ["endDate"] = Schema.Str(),
            ["gpa"] = Schema.Str(),
            ["description"] = Schema.StrOrStrings("Bullet points, one string per bullet. HTML is accepted but not required."),
            ["visible"] = Schema.Bool(),
        });

        var experienceSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str(),
            ["company"] = Schema.Str(),
            ["position"] = Schema.Str(),
            ["date"] = Schema.Str("Free-form range, for example 2021.07 - 2024.12."),
            ["details"] = Schema.StrOrStrings("Bullet points, one string per bullet. HTML is accepted but not required."),
            ["visible"] = Schema.Bool(),
        });

        var projectSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str(),
            ["name"] = Schema.Str(),
            ["role"] = Schema.Str(),
            ["date"] = Schema.Str(),
            ["description"] = Schema.StrOrStrings("Bullet points, one string per bullet."),
            ["link"] = Schema.Str(),
            ["linkLabel"] = Schema.Str(),
            ["visible"] = Schema.Bool(),
        });

        var publicationSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str(),
            ["title"] = Schema.Str(),
            ["authors"] = Schema.Str(),
            ["highlightedAuthor"] = Schema.Str(),
            ["venue"] = Schema.Str(),
            ["date"] = Schema.Str(),
            ["status"] = Schema.Enum(new[] { "", "published", "accepted", "preprint", "submitted" }, "Publication status."),
            ["link"] = Schema.Str(),
            ["description"] = Schema.StrOrStrings("Bullet points or notes."),
            ["visible"] = Schema.Bool(),
        });

        var customItemSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str(),
            ["title"] = Schema.Str(),
            ["subtitle"] = Schema.Str(),
            ["dateRange"] = Schema.Str(),
            ["description"] = Schema.StrOrStrings("Bullet points."),
            ["visible"] = Schema.Bool(),
        });

        var customSectionSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str("Omit to create a new custom section."),
            ["title"] = Schema.Str("Section heading, for example 获奖经历."),
            ["items"] = Schema.Arr(customItemSchema),
        }, required: new[] { "title" });

        var menuSectionSchema = Schema.Obj(new Dictionary<string, object?>
        {
            ["id"] = Schema.Str("Section id: basic, skills, experience, projects, education, selfEvaluation, publications, certificates, or a custom-* id."),
            ["title"] = Schema.Str("Section heading shown in the resume."),
            ["icon"] = Schema.Str(),
            ["enabled"] = Schema.Bool(),
        }, required: new[] { "id", "title" });

        return new Dictionary<string, object?>
        {
            ["language"] = Schema.Enum(new[] { "zh", "en" }, "UI language for section titles; defaults to zh."),
            ["templateId"] = Schema.Enum(ResumeTemplates.All.Select(t => t.Id), "Template: classic, modern, left-right, timeline, minimalist, elegant, creative, editorial, swiss."),
            ["themeColor"] = Schema.Str("Optional hex color overriding the template color, e.g. #111827."),
            ["basic"] = basicSchema,
            ["education"] = Schema.Arr(educationSchema),
            ["experience"] = Schema.Arr(experienceSchema),
            ["projects"] = Schema.Arr(projectSchema),
            ["publications"] = Schema.Arr(publicationSchema),
            ["skills"] = Schema.StrOrStrings("Skill lines. Arrays become bullet points; a string may be plain text or HTML."),
            ["selfEvaluation"] = Schema.StrOrStrings("Summary paragraphs or bullet points."),
            ["customSections"] = Schema.Arr(customSectionSchema, "Custom sections (awards, languages, certifications...). Providing this replaces the full custom-section list; omit it to keep existing custom sections."),
            ["menuSections"] = Schema.Arr(menuSectionSchema, "Section order and visibility. basic is always first."),
            ["globalSettings"] = Schema.AnyObject("Partial override of typography and spacing settings (themeColor, fontFamily, baseFontSize, pagePadding, paragraphSpacing, lineHeight, sectionSpacing, headerSize, subheaderSize, useIconMode, centerSubtitle, autoOnePage, dateFormat)."),
            ["activeSection"] = Schema.Str(),
        };
    }

    // ---------------------------------------------------------------------
    // Tool dispatch
    // ---------------------------------------------------------------------

    public Task<ToolCallResult> CallAsync(string name, JsonElement args)
    {
        ToolCallResult result = name switch
        {
            "get_resume_schema" => ToolCallResult.Ok(ResumeSchema.BuildSchemaResponse(_store.DataDir)),
            "list_resumes" => ListResumes(),
            "get_resume" => GetResume(args),
            "create_resume" => CreateResume(args),
            "update_resume" => UpdateResume(args),
            "delete_resume" => DeleteResume(args),
            "render_resume_markdown" => RenderMarkdown(args),
            "render_resume_html" => RenderHtml(args),
            "optimize_resume" => OptimizeResume(args),
            _ => ToolCallResult.Error($"Unknown tool: {name}"),
        };
        return Task.FromResult(result);
    }

    private static string? ArgString(JsonElement args, string name)
    {
        if (args.ValueKind != JsonValueKind.Object) return null;
        if (!args.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.GetRawText(),
        };
    }

    private static double? ArgDouble(JsonElement args, string name)
    {
        if (args.ValueKind != JsonValueKind.Object) return null;
        if (!args.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }

    private static string SerializeOk(object value) => JsonSerializer.Serialize(value, OutputJson);

    private Dictionary<string, object?> SummaryDictionary(ResumeFileRecord record)
    {
        var summary = ResumeOperations.GetSummary(record.Document);
        return new Dictionary<string, object?>
        {
            ["id"] = summary.Id,
            ["title"] = summary.Title,
            ["name"] = summary.Name,
            ["titleLine"] = summary.TitleLine,
            ["templateId"] = summary.TemplateId,
            ["updatedAt"] = summary.UpdatedAt,
            ["createdAt"] = summary.CreatedAt,
            ["counts"] = new Dictionary<string, object?>
            {
                ["education"] = summary.Education,
                ["experience"] = summary.Experience,
                ["projects"] = summary.Projects,
                ["publications"] = summary.Publications,
                ["customSections"] = summary.CustomSections,
            },
            ["file"] = record.FileName,
            ["dataDir"] = _store.DataDir,
        };
    }

    private ToolCallResult ListResumes()
    {
        var all = _store.ReadAll();
        return ToolCallResult.Ok(SerializeOk(new Dictionary<string, object?>
        {
            ["dataDir"] = _store.DataDir,
            ["count"] = all.Count,
            ["resumes"] = all.Select(SummaryDictionary).ToList(),
        }));
    }

    private ToolCallResult GetResume(JsonElement args)
    {
        var record = _store.FindRequired(ArgString(args, "id"), ArgString(args, "title"));
        var node = new JsonObject
        {
            ["file"] = record.FileName,
            ["resume"] = JsonSerializer.SerializeToNode(record.Document, ResumeJson.Options),
        };
        return ToolCallResult.Ok(node.ToJsonString(OutputJson));
    }

    private ToolCallResult CreateResume(JsonElement args)
    {
        var content = ResumeContentInput.FromJson(args);
        var language = ResumeOperations.NormalizeLanguage(content.Language);
        var resume = ResumeOperations.CreateBaseResume(language, content.Title);
        ResumeOperations.ApplyTemplate(resume, content.TemplateId ?? "classic", content.ThemeColor);
        ResumeOperations.ApplyContent(resume, content, language);
        var now = ResumeOperations.NowIso();
        resume.CreatedAt = now;
        resume.UpdatedAt = now;
        var path = _store.Save(resume);
        var record = new ResumeFileRecord(resume, path, Path.GetFileName(path), File.GetLastWriteTimeUtc(path));
        var result = SummaryDictionary(record);
        var ok = new Dictionary<string, object?> { ["ok"] = true };
        foreach (var kv in result) ok[kv.Key] = kv.Value;
        ok["message"] = $"Created {resume.Title}. OmniQuill (Resume Studio) picks it up within ~2 seconds when it is open.";
        return ToolCallResult.Ok(SerializeOk(ok));
    }

    private ToolCallResult UpdateResume(JsonElement args)
    {
        var id = ArgString(args, "id");
        var existingTitle = ArgString(args, "title");
        var newTitle = ArgString(args, "newTitle");
        var content = ResumeContentInput.FromJson(args);

        var record = _store.FindRequired(id, existingTitle);
        var resume = record.Document;
        var previousTitle = resume.Title;
        var language = content.Language != null ? ResumeOperations.NormalizeLanguage(content.Language) : ResumeOperations.DetectLanguage(resume);

        if (newTitle != null && newTitle.Trim().Length > 0) resume.Title = newTitle.Trim();
        if (content.TemplateId != null)
            ResumeOperations.ApplyTemplate(resume, content.TemplateId, content.ThemeColor);
        else if (!string.IsNullOrWhiteSpace(content.ThemeColor))
            resume.GlobalSettings.ThemeColor = content.ThemeColor!.Trim();

        resume.UpdatedAt = ResumeOperations.NowIso();
        ResumeOperations.ApplyContent(resume, content, language);
        var path = _store.Save(resume, previousTitle);
        var updated = new ResumeFileRecord(resume, path, Path.GetFileName(path), File.GetLastWriteTimeUtc(path));
        var result = SummaryDictionary(updated);
        var ok = new Dictionary<string, object?> { ["ok"] = true };
        foreach (var kv in result) ok[kv.Key] = kv.Value;
        ok["message"] = $"Updated {resume.Title}. OmniQuill (Resume Studio) picks it up within ~2 seconds when it is open.";
        return ToolCallResult.Ok(SerializeOk(ok));
    }

    private ToolCallResult DeleteResume(JsonElement args)
    {
        var record = _store.FindRequired(ArgString(args, "id"), ArgString(args, "title"));
        var summary = SummaryDictionary(record);
        if (!_store.Delete(record.Document.Id))
            throw new ResumeStoreException("Failed to delete the resume file.");
        return ToolCallResult.Ok(SerializeOk(new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["deleted"] = summary,
            ["message"] = $"Deleted {record.Document.Title}.",
        }));
    }

    private ToolCallResult RenderMarkdown(JsonElement args)
    {
        var record = _store.FindRequired(ArgString(args, "id"), ArgString(args, "title"));
        var localeArg = ArgString(args, "locale");
        var locale = localeArg != null ? ResumeOperations.NormalizeLanguage(localeArg) : null;
        var markdown = ResumeMarkdownRenderer.Render(record.Document, new ResumeMarkdownOptions { Locale = locale });
        return ToolCallResult.Ok(SerializeOk(new Dictionary<string, object?>
        {
            ["id"] = record.Document.Id,
            ["title"] = record.Document.Title,
            ["locale"] = locale ?? ResumeOperations.DetectLanguage(record.Document),
            ["markdown"] = markdown,
        }));
    }

    private ToolCallResult RenderHtml(JsonElement args)
    {
        var record = _store.FindRequired(ArgString(args, "id"), ArgString(args, "title"));
        var localeArg = ArgString(args, "locale");
        var locale = localeArg != null ? ResumeOperations.NormalizeLanguage(localeArg) : null;
        var html = ResumeHtmlRenderer.RenderDocument(record.Document, locale);
        return ToolCallResult.Ok(SerializeOk(new Dictionary<string, object?>
        {
            ["id"] = record.Document.Id,
            ["title"] = record.Document.Title,
            ["locale"] = locale ?? ResumeOperations.DetectLanguage(record.Document),
            ["templateId"] = ResumeTemplates.Resolve(record.Document.TemplateId).Id,
            ["html"] = html,
        }));
    }

    private ToolCallResult OptimizeResume(JsonElement args)
    {
        var rawMode = (ArgString(args, "mode") ?? "").Trim().ToLowerInvariant()
            .Replace('-', '_').Replace(' ', '_');
        var mode = rawMode switch
        {
            "one_page" or "onepage" or "fit" or "fit_one_page" or "fit_to_one_page" => "one_page",
            "beautify" or "beautify_layout" or "layout" => "beautify",
            "format" or "formatting" or "clean" or "clean_formatting" or "normalize" => "format",
            "condense" or "condense_content" or "trim" => "condense",
            _ => null,
        };
        if (mode == null)
            throw new ArgumentException("mode must be one of: one_page, beautify, format, condense.");

        var pageSize = (ArgString(args, "pageSize") ?? "A4").Trim();
        if (pageSize.Length == 0) pageSize = "A4";
        var pageMargin = Math.Clamp(ArgDouble(args, "pageMargin") ?? 20, 5, 60);

        var record = _store.FindRequired(ArgString(args, "id"), ArgString(args, "title"));
        var resume = record.Document;
        var language = ResumeOperations.DetectLanguage(resume);
        var pdf = new ResumePdfService();
        int pagesBefore = -1, pagesAfter = -1;
        try { pagesBefore = pdf.CountPages(ResumeJson.Clone(resume), pageSize, pageMargin, null, exact: true); }
        catch { /* page count is informational */ }

        ResumeOptimizationResult result = mode switch
        {
            "one_page" => ResumeOptimizationService.FitToOnePage(resume, language, pageSize, pageMargin),
            "beautify" => ResumeOptimizationService.BeautifyLayout(resume, language),
            "format" => ResumeOptimizationService.NormalizeFormatting(resume, language),
            "condense" => ResumeOptimizationService.CondenseContent(resume, language),
            _ => new ResumeOptimizationResult(false, ""),
        };

        try { pagesAfter = pdf.CountPages(resume, pageSize, pageMargin, null, exact: true); }
        catch { /* page count is informational */ }

        var savedRecord = record;
        if (result.Changed)
        {
            resume.UpdatedAt = ResumeOperations.NowIso();
            var path = _store.Save(resume, record.Document.Title);
            savedRecord = new ResumeFileRecord(resume, path, Path.GetFileName(path), File.GetLastWriteTimeUtc(path));
        }

        var payload = new Dictionary<string, object?> { ["ok"] = true };
        foreach (var kv in SummaryDictionary(savedRecord)) payload[kv.Key] = kv.Value;
        payload["mode"] = mode;
        payload["changed"] = result.Changed;
        payload["saved"] = result.Changed;
        payload["message"] = result.Message;
        payload["pageSize"] = pageSize;
        payload["pageMargin"] = pageMargin;
        if (pagesBefore >= 0) payload["pagesBefore"] = pagesBefore;
        if (pagesAfter >= 0) payload["pagesAfter"] = pagesAfter;
        if (result.Changed)
            payload["note"] = "Saved. OmniQuill (Resume Studio) picks up the change within ~2 seconds when it is open.";
        return ToolCallResult.Ok(SerializeOk(payload));
    }
}
