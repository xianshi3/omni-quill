using System.Text.Encodings.Web;
using System.Text.Json;

namespace OmniQuill.Resume;

/// <summary>Field reference and example returned by the MCP get_resume_schema tool.</summary>
public static class ResumeSchema
{
    private static readonly JsonSerializerOptions SchemaJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string BuildSchemaResponse(string dataDir)
    {
        var response = new Dictionary<string, object?>
        {
            ["dataDir"] = dataDir,
            ["app"] = "OmniQuill Resume Studio",
            ["templates"] = ResumeTemplates.All.Select(t => t.Id).ToArray(),
            ["notes"] = new[]
            {
                "Call create_resume / update_resume with structured fields. Do not hand-write HTML; arrays of strings become bullet lists automatically.",
                "Omit information you do not know instead of inventing it.",
                "After create_resume / update_resume, OmniQuill (Resume Studio) picks up the change within about 2 seconds when it is open and watching the same dataDir.",
                "Do not pass photos, logos, or base64 images; the user can add those in the desktop UI.",
                "Use update_resume with id or exact title. Omitted fields are preserved; arrays replace the whole section.",
                "Use render_resume_markdown to review or share the generated Markdown.",
                "Use optimize_resume after editing: mode 'one_page' fits everything on one printed page, 'beautify' applies recommended typography for the template, 'format' cleans formatting, 'condense' trims bullets/skills/summary.",
                "For Chinese resumes use language: \"zh\"; for English use language: \"en\".",
            },
            ["fields"] = new Dictionary<string, object?>
            {
                ["title"] = "Resume title, also used as the JSON file name.",
                ["language"] = "zh | en — section titles created for new sections use this language.",
                ["templateId"] = "classic | modern | left-right | timeline | minimalist | elegant | creative | editorial | swiss",
                ["themeColor"] = "Optional hex colour overriding the template colour, e.g. #111827.",
                ["basic"] = new
                {
                    name = "string",
                    title = "Professional headline, e.g. 高级前端工程师",
                    email = "string",
                    phone = "string",
                    location = "string",
                    birthDate = "string, e.g. 1999-09",
                    employementStatus = "string, e.g. 在职 / 离职 / 求职中 / 2027届应届生 (note the spelling 'employement')",
                    customFields = "array of { label, value, icon?, visible?, displayLabel? }",
                },
                ["education"] = "array of { id?, school, major, degree, startDate, endDate, gpa?, description?: string|string[], visible? }",
                ["experience"] = "array of { id?, company, position, date, details?: string|string[], visible? }",
                ["projects"] = "array of { id?, name, role, date, description?: string|string[], link?, linkLabel?, visible? }",
                ["publications"] = "array of { id?, title, authors, highlightedAuthor?, venue?, date?, status?: ''|published|accepted|preprint|submitted, link?, description?: string|string[], visible? }",
                ["skills"] = "string | string[] — one line per bullet",
                ["selfEvaluation"] = "string | string[]",
                ["customSections"] = "array of { id?, title, items: [{ id?, title, subtitle?, dateRange?, description?: string|string[], visible? }] } — replaces the full custom-section list when provided",
                ["menuSections"] = "array of { id, title, icon?, enabled? } — section order/visibility (basic is always first)",
                ["globalSettings"] = "Partial override of themeColor, fontFamily, baseFontSize, pagePadding, paragraphSpacing, lineHeight, sectionSpacing, headerSize, subheaderSize, useIconMode, centerSubtitle, autoOnePage, dateFormat",
            },
            ["writingQuality"] = new[]
            {
                "Lead each bullet with an action and a result. Prefer concrete numbers over adjectives.",
                "Keep bullets to one or two lines; 3–5 bullets per role is usually enough.",
                "Order experience newest first. Mirror the target job's terminology when the user provides a job description.",
                "Do not pad with generic soft skills; keep the resume dense and specific.",
                "When tailoring, preserve facts and rewrite emphasis, not history.",
            },
            ["example"] = Example(),
        };
        return JsonSerializer.Serialize(response, SchemaJsonOptions);
    }

    public static Dictionary<string, object?> Example() => new()
    {
        ["title"] = "张三 - 前端工程师",
        ["language"] = "zh",
        ["templateId"] = "classic",
        ["basic"] = new Dictionary<string, object?>
        {
            ["name"] = "张三",
            ["title"] = "高级前端工程师",
            ["email"] = "zhangsan@example.com",
            ["phone"] = "13800138000",
            ["location"] = "上海",
            ["employementStatus"] = "离职",
            ["customFields"] = new[] { new { label = "GitHub", value = "https://github.com/zhangsan" } },
        },
        ["education"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["school"] = "复旦大学",
                ["major"] = "计算机科学与技术",
                ["degree"] = "本科",
                ["startDate"] = "2015-09",
                ["endDate"] = "2019-06",
                ["description"] = new[] { "主修课程：数据结构、操作系统、计算机网络", "连续两年获得一等奖学金" },
            },
        },
        ["experience"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["company"] = "字节跳动",
                ["position"] = "高级前端工程师",
                ["date"] = "2021.07 - 2024.12",
                ["details"] = new[] { "负责抖音创作者平台核心功能开发，服务百万级创作者", "将构建时间从 8 分钟优化到 2 分钟" },
            },
        },
        ["projects"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["name"] = "创作者数据中台",
                ["role"] = "前端负责人",
                ["date"] = "2022.06 - 2023.12",
                ["description"] = new[] { "基于 React 与 TypeScript 的数据分析平台", "首屏加载时间降低 50%" },
                ["link"] = "https://example.com",
                ["linkLabel"] = "项目链接",
            },
        },
        ["skills"] = new[] { "TypeScript / JavaScript / HTML / CSS", "React、Vue、Next.js", "Vite、Webpack、性能优化" },
        ["selfEvaluation"] = new[] { "5 年前端经验，重视工程质量与用户体验。" },
        ["customSections"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["title"] = "获奖经历",
                ["items"] = new[]
                {
                    new Dictionary<string, object?> { ["title"] = "优秀员工", ["subtitle"] = "字节跳动", ["dateRange"] = "2023", ["description"] = new[] { "年度绩效 A" } },
                },
            },
        },
    };
}
