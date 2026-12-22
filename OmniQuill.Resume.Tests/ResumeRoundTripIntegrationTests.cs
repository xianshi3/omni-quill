using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OmniQuill.Resume;
using OmniQuill.Resume.Models;
using Xunit;

namespace OmniQuill.Resume.Tests;

public sealed class ResumeRoundTripIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _storeDir;
    private readonly string _importDir;
    private readonly ResumeStore _store;

    public ResumeRoundTripIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"omniquill-resume-tests-{Guid.NewGuid():N}");
        _storeDir = Path.Combine(_tempDir, "store");
        _importDir = Path.Combine(_tempDir, "imports");
        Directory.CreateDirectory(_storeDir);
        Directory.CreateDirectory(_importDir);
        _store = new ResumeStore(_storeDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Ignore cleanup failures in temp directories on CI.
        }
    }

    private static ResumeDocument BuildFullResume()
    {
        var doc = ResumeOperations.CreateBaseResume("en", "Staff Systems Engineer");
        doc.Id = "resume-id-001";
        doc.CreatedAt = "2026-01-10T08:00:00.000Z";
        doc.UpdatedAt = "2026-01-15T12:30:00.000Z";

        ResumeOperations.ApplyTemplate(doc, "swiss", "#1D4ED8");

        var content = new ResumeContentInput
        {
            Basic = new BasicInput
            {
                Name = "Ada Lovelace",
                Title = "Principal Software Engineer",
                Email = "ada@example.com",
                Phone = "+44 20 7946 0018",
                Location = "London, UK",
                EmployementStatus = "Open to senior roles",
                BirthDate = "1995-12-10",
                GithubUseName = "adalovelace",
                GithubContributionsVisible = true,
                CustomFields = new List<CustomFieldInput>
                {
                    new()
                    {
                        Id = "cf-site",
                        Label = "Website",
                        Value = "https://example.com",
                        Icon = "Globe",
                        Visible = true,
                        DisplayLabel = true,
                    },
                },
            },
            Education = new List<EducationInput>
            {
                new()
                {
                    Id = "edu-1",
                    School = "University of London",
                    Major = "Computer Science",
                    Degree = "B.Sc.",
                    StartDate = "2014-09",
                    EndDate = "2018-06",
                    Gpa = "3.9/4.0",
                    Description = TextOrList.FromList(new[] { "Graduated with honors", "Systems lab TA" }),
                },
            },
            Experience = new List<ExperienceInput>
            {
                new()
                {
                    Id = "exp-1",
                    Company = "Analytical Engines Ltd",
                    Position = "Senior Engineer",
                    Date = "2022-01 - Present",
                    Details = TextOrList.FromList(new[]
                    {
                        "Reduced p99 latency by 42%",
                        "Led migration to automated CI",
                        "Mentored 5 junior engineers",
                        "Designed distributed job scheduler",
                        "Owned quarterly incident reviews",
                    }),
                },
            },
            Projects = new List<ProjectInput>
            {
                new()
                {
                    Id = "proj-1",
                    Name = "DiffEngine",
                    Role = "Author",
                    Date = "2024",
                    Link = "https://example.com/diff",
                    LinkLabel = "GitHub",
                    Description = TextOrList.FromList(new[] { "Fast binary diff CLI", "Zero external dependencies" }),
                },
            },
            Publications = new List<PublicationInput>
            {
                new()
                {
                    Id = "pub-1",
                    Title = "Notes on Analytical Machines",
                    Authors = "A. Lovelace, C. Babbage",
                    HighlightedAuthor = "A. Lovelace",
                    Venue = "Journal of Computing",
                    Date = "2023-05",
                    Status = "published",
                    Link = "https://example.com/paper",
                    Description = TextOrList.FromText("Foundational algorithm analysis."),
                },
            },
            Skills = TextOrList.FromList(new[] { "C#", ".NET", "SQL", "Docker", "Linux", "Git", "xUnit" }),
            SelfEvaluation = TextOrList.FromList(new[]
            {
                "Pragmatic systems engineer focused on reliability.",
                "Strong written communication across distributed teams.",
                "Comfortable debugging production incidents.",
                "Consistent advocate for automated regression tests.",
            }),
            CustomSections = new List<CustomSectionInput>
            {
                new()
                {
                    Id = "custom-awards",
                    Title = "Awards",
                    Items = new List<CustomItemInput>
                    {
                        new()
                        {
                            Id = "award-1",
                            Title = "Open Source Contributor Award",
                            Subtitle = "2025",
                            DateRange = "2025-06",
                            Description = TextOrList.FromText("Recognized for tooling reliability improvements."),
                        },
                    },
                },
            },
            MenuSections = new List<MenuSectionInput>
            {
                new() { Id = "basic", Title = "Profile", Enabled = true },
                new() { Id = "projects", Title = "Projects", Enabled = true },
                new() { Id = "experience", Title = "Experience", Enabled = true },
                new() { Id = "custom-awards", Title = "Awards", Enabled = true },
                new() { Id = "skills", Title = "Skills", Enabled = true },
                new() { Id = "education", Title = "Education", Enabled = true },
                new() { Id = "publications", Title = "Publications", Enabled = true },
                new() { Id = "selfEvaluation", Title = "Summary", Enabled = true },
            },
            GlobalSettings = new JsonObject
            {
                ["themeColor"] = "#1D4ED8",
                ["fontFamily"] = "Helvetica Neue",
                ["baseFontSize"] = 13.5,
                ["pagePadding"] = 28,
                ["paragraphSpacing"] = 10,
                ["lineHeight"] = 1.45,
                ["sectionSpacing"] = 12,
                ["headerSize"] = 18,
                ["subheaderSize"] = 15,
                ["useIconMode"] = false,
                ["centerSubtitle"] = false,
                ["flexibleHeaderLayout"] = true,
                ["autoOnePage"] = true,
                ["dateFormat"] = "YYYY-MM",
            },
            ActiveSection = "experience",
        };

        ResumeOperations.ApplyContent(doc, content, "en");
        doc.Certificates.Add(new CertificateItem
        {
            Id = "cert-1",
            Url = "https://example.com/cert.png",
            Width = 120,
        });
        doc.Extra = new Dictionary<string, JsonElement>
        {
            ["externalVendorTag"] = JsonDocument.Parse("\"magic-resume-v2\"").RootElement.Clone(),
        };

        return doc;
    }

    [Fact]
    public void CreateSaveLoadExport_RoundTripPreservesAllFieldsIdsMenuOrderAndSettings()
    {
        var original = BuildFullResume();
        var savedPath = _store.Save(original);

        Assert.True(File.Exists(savedPath));

        var loadedRecord = _store.FindRequired(original.Id, null);
        var loaded = loadedRecord.Document;

        Assert.Equal(original.Id, loaded.Id);
        Assert.Equal(original.Title, loaded.Title);
        Assert.Equal(original.CreatedAt, loaded.CreatedAt);
        Assert.Equal(original.UpdatedAt, loaded.UpdatedAt);
        Assert.Equal(original.TemplateId, loaded.TemplateId);
        Assert.Equal(original.ActiveSection, loaded.ActiveSection);

        Assert.Equal("Ada Lovelace", loaded.Basic.Name);
        Assert.Equal("ada@example.com", loaded.Basic.Email);
        Assert.Equal("adalovelace", loaded.Basic.GithubUseName);
        Assert.True(loaded.Basic.GithubContributionsVisible);
        Assert.Single(loaded.Basic.CustomFields);
        Assert.Equal("cf-site", loaded.Basic.CustomFields[0].Id);

        Assert.Equal("edu-1", Assert.Single(loaded.Education).Id);
        Assert.Equal("exp-1", Assert.Single(loaded.Experience).Id);
        Assert.Equal("proj-1", Assert.Single(loaded.Projects).Id);
        Assert.Equal("pub-1", Assert.Single(loaded.Publications).Id);
        Assert.Equal("cert-1", Assert.Single(loaded.Certificates).Id);
        Assert.Equal("award-1", Assert.Single(loaded.CustomData["custom-awards"]).Id);

        var expectedOrder = original.MenuSections.Select(s => (s.Id, s.Order, s.Title, s.Enabled)).ToList();
        var actualOrder = loaded.MenuSections.Select(s => (s.Id, s.Order, s.Title, s.Enabled)).ToList();
        Assert.Equal(expectedOrder, actualOrder);

        Assert.Equal("#1D4ED8", loaded.GlobalSettings.ThemeColor);
        Assert.Equal("Helvetica Neue", loaded.GlobalSettings.FontFamily);
        Assert.Equal(13.5, loaded.GlobalSettings.BaseFontSize);
        Assert.Equal(28, loaded.GlobalSettings.PagePadding);
        Assert.Equal(10, loaded.GlobalSettings.ParagraphSpacing);
        Assert.Equal(1.45, loaded.GlobalSettings.LineHeight);
        Assert.Equal(12, loaded.GlobalSettings.SectionSpacing);
        Assert.Equal(18, loaded.GlobalSettings.HeaderSize);
        Assert.Equal(15, loaded.GlobalSettings.SubheaderSize);
        Assert.False(loaded.GlobalSettings.UseIconMode);
        Assert.False(loaded.GlobalSettings.CenterSubtitle);
        Assert.True(loaded.GlobalSettings.FlexibleHeaderLayout);
        Assert.True(loaded.GlobalSettings.AutoOnePage);
        Assert.Equal("YYYY-MM", loaded.GlobalSettings.DateFormat);

        Assert.NotNull(loaded.Extra);
        Assert.Equal("magic-resume-v2", loaded.Extra!["externalVendorTag"].GetString());

        var exportedJson = ResumeJson.Serialize(loaded);
        var cloned = ResumeJson.Clone(loaded);
        Assert.Equal(exportedJson, ResumeJson.Serialize(cloned));
        Assert.Equal(original.Id, ResumeOperations.GetSummary(loaded).Id);
    }

    [Fact]
    public void ImportFile_WithMissingOptionalFieldsAndInvalidNumericSettings_NormalizesDefaults()
    {
        var importPath = Path.Combine(_importDir, "minimal-import.json");
        var json = """
        {
          // comment allowed by ResumeJson.Options
          "id": "ext-import-1",
          "title": "Imported Minimal Resume",
          "basic": {
            "name": "Grace Hopper",
            "photoConfig": {
              "width": 0,
              "height": -25,
            }
          },
          "education": [
            { "school": "Yale University" }
          ],
          "globalSettings": {
            "themeColor": "   ",
            "baseFontSize": 0,
            "headerSize": -1,
            "subheaderSize": 0,
            "lineHeight": -2,
            "pagePadding": -10,
            "sectionSpacing": -5,
            "paragraphSpacing": -3
          },
        }
        """;
        File.WriteAllText(importPath, json, Encoding.UTF8);

        var imported = _store.ImportFile(importPath);
        var doc = imported.Document;

        Assert.Equal("ext-import-1", doc.Id);
        Assert.Equal("Grace Hopper", doc.Basic.Name);
        Assert.False(string.IsNullOrWhiteSpace(doc.CreatedAt));
        Assert.False(string.IsNullOrWhiteSpace(doc.UpdatedAt));

        Assert.Equal(90, doc.Basic.PhotoConfig.Width);
        Assert.Equal(120, doc.Basic.PhotoConfig.Height);

        Assert.Equal("#000000", doc.GlobalSettings.ThemeColor);
        Assert.Equal(16, doc.GlobalSettings.BaseFontSize);
        Assert.Equal(18, doc.GlobalSettings.HeaderSize);
        Assert.Equal(16, doc.GlobalSettings.SubheaderSize);
        Assert.Equal(1.5, doc.GlobalSettings.LineHeight);
        Assert.Equal(32, doc.GlobalSettings.PagePadding);
        Assert.Equal(10, doc.GlobalSettings.SectionSpacing);
        Assert.Equal(12, doc.GlobalSettings.ParagraphSpacing);

        Assert.NotNull(doc.Experience);
        Assert.NotNull(doc.Projects);
        Assert.NotNull(doc.Publications);
        Assert.NotNull(doc.Certificates);
        Assert.NotNull(doc.CustomData);
        Assert.False(string.IsNullOrWhiteSpace(Assert.Single(doc.Education).Id));
    }

    [Fact]
    public void ImportFile_AssignsNewIdWhenDuplicateIdAlreadyExists()
    {
        var original = BuildFullResume();
        _store.Save(original);

        var dupPath = Path.Combine(_importDir, "duplicate.json");
        File.WriteAllText(dupPath, ResumeJson.Serialize(original), Encoding.UTF8);

        var imported = _store.ImportFile(dupPath);

        Assert.NotEqual(original.Id, imported.Document.Id);
        Assert.Equal(2, _store.ReadAll().Count);
    }

    [Theory]
    [InlineData("{ not valid json")]
    [InlineData("{}")]
    [InlineData("{\"id\": \"   \", \"title\": \"Missing Id\"}")]
    public void ImportFile_RejectsMalformedOrIdLessJson(string payload)
    {
        var badPath = Path.Combine(_importDir, $"bad-{Guid.NewGuid():N}.json");
        File.WriteAllText(badPath, payload, Encoding.UTF8);

        Assert.Throws<ResumeStoreException>(() => _store.ImportFile(badPath));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("zh")]
    public void BuiltInSampleResumes_RoundTripThroughStore(string language)
    {
        var sample = ResumeSample.Create(language);
        _store.Save(sample);

        var loaded = _store.FindRequired(sample.Id, null).Document;
        Assert.Equal(sample.Id, loaded.Id);
        Assert.Equal(sample.Title, loaded.Title);
        Assert.Equal(sample.MenuSections.Select(s => s.Id), loaded.MenuSections.Select(s => s.Id));
    }

    private static ResumeDocument BuildOverlongResume()
    {
        var doc = BuildFullResume();
        for (int i = 2; i <= 6; i++)
        {
            doc.Experience.Add(new ExperienceItem
            {
                Id = $"exp-{i}",
                Company = $"Example Corp {i}",
                Position = "Senior Systems Engineer",
                Date = $"{2022 - i}-01 - {2023 - i}-01",
                Details =
                    "<ul>" +
                    "<li>Architected cross-region distributed storage pipeline with automated failover and strict SLO alerting.</li>" +
                    "<li>Reduced deployment rollback time by 60% through reproducible container builds and staged canary checks.</li>" +
                    "<li>Partnered with product and security teams to audit data serialization boundaries and eliminate regressions.</li>" +
                    "<li>Mentored engineers across backend services while authoring clear runbooks and incident postmortems.</li>" +
                    "</ul>",
            });
        }
        return doc;
    }

    [Fact]
    public void OptimizationModes_AllProduceValidRoundTrippableJson()
    {
        var beautified = BuildFullResume();
        var beautifyResult = ResumeOptimizationService.BeautifyLayout(beautified, "en");
        Assert.True(beautifyResult.Changed);
        AssertValidRoundTrip(beautified);

        var dirty = BuildFullResume();
        dirty.Basic.Name = "  Ada   Lovelace  ";
        dirty.Experience.Add(new ExperienceItem { Id = "exp-empty" });
        dirty.CustomData["custom-empty"] = new List<CustomItem> { new() { Id = "c-empty" } };
        dirty.MenuSections.Add(new MenuSection { Id = "custom-empty", Title = "Empty", Enabled = true, Order = 99 });
        var normalizeResult = ResumeOptimizationService.NormalizeFormatting(dirty, "en");
        Assert.True(normalizeResult.Changed);
        Assert.Equal("Ada Lovelace", dirty.Basic.Name);
        Assert.DoesNotContain(dirty.Experience, e => e.Id == "exp-empty");
        Assert.False(dirty.CustomData.ContainsKey("custom-empty"));
        AssertValidRoundTrip(dirty);

        var verbose = BuildFullResume();
        var condenseResult = ResumeOptimizationService.CondenseContent(verbose, "en");
        Assert.True(condenseResult.Changed);
        AssertValidRoundTrip(verbose);

        var fitDoc = BuildOverlongResume();
        var pdf = new ResumePdfService();
        Assert.True(pdf.CountPages(fitDoc, "A4", 20, "en") > 1);
        var fitResult = ResumeOptimizationService.FitToOnePage(fitDoc, "en", "A4", 20);
        Assert.True(fitResult.Changed);
        Assert.Equal(1, pdf.CountPages(fitDoc, "A4", 20, "en"));
        Assert.False(string.IsNullOrWhiteSpace(fitResult.Message));
        AssertValidRoundTrip(fitDoc);
    }

    private static void AssertValidRoundTrip(ResumeDocument doc)
    {
        var json = ResumeJson.Serialize(doc);
        using var parsedDoc = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Object, parsedDoc.RootElement.ValueKind);

        var roundTripped = ResumeJson.Deserialize(json);
        Assert.NotNull(roundTripped);
        Assert.Equal(doc.Id, roundTripped!.Id);
        Assert.Equal(doc.MenuSections.Select(s => s.Id), roundTripped.MenuSections.Select(s => s.Id));
    }
}
