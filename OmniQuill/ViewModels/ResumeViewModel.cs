using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OmniQuill.Models;
using OmniQuill.Resume;
using OmniQuill.Resume.Models;
using OmniQuill.Services;

namespace OmniQuill.ViewModels;

/// <summary>Summary row shown in the resume list.</summary>
public sealed class ResumeListItem : ReactiveObject
{
    private string _title = "";
    private string _name = "";
    private string _headline = "";
    private string _updatedAt = "";
    private string _createdAt = "";
    private string _fileName = "";
    private string _signature = "";
    private string _templateId = "classic";

    public string Id { get; init; } = "";

    public string Title
    {
        get => _title;
        set { this.RaiseAndSetIfChanged(ref _title, value); this.RaisePropertyChanged(nameof(Subtitle)); }
    }

    public string Name
    {
        get => _name;
        set { this.RaiseAndSetIfChanged(ref _name, value); this.RaisePropertyChanged(nameof(Subtitle)); }
    }

    public string Headline
    {
        get => _headline;
        set { this.RaiseAndSetIfChanged(ref _headline, value); this.RaisePropertyChanged(nameof(Subtitle)); }
    }

    public string UpdatedAt
    {
        get => _updatedAt;
        set { this.RaiseAndSetIfChanged(ref _updatedAt, value); this.RaisePropertyChanged(nameof(UpdatedText)); }
    }

    public string CreatedAt
    {
        get => _createdAt;
        set => this.RaiseAndSetIfChanged(ref _createdAt, value);
    }

    public string FileName
    {
        get => _fileName;
        set => this.RaiseAndSetIfChanged(ref _fileName, value);
    }

    public string Signature
    {
        get => _signature;
        set => this.RaiseAndSetIfChanged(ref _signature, value);
    }

    public string TemplateId
    {
        get => _templateId;
        set { this.RaiseAndSetIfChanged(ref _templateId, value); this.RaisePropertyChanged(nameof(TemplateName)); }
    }

    public string Subtitle => string.Join(" · ", new[] { Name, Headline }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public string TemplateName => ResumeTemplates.Resolve(TemplateId).DisplayName(LocalizationService.Instance.CurrentLanguage);

    public string UpdatedText
    {
        get
        {
            if (DateTime.TryParse(UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
                return dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            return UpdatedAt;
        }
    }

    public void RefreshLocalized()
    {
        this.RaisePropertyChanged(nameof(TemplateName));
        this.RaisePropertyChanged(nameof(UpdatedText));
    }
}

/// <summary>ComboBox entry for one resume template.</summary>
public sealed class ResumeTemplateOption : ReactiveObject
{
    private string _displayName = "";
    private string _description = "";

    public string Id { get; init; } = "";

    public string DisplayName
    {
        get => _displayName;
        set => this.RaiseAndSetIfChanged(ref _displayName, value);
    }

    public string Description
    {
        get => _description;
        set => this.RaiseAndSetIfChanged(ref _description, value);
    }

    public void Refresh(string language)
    {
        var info = ResumeTemplates.Resolve(Id);
        DisplayName = info.DisplayName(language);
        Description = info.Description(language);
    }
}

/// <summary>Generic option entry used by style ComboBoxes (fonts, date formats).</summary>
public sealed class ResumeOption : ReactiveObject
{
    private string _label = "";
    public string Value { get; init; } = "";
    public string Label { get => _label; set => this.RaiseAndSetIfChanged(ref _label, value); }
}

/// <summary>Theme colour swatch preset.</summary>
public sealed class ResumeColorOption
{
    public string Hex { get; init; } = "";
    public IBrush Brush => new SolidColorBrush(Color.Parse(Hex));
}

public sealed class CustomFieldEditor : ViewModelBase
{
    private string _label = "";
    private string _value = "";
    public string Id { get; set; } = "";
    public string Icon { get; set; } = "Globe";
    public bool Visible { get; set; } = true;
    public bool Custom { get; set; } = true;
    public bool? DisplayLabel { get; set; }
    public CustomField? Source { get; set; }

    public string Label { get => _label; set => this.RaiseAndSetIfChanged(ref _label, value); }
    public string Value { get => _value; set => this.RaiseAndSetIfChanged(ref _value, value); }
}

public sealed class ExperienceEditor : ViewModelBase
{
    private string _company = "";
    private string _position = "";
    private string _date = "";
    private string _detailsText = "";
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string Logo { get; set; } = "";
    public string OriginalDetailsHtml { get; set; } = "";
    public string OriginalDetailsPlain { get; set; } = "";
    public ExperienceItem? Source { get; set; }

    public string Company { get => _company; set => this.RaiseAndSetIfChanged(ref _company, value); }
    public string Position { get => _position; set => this.RaiseAndSetIfChanged(ref _position, value); }
    public string Date { get => _date; set => this.RaiseAndSetIfChanged(ref _date, value); }
    public string DetailsText { get => _detailsText; set => this.RaiseAndSetIfChanged(ref _detailsText, value); }
}

public sealed class EducationEditor : ViewModelBase
{
    private string _school = "";
    private string _major = "";
    private string _degree = "";
    private string _startDate = "";
    private string _endDate = "";
    private string _gpa = "";
    private string _descriptionText = "";
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string Logo { get; set; } = "";
    public string OriginalDescriptionHtml { get; set; } = "";
    public string OriginalDescriptionPlain { get; set; } = "";
    public EducationItem? Source { get; set; }

    public string School { get => _school; set => this.RaiseAndSetIfChanged(ref _school, value); }
    public string Major { get => _major; set => this.RaiseAndSetIfChanged(ref _major, value); }
    public string Degree { get => _degree; set => this.RaiseAndSetIfChanged(ref _degree, value); }
    public string StartDate { get => _startDate; set => this.RaiseAndSetIfChanged(ref _startDate, value); }
    public string EndDate { get => _endDate; set => this.RaiseAndSetIfChanged(ref _endDate, value); }
    public string Gpa { get => _gpa; set => this.RaiseAndSetIfChanged(ref _gpa, value); }
    public string DescriptionText { get => _descriptionText; set => this.RaiseAndSetIfChanged(ref _descriptionText, value); }
}

public sealed class ProjectEditor : ViewModelBase
{
    private string _name = "";
    private string _role = "";
    private string _date = "";
    private string _descriptionText = "";
    private string _link = "";
    private string _linkLabel = "";
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string OriginalDescriptionHtml { get; set; } = "";
    public string OriginalDescriptionPlain { get; set; } = "";
    public ProjectItem? Source { get; set; }

    public string Name { get => _name; set => this.RaiseAndSetIfChanged(ref _name, value); }
    public string Role { get => _role; set => this.RaiseAndSetIfChanged(ref _role, value); }
    public string Date { get => _date; set => this.RaiseAndSetIfChanged(ref _date, value); }
    public string DescriptionText { get => _descriptionText; set => this.RaiseAndSetIfChanged(ref _descriptionText, value); }
    public string Link { get => _link; set => this.RaiseAndSetIfChanged(ref _link, value); }
    public string LinkLabel { get => _linkLabel; set => this.RaiseAndSetIfChanged(ref _linkLabel, value); }
}

public sealed class PublicationEditor : ViewModelBase
{
    private string _title = "";
    private string _authors = "";
    private string _highlightedAuthor = "";
    private string _venue = "";
    private string _date = "";
    private string _status = "";
    private string _link = "";
    private string _descriptionText = "";
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string OriginalDescriptionHtml { get; set; } = "";
    public string OriginalDescriptionPlain { get; set; } = "";
    public PublicationItem? Source { get; set; }

    public string Title { get => _title; set => this.RaiseAndSetIfChanged(ref _title, value); }
    public string Authors { get => _authors; set => this.RaiseAndSetIfChanged(ref _authors, value); }
    public string HighlightedAuthor { get => _highlightedAuthor; set => this.RaiseAndSetIfChanged(ref _highlightedAuthor, value); }
    public string Venue { get => _venue; set => this.RaiseAndSetIfChanged(ref _venue, value); }
    public string Date { get => _date; set => this.RaiseAndSetIfChanged(ref _date, value); }
    public string Status { get => _status; set => this.RaiseAndSetIfChanged(ref _status, value); }
    public string Link { get => _link; set => this.RaiseAndSetIfChanged(ref _link, value); }
    public string DescriptionText { get => _descriptionText; set => this.RaiseAndSetIfChanged(ref _descriptionText, value); }
}

public sealed class CustomItemEditor : ViewModelBase
{
    private string _title = "";
    private string _subtitle = "";
    private string _dateRange = "";
    private string _descriptionText = "";
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
    public string OriginalDescriptionHtml { get; set; } = "";
    public string OriginalDescriptionPlain { get; set; } = "";
    public CustomItem? Source { get; set; }

    public string Title { get => _title; set => this.RaiseAndSetIfChanged(ref _title, value); }
    public string Subtitle { get => _subtitle; set => this.RaiseAndSetIfChanged(ref _subtitle, value); }
    public string DateRange { get => _dateRange; set => this.RaiseAndSetIfChanged(ref _dateRange, value); }
    public string DescriptionText { get => _descriptionText; set => this.RaiseAndSetIfChanged(ref _descriptionText, value); }
}

public sealed class CustomSectionEditor : ViewModelBase
{
    private string _title = "";
    public string Id { get; set; } = "";
    public ObservableCollection<CustomItemEditor> Items { get; } = new();

    public string Title { get => _title; set => this.RaiseAndSetIfChanged(ref _title, value); }
}

internal static class ResumeEditorText
{
    public static (string Plain, string Html) Load(string? html)
    {
        var raw = html ?? "";
        return (ResumeText.LinesToPlainText(raw), raw);
    }

    public static string ToBulletHtml(string? text, string originalPlain, string originalHtml) =>
        string.Equals(Normalize(text), Normalize(originalPlain), StringComparison.Ordinal)
            ? originalHtml
            : ResumeText.LinesToBulletHtml(text);

    public static string ToSkillHtml(string? text, string originalPlain, string originalHtml) =>
        string.Equals(Normalize(text), Normalize(originalPlain), StringComparison.Ordinal)
            ? originalHtml
            : ResumeText.LinesToSkillHtml(text);

    private static string Normalize(string? value) =>
        string.Join("\n", ResumeText.SplitLines(value).Select(l => l.Trim()));
}

/// <summary>
/// ViewModel for the Resume Studio: file-backed resume list, structured editor,
/// live Markdown preview, exports and polling sync with MCP/AI writes.
/// </summary>
public sealed class ResumeViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localization;
    private readonly ResumeStore _store;
    private readonly ResumePdfService _pdfService = new();
    private int _previewVersion;
    private readonly DispatcherTimer _pollTimer;
    private readonly DispatcherTimer _saveTimer;

    private bool _isLoading;
    private bool _suppressSelection;
    private bool _isDirty;
    private bool _isOptimizing;
    private ResumeDocument? _lastOptimizeSnapshot;
    private ResumeDocument? _currentDocument;
    private string _loadedSignature = "";
    private string _loadedTitle = "";
    private string _lastSeenSignature = "";
    private ResumeListItem? _selectedResume;
    private ResumeTemplateOption? _selectedTemplate;

    private string _statusMessage = "";
    private string _title = "";
    private string _name = "";
    private string _headline = "";
    private string _email = "";
    private string _phone = "";
    private string _location = "";
    private string _birthDate = "";
    private string _employmentStatus = "";
    private string _skillsText = "";
    private string _selfEvaluationText = "";
    private string _originalSkillsHtml = "";
    private string _originalSkillsPlain = "";
    private string _originalSelfEvalHtml = "";
    private string _originalSelfEvalPlain = "";
    private string _activeSection = "basic";

    // Style settings edited in the Style tab (mirrors GlobalSettings)
    private string _fontFamily = "";
    private ResumeOption? _selectedFontOption;
    private string _themeColor = "#000000";
    private double _baseFontSize = 16;
    private double _headerSize = 18;
    private double _subheaderSize = 16;
    private double _lineHeight = 1.5;
    private double _sectionSpacing = 10;
    private double _paragraphSpacing = 12;
    private double _pagePadding = 32;
    private bool _useIconMode = true;
    private bool _centerSubtitle = true;
    private ResumeOption? _selectedDateFormatOption;

    public ResumeViewModel(MainViewModel main)
    {
        _main = main;
        _localization = LocalizationService.Instance;
        _store = new ResumeStore();
        try { _store.EnsureDirectory(); } catch { /* surfaced on first save */ }

        _localization.LanguageChanged += OnLanguageChanged;

        foreach (var template in ResumeTemplates.All)
        {
            var option = new ResumeTemplateOption { Id = template.Id };
            option.Refresh(_localization.CurrentLanguage);
            TemplateOptions.Add(option);
        }
        BuildStyleOptions();

        CustomFields.CollectionChanged += OnCustomFieldsChanged;
        Experience.CollectionChanged += OnExperienceChanged;
        Education.CollectionChanged += OnEducationChanged;
        Projects.CollectionChanged += OnProjectsChanged;
        Publications.CollectionChanged += OnPublicationsChanged;
        CustomSections.CollectionChanged += OnCustomSectionsChanged;

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };

        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _pollTimer.Tick += async (_, _) => await PollExternalChangesAsync();

        NewResumeCommand = ReactiveCommand.Create(NewResume);
        ImportResumeCommand = ReactiveCommand.CreateFromTask(ImportResumeAsync);
        RefreshCommand = ReactiveCommand.Create(() => RefreshListFromDisk(reloadIfChanged: true, selectFirstWhenEmptySelection: true));
        DeleteResumeCommand = ReactiveCommand.CreateFromTask<ResumeListItem?>(DeleteResumeAsync);
        ExportPdfCommand = ReactiveCommand.CreateFromTask(ExportPdfAsync);
        ExportHtmlCommand = ReactiveCommand.CreateFromTask(ExportHtmlAsync);
        ExportMarkdownCommand = ReactiveCommand.CreateFromTask(ExportMarkdownAsync);
        ExportJsonCommand = ReactiveCommand.CreateFromTask(ExportJsonAsync);
        OpenInEditorCommand = ReactiveCommand.CreateFromTask(OpenInEditorAsync);
        ShowMcpInfoCommand = ReactiveCommand.CreateFromTask(ShowMcpInfoAsync);
        SaveCommand = ReactiveCommand.Create(SaveNow);
        ShowOptimizeDialogCommand = ReactiveCommand.CreateFromTask(ShowOptimizeDialogAsync);
        SetThemeColorCommand = ReactiveCommand.Create<string?>(color =>
        {
            if (!string.IsNullOrWhiteSpace(color)) ThemeColor = color.Trim();
        });
        ResetStyleCommand = ReactiveCommand.Create(ResetStyleToTemplateDefaults);
        SelectSectionCommand = ReactiveCommand.Create<string?>(section => ActiveSection = string.IsNullOrWhiteSpace(section) ? "basic" : section);

        AddCustomFieldCommand = ReactiveCommand.Create(AddCustomField);
        RemoveCustomFieldCommand = ReactiveCommand.Create<CustomFieldEditor>(item => CustomFields.Remove(item));
        AddExperienceCommand = ReactiveCommand.Create(() => Experience.Add(new ExperienceEditor { Id = ResumeOperations.NewId(), Visible = true }));
        RemoveExperienceCommand = ReactiveCommand.Create<ExperienceEditor>(item => Experience.Remove(item));
        AddEducationCommand = ReactiveCommand.Create(() => Education.Add(new EducationEditor { Id = ResumeOperations.NewId(), Visible = true }));
        RemoveEducationCommand = ReactiveCommand.Create<EducationEditor>(item => Education.Remove(item));
        AddProjectCommand = ReactiveCommand.Create(() => Projects.Add(new ProjectEditor { Id = ResumeOperations.NewId(), Visible = true }));
        RemoveProjectCommand = ReactiveCommand.Create<ProjectEditor>(item => Projects.Remove(item));
        AddPublicationCommand = ReactiveCommand.Create(() => Publications.Add(new PublicationEditor { Id = ResumeOperations.NewId(), Visible = true }));
        RemovePublicationCommand = ReactiveCommand.Create<PublicationEditor>(item => Publications.Remove(item));
        AddCustomSectionCommand = ReactiveCommand.Create(AddCustomSection);
        RemoveCustomSectionCommand = ReactiveCommand.Create<CustomSectionEditor>(RemoveCustomSection);
        AddCustomItemCommand = ReactiveCommand.Create<CustomSectionEditor>(section => section.Items.Add(new CustomItemEditor { Id = ResumeOperations.NewId(), Visible = true }));
        RemoveCustomItemCommand = ReactiveCommand.Create<CustomItemEditor>(RemoveCustomItem);

        StatusMessage = _localization.GetString("resume_status_ready");
        try
        {
            var seedLanguage = _localization.CurrentLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
            ResumeSample.EnsureSeeded(_store, seedLanguage);
        }
        catch
        {
            // Seeding the sample resume is best-effort and must never block startup.
        }
        _lastSeenSignature = _store.ComputeSignature();
        RefreshListFromDisk(reloadIfChanged: false, selectFirstWhenEmptySelection: true);
        _pollTimer.Start();
    }

    // ---------------------------------------------------------------------
    // Collections & properties
    // ---------------------------------------------------------------------

    public ObservableCollection<ResumeListItem> Resumes { get; } = new();
    public ObservableCollection<ResumeTemplateOption> TemplateOptions { get; } = new();
    public ObservableCollection<ResumeOption> FontOptions { get; } = new();
    public ObservableCollection<ResumeOption> DateFormatOptions { get; } = new();

    /// <summary>Preset theme colours shown as clickable swatches.</summary>
    public IReadOnlyList<ResumeColorOption> ThemeColorPresets { get; } = new List<ResumeColorOption>
    {
        new() { Hex = "#000000" }, new() { Hex = "#1A1A1A" }, new() { Hex = "#333333" }, new() { Hex = "#4D4D4D" },
        new() { Hex = "#666666" }, new() { Hex = "#808080" }, new() { Hex = "#111827" }, new() { Hex = "#0F172A" },
        new() { Hex = "#0047AB" }, new() { Hex = "#1E3A8A" }, new() { Hex = "#0369A1" }, new() { Hex = "#0F766E" },
        new() { Hex = "#2E8B57" }, new() { Hex = "#4B0082" }, new() { Hex = "#6D28D9" }, new() { Hex = "#8B0000" },
        new() { Hex = "#B91C1C" }, new() { Hex = "#C2410C" }, new() { Hex = "#FF4500" },
    };
    public ObservableCollection<CustomFieldEditor> CustomFields { get; } = new();
    public ObservableCollection<ExperienceEditor> Experience { get; } = new();
    public ObservableCollection<EducationEditor> Education { get; } = new();
    public ObservableCollection<ProjectEditor> Projects { get; } = new();
    public ObservableCollection<PublicationEditor> Publications { get; } = new();
    public ObservableCollection<CustomSectionEditor> CustomSections { get; } = new();

    /// <summary>The resume document currently being edited (fed to the WYSIWYG preview control).</summary>
    public ResumeDocument? CurrentDocument => _currentDocument;

    /// <summary>Incremented whenever the preview needs to be rebuilt (edits, template change, reload).</summary>
    public int PreviewVersion => _previewVersion;

    /// <summary>Whether a snapshot from the last optimization is available to restore.</summary>
    public bool CanUndoOptimization => _lastOptimizeSnapshot != null;

    public string StatusMessage
    {
        get => _statusMessage;
        set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public string DataDirText => _store.DataDir;

    public bool HasNoResumes => Resumes.Count == 0;

    public bool HasDocument => _currentDocument != null;

    /// <summary>Currently selected editor section pill (basic, skills, selfEvaluation, experience, ...).</summary>
    public string ActiveSection
    {
        get => _activeSection;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "basic" : value;
            if (_activeSection == normalized) return;
            this.RaiseAndSetIfChanged(ref _activeSection, normalized);
            this.RaisePropertyChanged(nameof(IsBasicSection));
            this.RaisePropertyChanged(nameof(IsSkillsSection));
            this.RaisePropertyChanged(nameof(IsSelfEvaluationSection));
            this.RaisePropertyChanged(nameof(IsExperienceSection));
            this.RaisePropertyChanged(nameof(IsProjectsSection));
            this.RaisePropertyChanged(nameof(IsEducationSection));
            this.RaisePropertyChanged(nameof(IsPublicationsSection));
            this.RaisePropertyChanged(nameof(IsCustomSection));
            this.RaisePropertyChanged(nameof(IsStyleSection));
        }
    }

    // ---------------------------------------------------------------------
    // Style settings (GlobalSettings)
    // ---------------------------------------------------------------------

    public string FontFamily => _fontFamily;

    public ResumeOption? SelectedFontOption
    {
        get => _selectedFontOption;
        set
        {
            if (ReferenceEquals(_selectedFontOption, value)) return;
            this.RaiseAndSetIfChanged(ref _selectedFontOption, value);
            var raw = value?.Value ?? "";
            if (string.Equals(_fontFamily, raw, StringComparison.Ordinal)) return;
            _fontFamily = raw;
            this.RaisePropertyChanged(nameof(FontFamily));
            OnEdited();
        }
    }

    public string ThemeColor
    {
        get => _themeColor;
        set
        {
            var next = value ?? "";
            if (_themeColor == next) return;
            this.RaiseAndSetIfChanged(ref _themeColor, next);
            OnEdited();
        }
    }

    public double BaseFontSize
    {
        get => _baseFontSize;
        set { var v = Math.Clamp(value, 8, 40); if (Math.Abs(_baseFontSize - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _baseFontSize, v); OnEdited(); }
    }

    public double HeaderSize
    {
        get => _headerSize;
        set { var v = Math.Clamp(value, 8, 60); if (Math.Abs(_headerSize - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _headerSize, v); OnEdited(); }
    }

    public double SubheaderSize
    {
        get => _subheaderSize;
        set { var v = Math.Clamp(value, 8, 48); if (Math.Abs(_subheaderSize - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _subheaderSize, v); OnEdited(); }
    }

    public double LineHeight
    {
        get => _lineHeight;
        set { var v = Math.Clamp(value, 1.1, 2.2); if (Math.Abs(_lineHeight - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _lineHeight, v); OnEdited(); }
    }

    public double SectionSpacing
    {
        get => _sectionSpacing;
        set { var v = Math.Clamp(value, 0, 120); if (Math.Abs(_sectionSpacing - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _sectionSpacing, v); OnEdited(); }
    }

    public double ParagraphSpacing
    {
        get => _paragraphSpacing;
        set { var v = Math.Clamp(value, 0, 80); if (Math.Abs(_paragraphSpacing - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _paragraphSpacing, v); OnEdited(); }
    }

    public double PagePadding
    {
        get => _pagePadding;
        set { var v = Math.Clamp(value, 0, 120); if (Math.Abs(_pagePadding - v) < 0.001) return; this.RaiseAndSetIfChanged(ref _pagePadding, v); OnEdited(); }
    }

    public bool UseIconMode
    {
        get => _useIconMode;
        set { if (_useIconMode == value) return; this.RaiseAndSetIfChanged(ref _useIconMode, value); OnEdited(); }
    }

    public bool CenterSubtitle
    {
        get => _centerSubtitle;
        set { if (_centerSubtitle == value) return; this.RaiseAndSetIfChanged(ref _centerSubtitle, value); OnEdited(); }
    }

    public ResumeOption? SelectedDateFormatOption
    {
        get => _selectedDateFormatOption;
        set
        {
            if (ReferenceEquals(_selectedDateFormatOption, value)) return;
            this.RaiseAndSetIfChanged(ref _selectedDateFormatOption, value);
            OnEdited();
        }
    }

    private void BuildStyleOptions()
    {
        var en = !_localization.CurrentLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        FontOptions.Clear();
        FontOptions.Add(new ResumeOption { Value = "", Label = en ? "System default" : "系统默认" });
        FontOptions.Add(new ResumeOption { Value = "Microsoft YaHei, PingFang SC, Hiragino Sans GB, sans-serif", Label = "微软雅黑 / Microsoft YaHei" });
        FontOptions.Add(new ResumeOption { Value = "PingFang SC, Hiragino Sans GB, Microsoft YaHei, sans-serif", Label = "苹方 / PingFang SC" });
        FontOptions.Add(new ResumeOption { Value = "Noto Sans SC, Source Han Sans SC, Microsoft YaHei, sans-serif", Label = "思源黑体 / Noto Sans SC" });
        FontOptions.Add(new ResumeOption { Value = "SimSun, Songti SC, Noto Serif SC, serif", Label = "宋体 / SimSun" });
        FontOptions.Add(new ResumeOption { Value = "Noto Serif SC, Songti SC, SimSun, serif", Label = "宋体衬线 / Noto Serif" });
        FontOptions.Add(new ResumeOption { Value = "KaiTi, STKaiti, simkai, serif", Label = "楷体 / KaiTi" });
        FontOptions.Add(new ResumeOption { Value = "FangSong, STFangsong, simfang, serif", Label = "仿宋 / FangSong" });
        FontOptions.Add(new ResumeOption { Value = "Arial, Helvetica, Microsoft YaHei, sans-serif", Label = "Arial / Helvetica" });
        FontOptions.Add(new ResumeOption { Value = "Georgia, Times New Roman, SimSun, serif", Label = "Georgia" });
        FontOptions.Add(new ResumeOption { Value = "Times New Roman, Georgia, SimSun, serif", Label = "Times New Roman" });
        FontOptions.Add(new ResumeOption { Value = "Consolas, Cascadia Code, monospace", Label = "Consolas / 等宽" });

        DateFormatOptions.Clear();
        DateFormatOptions.Add(new ResumeOption { Value = "", Label = en ? "Keep original" : "跟随原文" });
        foreach (var format in new[] { "YYYY/MM", "YYYY.MM", "YYYY-MM", "MM/YYYY", "short-month" })
        {
            var label = format == "short-month" ? (en ? "Short month (Jan 2025)" : "短月份（2025年01月）") : format;
            DateFormatOptions.Add(new ResumeOption { Value = format, Label = label });
        }
    }

    private void LoadStyleSettingsFromDocument(ResumeDocument doc)
    {
        var wasLoading = _isLoading;
        _isLoading = true;
        try
        {
            var gs = doc.GlobalSettings ?? new GlobalSettings();
            ThemeColor = string.IsNullOrWhiteSpace(gs.ThemeColor) ? "#000000" : gs.ThemeColor;
            _fontFamily = gs.FontFamily?.Trim() ?? "";
            var fontMatch = FontOptions.FirstOrDefault(o => string.Equals(o.Value, _fontFamily, StringComparison.OrdinalIgnoreCase));
            if (fontMatch == null && _fontFamily.Length > 0)
            {
                fontMatch = new ResumeOption { Value = _fontFamily, Label = _fontFamily };
                FontOptions.Add(fontMatch);
            }
            SelectedFontOption = fontMatch ?? FontOptions.FirstOrDefault();
            BaseFontSize = gs.BaseFontSize <= 0 ? 16 : gs.BaseFontSize;
            HeaderSize = gs.HeaderSize <= 0 ? 18 : gs.HeaderSize;
            SubheaderSize = gs.SubheaderSize <= 0 ? 16 : gs.SubheaderSize;
            LineHeight = gs.LineHeight <= 0 ? 1.5 : gs.LineHeight;
            SectionSpacing = Math.Max(0, gs.SectionSpacing);
            ParagraphSpacing = Math.Max(0, gs.ParagraphSpacing);
            PagePadding = Math.Max(0, gs.PagePadding);
            UseIconMode = gs.UseIconMode;
            CenterSubtitle = gs.CenterSubtitle;
            var df = ResumeText.NormalizeDateFormat(gs.DateFormat) ?? "";
            var dateMatch = DateFormatOptions.FirstOrDefault(o => string.Equals(o.Value, df, StringComparison.Ordinal)) ?? DateFormatOptions.FirstOrDefault();
            SelectedDateFormatOption = dateMatch;
        }
        finally
        {
            _isLoading = wasLoading;
        }
    }

    private void ResetStyleToTemplateDefaults()
    {
        if (_currentDocument == null) return;
        CommitStyleToDocument();
        ResumeOperations.ApplyTemplate(_currentDocument, SelectedTemplate?.Id ?? _currentDocument.TemplateId ?? "classic", null);
        LoadStyleSettingsFromDocument(_currentDocument);
        OnEdited();
    }

    private void CommitStyleToDocument()
    {
        if (_currentDocument == null) return;
        var gs = _currentDocument.GlobalSettings ??= new GlobalSettings();
        gs.ThemeColor = string.IsNullOrWhiteSpace(ThemeColor) ? "#000000" : ThemeColor.Trim();
        gs.FontFamily = string.IsNullOrWhiteSpace(FontFamily) ? null : FontFamily.Trim();
        gs.BaseFontSize = Math.Clamp(BaseFontSize <= 0 ? 16 : BaseFontSize, 8, 40);
        gs.HeaderSize = Math.Clamp(HeaderSize <= 0 ? 18 : HeaderSize, 8, 60);
        gs.SubheaderSize = Math.Clamp(SubheaderSize <= 0 ? 16 : SubheaderSize, 8, 48);
        gs.LineHeight = Math.Clamp(LineHeight <= 0 ? 1.5 : LineHeight, 1.1, 2.2);
        gs.SectionSpacing = Math.Clamp(SectionSpacing, 0, 120);
        gs.ParagraphSpacing = Math.Clamp(ParagraphSpacing, 0, 80);
        gs.PagePadding = Math.Clamp(PagePadding, 0, 120);
        gs.UseIconMode = UseIconMode;
        gs.CenterSubtitle = CenterSubtitle;
        var df = SelectedDateFormatOption?.Value;
        gs.DateFormat = string.IsNullOrWhiteSpace(df) ? null : df;
    }

    public bool IsBasicSection => ActiveSection == "basic";
    public bool IsSkillsSection => ActiveSection == "skills";
    public bool IsSelfEvaluationSection => ActiveSection == "selfEvaluation";
    public bool IsExperienceSection => ActiveSection == "experience";
    public bool IsProjectsSection => ActiveSection == "projects";
    public bool IsEducationSection => ActiveSection == "education";
    public bool IsPublicationsSection => ActiveSection == "publications";
    public bool IsCustomSection => ActiveSection == "custom";
    public bool IsStyleSection => ActiveSection == "style";

    public bool HasNoExperience => Experience.Count == 0;
    public bool HasNoProjects => Projects.Count == 0;
    public bool HasNoEducation => Education.Count == 0;
    public bool HasNoPublications => Publications.Count == 0;
    public bool HasNoCustomSections => CustomSections.Count == 0;

    private void RaiseCollectionFlags()
    {
        this.RaisePropertyChanged(nameof(HasNoExperience));
        this.RaisePropertyChanged(nameof(HasNoProjects));
        this.RaisePropertyChanged(nameof(HasNoEducation));
        this.RaisePropertyChanged(nameof(HasNoPublications));
        this.RaisePropertyChanged(nameof(HasNoCustomSections));
    }

    public ResumeListItem? SelectedResume
    {
        get => _selectedResume;
        set
        {
            if (ReferenceEquals(_selectedResume, value)) return;
            if (_suppressSelection || _isLoading)
            {
                this.RaiseAndSetIfChanged(ref _selectedResume, value);
                return;
            }
            if (_isDirty && _currentDocument != null) SaveNow();
            this.RaiseAndSetIfChanged(ref _selectedResume, value);
            if (value != null) LoadRecordById(value.Id);
            else ClearDocumentState();
        }
    }

    public ResumeTemplateOption? SelectedTemplate
    {
        get => _selectedTemplate;
        set
        {
            if (ReferenceEquals(_selectedTemplate, value)) return;
            this.RaiseAndSetIfChanged(ref _selectedTemplate, value);
            if (_isLoading || value == null || _currentDocument == null) return;
            ResumeOperations.ApplyTemplate(_currentDocument, value.Id, null);
            LoadStyleSettingsFromDocument(_currentDocument);
            OnEdited();
        }
    }

    public string Title { get => _title; set { this.RaiseAndSetIfChanged(ref _title, value); OnEdited(); } }
    public string Name { get => _name; set { this.RaiseAndSetIfChanged(ref _name, value); OnEdited(); } }
    public string Headline { get => _headline; set { this.RaiseAndSetIfChanged(ref _headline, value); OnEdited(); } }
    public string Email { get => _email; set { this.RaiseAndSetIfChanged(ref _email, value); OnEdited(); } }
    public string Phone { get => _phone; set { this.RaiseAndSetIfChanged(ref _phone, value); OnEdited(); } }
    public string Location { get => _location; set { this.RaiseAndSetIfChanged(ref _location, value); OnEdited(); } }
    public string BirthDate { get => _birthDate; set { this.RaiseAndSetIfChanged(ref _birthDate, value); OnEdited(); } }
    public string EmploymentStatus { get => _employmentStatus; set { this.RaiseAndSetIfChanged(ref _employmentStatus, value); OnEdited(); } }
    public string SkillsText { get => _skillsText; set { this.RaiseAndSetIfChanged(ref _skillsText, value); OnEdited(); } }
    public string SelfEvaluationText { get => _selfEvaluationText; set { this.RaiseAndSetIfChanged(ref _selfEvaluationText, value); OnEdited(); } }

    // ---------------------------------------------------------------------
    // Commands
    // ---------------------------------------------------------------------

    public ReactiveCommand<Unit, Unit> NewResumeCommand { get; }
    public ReactiveCommand<Unit, Unit> ImportResumeCommand { get; }
    public ReactiveCommand<Unit, Unit> RefreshCommand { get; }
    public ReactiveCommand<ResumeListItem?, Unit> DeleteResumeCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportPdfCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportHtmlCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportMarkdownCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportJsonCommand { get; }
    public ReactiveCommand<Unit, Unit> OpenInEditorCommand { get; }
    public ReactiveCommand<Unit, Unit> ShowMcpInfoCommand { get; }
    public ReactiveCommand<Unit, Unit> SaveCommand { get; }
    public ReactiveCommand<Unit, Unit> ShowOptimizeDialogCommand { get; }
    public ReactiveCommand<string?, Unit> SetThemeColorCommand { get; }
    public ReactiveCommand<Unit, Unit> ResetStyleCommand { get; }
    public ReactiveCommand<string?, Unit> SelectSectionCommand { get; }
    public ReactiveCommand<Unit, Unit> AddCustomFieldCommand { get; }
    public ReactiveCommand<CustomFieldEditor, Unit> RemoveCustomFieldCommand { get; }
    public ReactiveCommand<Unit, Unit> AddExperienceCommand { get; }
    public ReactiveCommand<ExperienceEditor, Unit> RemoveExperienceCommand { get; }
    public ReactiveCommand<Unit, Unit> AddEducationCommand { get; }
    public ReactiveCommand<EducationEditor, Unit> RemoveEducationCommand { get; }
    public ReactiveCommand<Unit, Unit> AddProjectCommand { get; }
    public ReactiveCommand<ProjectEditor, Unit> RemoveProjectCommand { get; }
    public ReactiveCommand<Unit, Unit> AddPublicationCommand { get; }
    public ReactiveCommand<PublicationEditor, Unit> RemovePublicationCommand { get; }
    public ReactiveCommand<Unit, Unit> AddCustomSectionCommand { get; }
    public ReactiveCommand<CustomSectionEditor, Unit> RemoveCustomSectionCommand { get; }
    public ReactiveCommand<CustomSectionEditor, Unit> AddCustomItemCommand { get; }
    public ReactiveCommand<CustomItemEditor, Unit> RemoveCustomItemCommand { get; }

    // ---------------------------------------------------------------------
    // List / sync
    // ---------------------------------------------------------------------

    private static ResumeListItem CreateListItem(ResumeFileRecord record)
    {
        var doc = record.Document;
        return new ResumeListItem
        {
            Id = doc.Id,
            Title = doc.Title,
            Name = doc.Basic.Name,
            Headline = doc.Basic.Title,
            TemplateId = ResumeTemplates.Resolve(doc.TemplateId).Id,
            UpdatedAt = doc.UpdatedAt,
            CreatedAt = doc.CreatedAt,
            FileName = record.FileName,
            Signature = record.Signature,
        };
    }

    private void RefreshListFromDisk(bool reloadIfChanged, bool selectFirstWhenEmptySelection, string? focusId = null)
    {
        List<ResumeFileRecord> records;
        try { records = _store.ReadAll(); }
        catch (Exception ex) { StatusMessage = ex.Message; return; }

        var selectedId = focusId ?? _selectedResume?.Id ?? _currentDocument?.Id;
        var oldSignature = _loadedSignature;
        var reloaded = false;
        var needsPreview = false;

        _suppressSelection = true;
        try
        {
            Resumes.Clear();
            foreach (var record in records) Resumes.Add(CreateListItem(record));
            this.RaisePropertyChanged(nameof(HasNoResumes));

            ResumeFileRecord? targetRecord = null;
            if (selectedId != null)
                targetRecord = records.FirstOrDefault(r => string.Equals(r.Document.Id, selectedId, StringComparison.Ordinal));

            if (targetRecord == null && focusId == null && records.Count > 0 && (selectFirstWhenEmptySelection || _currentDocument == null))
            {
                targetRecord = records[0];
                selectedId = targetRecord.Document.Id;
            }

            if (targetRecord == null)
            {
                if (_currentDocument != null || _selectedResume != null)
                {
                    this.RaiseAndSetIfChanged(ref _selectedResume, null, nameof(SelectedResume));
                    ClearDocumentState();
                    needsPreview = true;
                }
            }
            else
            {
                var item = Resumes.FirstOrDefault(r => r.Id == targetRecord.Document.Id);
                this.RaiseAndSetIfChanged(ref _selectedResume, item, nameof(SelectedResume));
                var shouldLoad = focusId != null || _currentDocument == null || _currentDocument.Id != targetRecord.Document.Id;
                if (shouldLoad)
                {
                    LoadRecordIntoEditor(targetRecord);
                    needsPreview = true;
                }
                else if (reloadIfChanged && item != null && !string.Equals(item.Signature, oldSignature, StringComparison.Ordinal))
                {
                    LoadRecordIntoEditor(targetRecord);
                    reloaded = true;
                    needsPreview = true;
                }
            }
        }
        finally
        {
            _suppressSelection = false;
        }

        _lastSeenSignature = _store.ComputeSignature();
        if (needsPreview) UpdatePreview();
        if (reloaded) StatusMessage = _localization.GetString("resume_status_external_update");
    }

    private async Task PollExternalChangesAsync()
    {
        string signature;
        try { signature = await Task.Run(() => _store.ComputeSignature()); }
        catch { return; }
        if (string.Equals(signature, _lastSeenSignature, StringComparison.Ordinal)) return;
        if (_isDirty) SaveNow();
        RefreshListFromDisk(reloadIfChanged: true, selectFirstWhenEmptySelection: true);
    }

    private void LoadRecordById(string id)
    {
        ResumeFileRecord? record;
        try { record = _store.FindRecord(id, null); }
        catch (Exception ex) { StatusMessage = ex.Message; return; }
        if (record == null) { RefreshListFromDisk(false, false); return; }
        LoadRecordIntoEditor(record);
        UpdatePreview();
    }

    private void LoadRecordIntoEditor(ResumeFileRecord record)
    {
        _isLoading = true;
        try
        {
            _currentDocument = record.Document;
            _loadedSignature = record.Signature;
            _loadedTitle = record.Document.Title;
            _lastOptimizeSnapshot = null;
            this.RaisePropertyChanged(nameof(CanUndoOptimization));
            PopulateEditor(record.Document);
            _isDirty = false;
            _saveTimer.Stop();
            this.RaisePropertyChanged(nameof(HasDocument));
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void UpdatePreview()
    {
        _previewVersion++;
        this.RaisePropertyChanged(nameof(PreviewVersion));
        this.RaisePropertyChanged(nameof(CurrentDocument));
    }

    // ---------------------------------------------------------------------
    // Editor population / syncing
    // ---------------------------------------------------------------------

    private void PopulateEditor(ResumeDocument doc)
    {
        Title = doc.Title;
        Name = doc.Basic.Name;
        Headline = doc.Basic.Title;
        Email = doc.Basic.Email;
        Phone = doc.Basic.Phone;
        Location = doc.Basic.Location;
        BirthDate = doc.Basic.BirthDate;
        EmploymentStatus = doc.Basic.EmployementStatus;

        var templateId = ResumeTemplates.Resolve(doc.TemplateId).Id;
        SelectedTemplate = TemplateOptions.FirstOrDefault(t => t.Id == templateId) ?? TemplateOptions.FirstOrDefault();

        (_originalSkillsPlain, _originalSkillsHtml) = ResumeEditorText.Load(doc.SkillContent);
        SkillsText = _originalSkillsPlain;
        (_originalSelfEvalPlain, _originalSelfEvalHtml) = ResumeEditorText.Load(doc.SelfEvaluationContent);
        SelfEvaluationText = _originalSelfEvalPlain;
        LoadStyleSettingsFromDocument(doc);

        CustomFields.Clear();
        foreach (var field in doc.Basic.CustomFields)
        {
            CustomFields.Add(new CustomFieldEditor
            {
                Id = field.Id,
                Label = field.Label,
                Value = field.Value,
                Icon = field.Icon ?? "Globe",
                Visible = field.Visible,
                Custom = field.Custom,
                DisplayLabel = field.DisplayLabel,
                Source = field,
            });
        }

        Experience.Clear();
        foreach (var item in doc.Experience)
        {
            var (plain, html) = ResumeEditorText.Load(item.Details);
            Experience.Add(new ExperienceEditor
            {
                Id = item.Id,
                Company = item.Company,
                Position = item.Position,
                Date = item.Date,
                DetailsText = plain,
                OriginalDetailsPlain = plain,
                OriginalDetailsHtml = html,
                Visible = item.Visible,
                Logo = item.Logo,
                Source = item,
            });
        }

        Education.Clear();
        foreach (var item in doc.Education)
        {
            var (plain, html) = ResumeEditorText.Load(item.Description);
            Education.Add(new EducationEditor
            {
                Id = item.Id,
                School = item.School,
                Major = item.Major,
                Degree = item.Degree,
                StartDate = item.StartDate,
                EndDate = item.EndDate,
                Gpa = item.Gpa,
                DescriptionText = plain,
                OriginalDescriptionPlain = plain,
                OriginalDescriptionHtml = html,
                Visible = item.Visible,
                Logo = item.Logo,
                Source = item,
            });
        }

        Projects.Clear();
        foreach (var item in doc.Projects)
        {
            var (plain, html) = ResumeEditorText.Load(item.Description);
            Projects.Add(new ProjectEditor
            {
                Id = item.Id,
                Name = item.Name,
                Role = item.Role,
                Date = item.Date,
                DescriptionText = plain,
                OriginalDescriptionPlain = plain,
                OriginalDescriptionHtml = html,
                Link = item.Link,
                LinkLabel = item.LinkLabel,
                Visible = item.Visible,
                Source = item,
            });
        }

        Publications.Clear();
        foreach (var item in doc.Publications)
        {
            var (plain, html) = ResumeEditorText.Load(item.Description);
            Publications.Add(new PublicationEditor
            {
                Id = item.Id,
                Title = item.Title,
                Authors = item.Authors,
                HighlightedAuthor = item.HighlightedAuthor,
                Venue = item.Venue,
                Date = item.Date,
                Status = item.Status,
                Link = item.Link,
                DescriptionText = plain,
                OriginalDescriptionPlain = plain,
                OriginalDescriptionHtml = html,
                Visible = item.Visible,
                Source = item,
            });
        }

        CustomSections.Clear();
        var customIds = new List<string>();
        foreach (var menu in doc.MenuSections.Where(s => s.Id.StartsWith("custom", StringComparison.OrdinalIgnoreCase)).OrderBy(s => s.Order))
            if (!customIds.Contains(menu.Id)) customIds.Add(menu.Id);
        foreach (var key in doc.CustomData.Keys)
            if (!customIds.Contains(key)) customIds.Add(key);
        foreach (var id in customIds)
        {
            var menu = doc.MenuSections.FirstOrDefault(s => s.Id == id);
            var section = new CustomSectionEditor
            {
                Id = id,
                Title = menu != null && !string.IsNullOrWhiteSpace(menu.Title)
                    ? menu.Title
                    : ResumeOperations.LocalSectionTitle("custom", ResumeOperations.DetectLanguage(doc)),
            };
            if (doc.CustomData.TryGetValue(id, out var items))
            {
                foreach (var item in items)
                {
                    var (plain, html) = ResumeEditorText.Load(item.Description);
                    section.Items.Add(new CustomItemEditor
                    {
                        Id = item.Id,
                        Title = item.Title,
                        Subtitle = item.Subtitle,
                        DateRange = item.DateRange,
                        DescriptionText = plain,
                        OriginalDescriptionPlain = plain,
                        OriginalDescriptionHtml = html,
                        Visible = item.Visible,
                        Source = item,
                    });
                }
            }
            CustomSections.Add(section);
        }

        RaiseEditorFieldProperties();
        RaiseCollectionFlags();
    }

    private void RaiseEditorFieldProperties()
    {
        this.RaisePropertyChanged(nameof(Title));
        this.RaisePropertyChanged(nameof(Name));
        this.RaisePropertyChanged(nameof(Headline));
        this.RaisePropertyChanged(nameof(Email));
        this.RaisePropertyChanged(nameof(Phone));
        this.RaisePropertyChanged(nameof(Location));
        this.RaisePropertyChanged(nameof(BirthDate));
        this.RaisePropertyChanged(nameof(EmploymentStatus));
        this.RaisePropertyChanged(nameof(SkillsText));
        this.RaisePropertyChanged(nameof(SelfEvaluationText));
    }

    private void ClearEditorFields()
    {
        _isLoading = true;
        try
        {
            Title = "";
            Name = "";
            Headline = "";
            Email = "";
            Phone = "";
            Location = "";
            BirthDate = "";
            EmploymentStatus = "";
            SkillsText = "";
            SelfEvaluationText = "";
            _originalSkillsHtml = _originalSkillsPlain = "";
            _originalSelfEvalHtml = _originalSelfEvalPlain = "";
            CustomFields.Clear();
            Experience.Clear();
            Education.Clear();
            Projects.Clear();
            Publications.Clear();
            CustomSections.Clear();
            SelectedTemplate = TemplateOptions.FirstOrDefault();
            ThemeColor = "#000000";
            _fontFamily = "";
            SelectedFontOption = FontOptions.FirstOrDefault();
            BaseFontSize = 16;
            HeaderSize = 18;
            SubheaderSize = 16;
            LineHeight = 1.5;
            SectionSpacing = 10;
            ParagraphSpacing = 12;
            PagePadding = 32;
            UseIconMode = true;
            CenterSubtitle = true;
            SelectedDateFormatOption = DateFormatOptions.FirstOrDefault();
            ActiveSection = "basic";
            RaiseCollectionFlags();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ClearDocumentState()
    {
        _currentDocument = null;
        _loadedSignature = "";
        _loadedTitle = "";
        _lastOptimizeSnapshot = null;
        this.RaisePropertyChanged(nameof(CanUndoOptimization));
        _isDirty = false;
        _saveTimer.Stop();
        ClearEditorFields();
        this.RaisePropertyChanged(nameof(HasDocument));
        UpdatePreview();
    }

    private void OnEdited()
    {
        if (_isLoading || _currentDocument == null) return;
        try
        {
            ApplyEditorsToDocument();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }
        UpdatePreview();
        _isDirty = true;
        StatusMessage = _localization.GetString("resume_status_saving");
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void ApplyEditorsToDocument()
    {
        if (_currentDocument == null) return;
        var doc = _currentDocument;

        if (string.IsNullOrWhiteSpace(doc.Id)) doc.Id = ResumeOperations.NewId();
        doc.TemplateId = SelectedTemplate?.Id ?? doc.TemplateId ?? "classic";
        doc.Title = string.IsNullOrWhiteSpace(Title) ? _localization.GetString("resume_untitled") : Title.Trim();
        CommitStyleToDocument();
        if (ActiveSection != "custom" && ActiveSection != "style")
            doc.ActiveSection = ActiveSection;

        var basic = doc.Basic;
        basic.Name = Name ?? "";
        basic.Title = Headline ?? "";
        basic.Email = Email ?? "";
        basic.Phone = Phone ?? "";
        basic.Location = Location ?? "";
        basic.BirthDate = BirthDate ?? "";
        basic.EmployementStatus = EmploymentStatus ?? "";
        basic.CustomFields = CustomFields.Select(editor =>
        {
            var model = editor.Source ?? new CustomField();
            model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
            model.Label = (editor.Label ?? "").Trim();
            model.Value = (editor.Value ?? "").Trim();
            model.Icon = string.IsNullOrWhiteSpace(editor.Icon) ? "Globe" : editor.Icon;
            model.Visible = editor.Visible;
            model.Custom = true;
            model.DisplayLabel = editor.DisplayLabel;
            editor.Id = model.Id;
            editor.Source = model;
            return model;
        }).ToList();

        doc.SkillContent = ResumeEditorText.ToSkillHtml(SkillsText, _originalSkillsPlain, _originalSkillsHtml);
        doc.SelfEvaluationContent = ResumeEditorText.ToBulletHtml(SelfEvaluationText, _originalSelfEvalPlain, _originalSelfEvalHtml);

        doc.Experience = Experience.Select(editor =>
        {
            var model = editor.Source ?? new ExperienceItem();
            model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
            model.Company = (editor.Company ?? "").Trim();
            model.Position = (editor.Position ?? "").Trim();
            model.Date = (editor.Date ?? "").Trim();
            model.Details = ResumeEditorText.ToBulletHtml(editor.DetailsText, editor.OriginalDetailsPlain, editor.OriginalDetailsHtml);
            model.Visible = editor.Visible;
            model.Logo = editor.Logo;
            editor.Id = model.Id;
            editor.Source = model;
            return model;
        }).ToList();

        doc.Education = Education.Select(editor =>
        {
            var model = editor.Source ?? new EducationItem();
            model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
            model.School = (editor.School ?? "").Trim();
            model.Major = (editor.Major ?? "").Trim();
            model.Degree = (editor.Degree ?? "").Trim();
            model.StartDate = (editor.StartDate ?? "").Trim();
            model.EndDate = (editor.EndDate ?? "").Trim();
            model.Gpa = (editor.Gpa ?? "").Trim();
            model.Description = ResumeEditorText.ToBulletHtml(editor.DescriptionText, editor.OriginalDescriptionPlain, editor.OriginalDescriptionHtml);
            model.Visible = editor.Visible;
            model.Logo = editor.Logo;
            editor.Id = model.Id;
            editor.Source = model;
            return model;
        }).ToList();

        doc.Projects = Projects.Select(editor =>
        {
            var model = editor.Source ?? new ProjectItem();
            model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
            model.Name = (editor.Name ?? "").Trim();
            model.Role = (editor.Role ?? "").Trim();
            model.Date = (editor.Date ?? "").Trim();
            model.Description = ResumeEditorText.ToBulletHtml(editor.DescriptionText, editor.OriginalDescriptionPlain, editor.OriginalDescriptionHtml);
            model.Link = (editor.Link ?? "").Trim();
            model.LinkLabel = (editor.LinkLabel ?? "").Trim();
            model.Visible = editor.Visible;
            editor.Id = model.Id;
            editor.Source = model;
            return model;
        }).ToList();

        doc.Publications = Publications.Select(editor =>
        {
            var model = editor.Source ?? new PublicationItem();
            model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
            model.Title = (editor.Title ?? "").Trim();
            model.Authors = (editor.Authors ?? "").Trim();
            model.HighlightedAuthor = (editor.HighlightedAuthor ?? "").Trim();
            model.Venue = (editor.Venue ?? "").Trim();
            model.Date = (editor.Date ?? "").Trim();
            model.Status = (editor.Status ?? "").Trim();
            model.Link = (editor.Link ?? "").Trim();
            model.Description = ResumeEditorText.ToBulletHtml(editor.DescriptionText, editor.OriginalDescriptionPlain, editor.OriginalDescriptionHtml);
            model.Visible = editor.Visible;
            editor.Id = model.Id;
            editor.Source = model;
            return model;
        }).ToList();

        var customData = new Dictionary<string, List<CustomItem>>();
        var keptCustomIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in CustomSections)
        {
            if (string.IsNullOrWhiteSpace(section.Id)) section.Id = "custom-" + ResumeOperations.NewId()[..8];
            var sectionId = section.Id;
            keptCustomIds.Add(sectionId);
            var sectionTitle = string.IsNullOrWhiteSpace(section.Title)
                ? ResumeOperations.LocalSectionTitle("custom", CurrentUiLocale())
                : section.Title.Trim();
            section.Title = sectionTitle;
            customData[sectionId] = section.Items.Select(editor =>
            {
                var model = editor.Source ?? new CustomItem();
                model.Id = string.IsNullOrWhiteSpace(editor.Id) ? ResumeOperations.NewId() : editor.Id;
                model.Title = (editor.Title ?? "").Trim();
                model.Subtitle = (editor.Subtitle ?? "").Trim();
                model.DateRange = (editor.DateRange ?? "").Trim();
                model.Description = ResumeEditorText.ToBulletHtml(editor.DescriptionText, editor.OriginalDescriptionPlain, editor.OriginalDescriptionHtml);
                model.Visible = editor.Visible;
                editor.Id = model.Id;
                editor.Source = model;
                return model;
            }).ToList();
        }
        doc.CustomData = customData;

        // Drop custom menu sections that were removed in the editor; update titles of kept ones.
        doc.MenuSections.RemoveAll(s =>
            s.Id.StartsWith("custom", StringComparison.OrdinalIgnoreCase) && !keptCustomIds.Contains(s.Id));
        foreach (var section in CustomSections)
        {
            var menu = doc.MenuSections.FirstOrDefault(s => s.Id == section.Id);
            if (menu == null)
            {
                menu = new MenuSection
                {
                    Id = section.Id,
                    Title = section.Title,
                    Icon = "📌",
                    Enabled = true,
                    Order = doc.MenuSections.Count,
                };
                doc.MenuSections.Add(menu);
            }
            else
            {
                menu.Title = section.Title;
            }
        }

        ResumeOperations.EnsureMenuSections(doc, ResumeOperations.DetectLanguage(doc));
    }

    private void SaveNow()
    {
        _saveTimer.Stop();
        if (_currentDocument == null) return;
        try
        {
            ApplyEditorsToDocument();
            _currentDocument.UpdatedAt = ResumeOperations.NowIso();
            if (string.IsNullOrWhiteSpace(_currentDocument.CreatedAt)) _currentDocument.CreatedAt = _currentDocument.UpdatedAt;
            var previousTitle = _loadedTitle;
            var path = _store.Save(_currentDocument, string.IsNullOrWhiteSpace(previousTitle) ? null : previousTitle);
            _loadedTitle = _currentDocument.Title;
            _loadedSignature = ResumeStore.GetFileSignature(path);
            _isDirty = false;

            if (_selectedResume != null)
            {
                _selectedResume.Title = _currentDocument.Title;
                _selectedResume.Name = _currentDocument.Basic.Name;
                _selectedResume.Headline = _currentDocument.Basic.Title;
                _selectedResume.TemplateId = ResumeTemplates.Resolve(_currentDocument.TemplateId).Id;
                _selectedResume.UpdatedAt = _currentDocument.UpdatedAt;
                _selectedResume.FileName = Path.GetFileName(path);
                _selectedResume.Signature = _loadedSignature;
            }
            _lastSeenSignature = _store.ComputeSignature();
            StatusMessage = $"{_localization.GetString("resume_status_saved")} {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_save_failed")}: {ex.Message}";
        }
    }

    /// <summary>Flushes pending edits; called when leaving the resume workspace or closing the app.</summary>
    public void FlushPendingSave()
    {
        if (_isDirty && _currentDocument != null) SaveNow();
    }

    // ---------------------------------------------------------------------
    // Direct manipulation from the WYSIWYG preview
    // ---------------------------------------------------------------------

    /// <summary>Applies an inline text edit made directly on the resume preview.</summary>
    public void ApplyPreviewTextEdit(PreviewTextTarget target, string newText)
    {
        if (_currentDocument == null) return;
        var text = newText ?? "";
        switch (target.Field)
        {
            case "name": Name = text.Trim(); return;
            case "headline": Headline = text.Trim(); return;
            case "contact:email": Email = text.Trim(); return;
            case "contact:phone": Phone = text.Trim(); return;
            case "contact:location": Location = text.Trim(); return;
            case "contact:birthDate": BirthDate = text.Trim(); return;
            case "contact:employementStatus": EmploymentStatus = text.Trim(); return;
            case "skills": SkillsText = text; return;
            case "selfEvaluation": SelfEvaluationText = text; return;
            case "sectionTitle":
                {
                    if (string.IsNullOrEmpty(target.SectionId)) return;
                    var section = _currentDocument.MenuSections.FirstOrDefault(s => s.Id == target.SectionId);
                    if (section == null) return;
                    section.Title = string.IsNullOrWhiteSpace(text)
                        ? ResumeOperations.LocalSectionTitle(section.Id, CurrentUiLocale())
                        : text.Trim();
                    OnEdited();
                    return;
                }
        }

        if (target.Field.StartsWith("custom:", StringComparison.Ordinal) && target.Field.EndsWith(":value", StringComparison.Ordinal))
        {
            var id = target.Field["custom:".Length..^":value".Length];
            var field = CustomFields.FirstOrDefault(f => f.Id == id);
            if (field != null) field.Value = text.Trim();
            return;
        }

        if (string.IsNullOrEmpty(target.SectionId) || string.IsNullOrEmpty(target.ItemId)) return;
        switch (target.SectionId)
        {
            case "experience":
                {
                    var item = Experience.FirstOrDefault(i => i.Id == target.ItemId);
                    if (item == null) return;
                    switch (target.Field)
                    {
                        case "company": item.Company = text.Trim(); break;
                        case "position": item.Position = text.Trim(); break;
                        case "date": item.Date = text.Trim(); break;
                        case "details": item.DetailsText = text; break;
                    }
                    return;
                }
            case "projects":
                {
                    var item = Projects.FirstOrDefault(i => i.Id == target.ItemId);
                    if (item == null) return;
                    switch (target.Field)
                    {
                        case "name": item.Name = text.Trim(); break;
                        case "role": item.Role = text.Trim(); break;
                        case "date": item.Date = text.Trim(); break;
                        case "link": item.Link = text.Trim(); break;
                        case "linkLabel": item.LinkLabel = text.Trim(); break;
                        case "description": item.DescriptionText = text; break;
                    }
                    return;
                }
            case "education":
                {
                    var item = Education.FirstOrDefault(i => i.Id == target.ItemId);
                    if (item == null) return;
                    switch (target.Field)
                    {
                        case "school": item.School = text.Trim(); break;
                        case "major": item.Major = text.Trim(); break;
                        case "degree": item.Degree = text.Trim(); break;
                        case "startDate": item.StartDate = text.Trim(); break;
                        case "endDate": item.EndDate = text.Trim(); break;
                        case "gpa": item.Gpa = text.Trim(); break;
                        case "description": item.DescriptionText = text; break;
                    }
                    return;
                }
            case "publications":
                {
                    var item = Publications.FirstOrDefault(i => i.Id == target.ItemId);
                    if (item == null) return;
                    switch (target.Field)
                    {
                        case "title": item.Title = text.Trim(); break;
                        case "authors": item.Authors = text.Trim(); break;
                        case "venue": item.Venue = text.Trim(); break;
                        case "date": item.Date = text.Trim(); break;
                        case "link": item.Link = text.Trim(); break;
                        case "description": item.DescriptionText = text; break;
                    }
                    return;
                }
            default:
                {
                    var section = CustomSections.FirstOrDefault(s => s.Id == target.SectionId);
                    var item = section?.Items.FirstOrDefault(i => i.Id == target.ItemId);
                    if (item == null) return;
                    switch (target.Field)
                    {
                        case "title": item.Title = text.Trim(); break;
                        case "subtitle": item.Subtitle = text.Trim(); break;
                        case "dateRange": item.DateRange = text.Trim(); break;
                        case "description": item.DescriptionText = text; break;
                    }
                    return;
                }
        }
    }

    /// <summary>Moves a section before another section (null = move to the end).</summary>
    public void ReorderSection(string sectionId, string? beforeSectionId)
    {
        if (_currentDocument == null || string.Equals(sectionId, beforeSectionId, StringComparison.Ordinal)) return;
        var doc = _currentDocument;
        var others = doc.MenuSections.Where(s => s.Id != "basic").OrderBy(s => s.Order).ToList();
        var dragged = others.FirstOrDefault(s => s.Id == sectionId);
        if (dragged == null) return;
        others.Remove(dragged);
        var index = beforeSectionId == null ? others.Count : others.FindIndex(s => s.Id == beforeSectionId);
        if (index < 0) index = others.Count;
        others.Insert(index, dragged);

        var ordered = new List<MenuSection>();
        var basic = doc.MenuSections.FirstOrDefault(s => s.Id == "basic");
        if (basic != null)
        {
            basic.Order = 0;
            ordered.Add(basic);
        }
        for (int i = 0; i < others.Count; i++)
        {
            others[i].Order = i + 1;
            ordered.Add(others[i]);
        }
        doc.MenuSections = ordered;
        OnEdited();
    }

    /// <summary>Moves an entry before another entry in the same section (null = move to the end).</summary>
    public void ReorderEntry(string sectionId, string itemId, string? beforeItemId)
    {
        if (_currentDocument == null || string.Equals(itemId, beforeItemId, StringComparison.Ordinal)) return;
        switch (sectionId)
        {
            case "experience":
                ReorderCollection(Experience, i => i.Id, itemId, beforeItemId);
                break;
            case "projects":
                ReorderCollection(Projects, i => i.Id, itemId, beforeItemId);
                break;
            case "education":
                ReorderCollection(Education, i => i.Id, itemId, beforeItemId);
                break;
            case "publications":
                ReorderCollection(Publications, i => i.Id, itemId, beforeItemId);
                break;
            default:
                {
                    var section = CustomSections.FirstOrDefault(s => s.Id == sectionId);
                    if (section != null) ReorderCollection(section.Items, i => i.Id, itemId, beforeItemId);
                    break;
                }
        }
    }

    private void ReorderCollection<T>(ObservableCollection<T> collection, Func<T, string> idOf, string itemId, string? beforeItemId)
    {
        var dragged = collection.FirstOrDefault(i => idOf(i) == itemId);
        if (dragged == null) return;
        var oldIndex = collection.IndexOf(dragged);
        var remaining = collection.Where(i => !ReferenceEquals(i, dragged)).ToList();
        int finalIndex;
        if (string.IsNullOrEmpty(beforeItemId)) finalIndex = remaining.Count;
        else
        {
            finalIndex = remaining.FindIndex(i => idOf(i) == beforeItemId);
            if (finalIndex < 0) finalIndex = remaining.Count;
        }
        if (oldIndex == finalIndex || finalIndex < 0 || finalIndex >= collection.Count) return;
        collection.Move(oldIndex, finalIndex);
    }

    /// <summary>Resizes the resume photo from the preview drag handle.</summary>
    public void ResizePhoto(double width, double height)
    {
        if (_currentDocument == null) return;
        var config = _currentDocument.Basic.PhotoConfig;
        config.Width = Math.Clamp(Math.Round(width), 24, 400);
        config.Height = Math.Clamp(Math.Round(height), 24, 500);
        OnEdited();
    }

    /// <summary>Moves the resume photo by a free offset (CSS pixels) from the preview drag gesture.</summary>
    public void MovePhoto(double offsetX, double offsetY)
    {
        if (_currentDocument == null) return;
        var config = _currentDocument.Basic.PhotoConfig;
        config.OffsetX = Math.Clamp(Math.Round(offsetX), -320, 320);
        config.OffsetY = Math.Clamp(Math.Round(offsetY), -400, 400);
        OnEdited();
    }

    // ---------------------------------------------------------------------
    // Collection / item change tracking
    // ---------------------------------------------------------------------

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_isLoading) OnEdited();
    }

    private void OnCustomFieldsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null) foreach (CustomFieldEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (CustomFieldEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        if (!_isLoading) OnEdited();
    }

    private void OnExperienceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move) { if (!_isLoading) OnEdited(); return; }
        if (e.NewItems != null) foreach (ExperienceEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (ExperienceEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        this.RaisePropertyChanged(nameof(HasNoExperience));
        if (!_isLoading) OnEdited();
    }

    private void OnEducationChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move) { if (!_isLoading) OnEdited(); return; }
        if (e.NewItems != null) foreach (EducationEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (EducationEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        this.RaisePropertyChanged(nameof(HasNoEducation));
        if (!_isLoading) OnEdited();
    }

    private void OnProjectsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move) { if (!_isLoading) OnEdited(); return; }
        if (e.NewItems != null) foreach (ProjectEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (ProjectEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        this.RaisePropertyChanged(nameof(HasNoProjects));
        if (!_isLoading) OnEdited();
    }

    private void OnPublicationsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move) { if (!_isLoading) OnEdited(); return; }
        if (e.NewItems != null) foreach (PublicationEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (PublicationEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        this.RaisePropertyChanged(nameof(HasNoPublications));
        if (!_isLoading) OnEdited();
    }

    private void OnCustomSectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (CustomSectionEditor section in e.NewItems)
            {
                section.PropertyChanged += OnItemPropertyChanged;
                section.Items.CollectionChanged += OnCustomItemsChanged;
                foreach (var item in section.Items) item.PropertyChanged += OnItemPropertyChanged;
            }
        }
        if (e.OldItems != null)
        {
            foreach (CustomSectionEditor section in e.OldItems)
            {
                section.PropertyChanged -= OnItemPropertyChanged;
                section.Items.CollectionChanged -= OnCustomItemsChanged;
                foreach (var item in section.Items) item.PropertyChanged -= OnItemPropertyChanged;
            }
        }
        this.RaisePropertyChanged(nameof(HasNoCustomSections));
        if (!_isLoading) OnEdited();
    }

    private void OnCustomItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move) { if (!_isLoading) OnEdited(); return; }
        if (e.NewItems != null) foreach (CustomItemEditor item in e.NewItems) item.PropertyChanged += OnItemPropertyChanged;
        if (e.OldItems != null) foreach (CustomItemEditor item in e.OldItems) item.PropertyChanged -= OnItemPropertyChanged;
        if (!_isLoading) OnEdited();
    }

    // ---------------------------------------------------------------------
    // Commands
    // ---------------------------------------------------------------------

    private void AddCustomField() =>
        CustomFields.Add(new CustomFieldEditor { Id = ResumeOperations.NewId(), Visible = true, Custom = true, Icon = "Globe" });

    private void AddCustomSection()
    {
        var lang = _localization.CurrentLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
        CustomSections.Add(new CustomSectionEditor
        {
            Id = "custom-" + ResumeOperations.NewId()[..8],
            Title = ResumeOperations.LocalSectionTitle("custom", lang),
        });
    }

    private void RemoveCustomSection(CustomSectionEditor section)
    {
        // Unsubscribe item handlers through collection changed automatically.
        CustomSections.Remove(section);
    }

    private void RemoveCustomItem(CustomItemEditor item)
    {
        foreach (var section in CustomSections)
        {
            if (section.Items.Remove(item)) return;
        }
    }

    private void NewResume()
    {
        if (_isDirty && _currentDocument != null) SaveNow();
        try
        {
            var lang = _localization.CurrentLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
            var doc = ResumeOperations.CreateBaseResume(lang, _localization.GetString("resume_new_default_title"));
            ResumeOperations.ApplyTemplate(doc, "classic");
            var now = ResumeOperations.NowIso();
            doc.CreatedAt = now;
            doc.UpdatedAt = now;
            _store.Save(doc);
            RefreshListFromDisk(reloadIfChanged: false, selectFirstWhenEmptySelection: true, focusId: doc.Id);
            StatusMessage = _localization.GetString("resume_status_new");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_save_failed")}: {ex.Message}";
        }
    }

    private async Task ImportResumeAsync()
    {
        if (_isDirty && _currentDocument != null) SaveNow();
        var files = await WindowService.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = _localization.GetString("resume_import"),
            AllowMultiple = true,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Resume JSON") { Patterns = new[] { "*.json" } },
                new FilePickerFileType("All Files") { Patterns = new[] { "*" } },
            },
        });
        if (files.Count == 0) return;

        var imported = 0;
        string? lastId = null;
        var errors = new List<string>();
        foreach (var file in files)
        {
            try
            {
                var record = _store.ImportFile(file.Path.LocalPath);
                imported++;
                lastId = record.Document.Id;
            }
            catch (Exception ex)
            {
                errors.Add($"{Path.GetFileName(file.Path.LocalPath)}: {ex.Message}");
            }
        }

        if (lastId != null)
            RefreshListFromDisk(reloadIfChanged: false, selectFirstWhenEmptySelection: true, focusId: lastId);
        else
            RefreshListFromDisk(reloadIfChanged: true, selectFirstWhenEmptySelection: true);

        StatusMessage = imported > 0
            ? $"{_localization.GetString("resume_status_imported")} {imported}" + (errors.Count > 0 ? $" ({errors.Count} !)" : "")
            : $"{_localization.GetString("resume_status_import_failed")}: {string.Join("; ", errors)}";
    }

    private async Task DeleteResumeAsync(ResumeListItem? item)
    {
        item ??= _selectedResume;
        if (item == null) return;
        var confirmed = await MainViewModel.ShowConfirmDialogAsync(_localization.GetString("resume_confirm_delete"));
        if (!confirmed) return;

        _saveTimer.Stop();
        _isDirty = false;
        var deletingCurrent = _currentDocument != null && string.Equals(_currentDocument.Id, item.Id, StringComparison.Ordinal);
        var ok = _store.Delete(item.Id);
        if (deletingCurrent)
        {
            _suppressSelection = true;
            this.RaiseAndSetIfChanged(ref _selectedResume, null, nameof(SelectedResume));
            _suppressSelection = false;
            ClearDocumentState();
        }
        RefreshListFromDisk(reloadIfChanged: false, selectFirstWhenEmptySelection: true);
        StatusMessage = ok
            ? _localization.GetString("resume_status_deleted")
            : _localization.GetString("resume_status_delete_failed");
    }

    private bool RequireDocument()
    {
        if (_currentDocument != null) return true;
        StatusMessage = _localization.GetString("resume_status_no_selection");
        return false;
    }

    private void PrepareForExport()
    {
        if (_isDirty) SaveNow();
        ApplyEditorsToDocument();
    }

    private async Task ExportPdfAsync()
    {
        if (!RequireDocument()) return;
        PrepareForExport();
        var file = await WindowService.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localization.GetString("resume_export_pdf"),
            FileTypeChoices = new[] { new FilePickerFileType("PDF Files") { Patterns = new[] { "*.pdf" } } },
            DefaultExtension = "pdf",
            SuggestedFileName = ResumeStore.SafeFileName(_currentDocument!.Title) + ".pdf",
        });
        if (file == null) { StatusMessage = _localization.GetString("save_cancelled"); return; }
        try
        {
            StatusMessage = _localization.GetString("converting");
            var clone = ResumeJson.Clone(_currentDocument);
            var pageSize = _main.PageSize;
            var margin = _main.PageMargin;
            var font = _main.ExportFont;
            await using var stream = await file.OpenWriteAsync();
            await Task.Run(() => _pdfService.ConvertResumeToPdf(clone, stream, pageSize, margin, font));
            StatusMessage = $"{_localization.GetString("resume_status_exported")} {file.Path.LocalPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_export_failed")}: {ex.Message}";
            await ShowErrorDialogAsync(ex);
        }
    }

    private async Task ExportHtmlAsync()
    {
        if (!RequireDocument()) return;
        PrepareForExport();
        var file = await WindowService.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localization.GetString("resume_export_html"),
            FileTypeChoices = new[] { new FilePickerFileType("HTML Files") { Patterns = new[] { "*.html" } } },
            DefaultExtension = "html",
            SuggestedFileName = ResumeStore.SafeFileName(_currentDocument!.Title) + ".html",
        });
        if (file == null) { StatusMessage = _localization.GetString("save_cancelled"); return; }
        try
        {
            var html = ResumeHtmlRenderer.RenderDocument(_currentDocument, CurrentUiLocale());
            await File.WriteAllTextAsync(file.Path.LocalPath, html, new UTF8Encoding(false));
            StatusMessage = $"{_localization.GetString("resume_status_exported")} {file.Path.LocalPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_export_failed")}: {ex.Message}";
            await ShowErrorDialogAsync(ex);
        }
    }

    private async Task ExportMarkdownAsync()
    {
        if (!RequireDocument()) return;
        PrepareForExport();
        var file = await WindowService.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localization.GetString("resume_export_markdown"),
            FileTypeChoices = new[] { new FilePickerFileType("Markdown Files") { Patterns = new[] { "*.md" } } },
            DefaultExtension = "md",
            SuggestedFileName = ResumeStore.SafeFileName(_currentDocument!.Title) + ".md",
        });
        if (file == null) { StatusMessage = _localization.GetString("save_cancelled"); return; }
        try
        {
            var markdown = ResumeMarkdownRenderer.Render(_currentDocument);
            await File.WriteAllTextAsync(file.Path.LocalPath, markdown, new UTF8Encoding(false));
            StatusMessage = $"{_localization.GetString("resume_status_exported")} {file.Path.LocalPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_export_failed")}: {ex.Message}";
            await ShowErrorDialogAsync(ex);
        }
    }

    private async Task ExportJsonAsync()
    {
        if (!RequireDocument()) return;
        PrepareForExport();
        var file = await WindowService.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localization.GetString("resume_export_json"),
            FileTypeChoices = new[] { new FilePickerFileType("JSON Files") { Patterns = new[] { "*.json" } } },
            DefaultExtension = "json",
            SuggestedFileName = ResumeStore.SafeFileName(_currentDocument!.Title) + ".json",
        });
        if (file == null) { StatusMessage = _localization.GetString("save_cancelled"); return; }
        try
        {
            var json = ResumeJson.Serialize(_currentDocument);
            await File.WriteAllTextAsync(file.Path.LocalPath, json, new UTF8Encoding(false));
            StatusMessage = $"{_localization.GetString("resume_status_exported")} {file.Path.LocalPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"{_localization.GetString("resume_status_export_failed")}: {ex.Message}";
            await ShowErrorDialogAsync(ex);
        }
    }

    private async Task OpenInEditorAsync()
    {
        if (!RequireDocument()) return;
        PrepareForExport();
        var markdown = ResumeMarkdownRenderer.Render(_currentDocument!);
        await _main.OpenMarkdownFromResumeAsync(_currentDocument!.Title, markdown);
    }

    // ---------------------------------------------------------------------
    // One-click resume optimization
    // ---------------------------------------------------------------------

    private async Task ShowOptimizeDialogAsync()
    {
        if (_currentDocument == null)
        {
            StatusMessage = _localization.GetString("resume_status_no_selection");
            return;
        }
        if (_isDirty) SaveNow();
        ApplyEditorsToDocument();
        var pageSize = _main.PageSize;
        var pageMargin = _main.PageMargin;
        string pagesText;
        try
        {
            // Pages are counted with the real PDF exporter so the estimate matches the printed output.
            var copy = ResumeJson.Clone(_currentDocument);
            var pdfPages = _pdfService.CountPages(copy, pageSize, pageMargin, null, exact: true);
            pagesText = Math.Max(1, pdfPages).ToString(CultureInfo.InvariantCulture);
        }
        catch
        {
            double height;
            try { height = Views.Controls.ResumePreviewControl.MeasureDocumentHeight(_currentDocument); }
            catch { height = Views.Controls.ResumePreviewControl.MinPageHeight; }
            var pages = Math.Max(1.0, height / Views.Controls.ResumePreviewControl.MinPageHeight);
            pagesText = pages < 1.05 ? "1" : pages.ToString("0.0", CultureInfo.InvariantCulture);
        }
        var summaryTemplate = _localization.GetString("resume_optimize_current");
        var summary = summaryTemplate.Contains("{0}")
            ? string.Format(CultureInfo.InvariantCulture, summaryTemplate, pagesText, string.IsNullOrWhiteSpace(pageSize) ? "A4" : pageSize)
            : summaryTemplate;
        var dialog = new Views.ResumeOptimizeDialog();
        dialog.Title = _localization.GetString("resume_optimize_title");
        dialog.SetInfo(CanUndoOptimization, summary);
        string? choice = null;
        if (WindowService.MainWindow != null)
            choice = await dialog.ShowDialog<string?>(WindowService.MainWindow);
        else
        {
            dialog.Show();
            return;
        }
        if (string.IsNullOrWhiteSpace(choice)) return;
        await RunOptimizationAsync(choice);
    }

    private async Task RunOptimizationAsync(string choice)
    {
        if (_currentDocument == null || _isOptimizing) return;
        if (choice == "undo")
        {
            RestoreLastOptimization();
            return;
        }
        var language = CurrentUiLocale();
        var pageSize = _main.PageSize;
        var pageMargin = _main.PageMargin;
        var originalId = _currentDocument.Id;
        var snapshot = ResumeJson.Clone(_currentDocument);
        var working = ResumeJson.Clone(_currentDocument);
        _isOptimizing = true;
        StatusMessage = _localization.GetString("resume_optimize_running");
        try
        {
            var result = await Task.Run(() => choice switch
            {
                "onepage" => ResumeOptimizationService.FitToOnePage(working, language, pageSize, pageMargin),
                "beautify" => ResumeOptimizationService.BeautifyLayout(working, language),
                "format" => ResumeOptimizationService.NormalizeFormatting(working, language),
                "condense" => ResumeOptimizationService.CondenseContent(working, language),
                _ => new ResumeOptimizationResult(false, ""),
            });
            if (!result.Changed)
            {
                StatusMessage = result.Message;
                return;
            }
            if (_currentDocument == null || _currentDocument.Id != originalId)
            {
                StatusMessage = result.Message;
                return;
            }
            working.Id = originalId;
            _currentDocument = working;
            _lastOptimizeSnapshot = snapshot;
            this.RaisePropertyChanged(nameof(CanUndoOptimization));
            ReloadDocumentIntoEditors();
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            _isOptimizing = false;
        }
    }

    private void ReloadDocumentIntoEditors()
    {
        if (_currentDocument == null) return;
        var wasLoading = _isLoading;
        _isLoading = true;
        try
        {
            PopulateEditor(_currentDocument);
            _isDirty = false;
            _saveTimer.Stop();
        }
        finally
        {
            _isLoading = wasLoading;
        }
        OnEdited();
        SaveNow();
    }

    private void RestoreLastOptimization()
    {
        if (_lastOptimizeSnapshot == null || _currentDocument == null) return;
        var restored = ResumeJson.Clone(_lastOptimizeSnapshot);
        restored.Id = _currentDocument.Id;
        _currentDocument = restored;
        _lastOptimizeSnapshot = null;
        this.RaisePropertyChanged(nameof(CanUndoOptimization));
        ReloadDocumentIntoEditors();
        StatusMessage = _localization.GetString("resume_optimize_undo_done");
    }

    private async Task ShowMcpInfoAsync()
    {
        try
        {
            var dialog = new Views.McpInfoDialog();
            dialog.SetInfo(BuildMcpConfigText(), _store.DataDir);
            if (WindowService.MainWindow != null)
                await dialog.ShowDialog(WindowService.MainWindow);
            else
                dialog.Show();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private string BuildMcpConfigText()
    {
        var exe = Environment.ProcessPath ?? "OmniQuill.Desktop";
        var opencode = new Dictionary<string, object?>
        {
            ["mcp"] = new Dictionary<string, object?>
            {
                ["omniquill-resume"] = new Dictionary<string, object?>
                {
                    ["type"] = "local",
                    ["command"] = new[] { exe, "--mcp", "--data-dir", _store.DataDir },
                    ["enabled"] = true,
                },
            },
        };
        var claude = new Dictionary<string, object?>
        {
            ["mcpServers"] = new Dictionary<string, object?>
            {
                ["omniquill-resume"] = new Dictionary<string, object?>
                {
                    ["command"] = exe,
                    ["args"] = new[] { "--mcp", "--data-dir", _store.DataDir },
                },
            },
        };
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        return "OpenCode (opencode.json):\n" + JsonSerializer.Serialize(opencode, options)
            + "\n\nClaude Desktop (claude_desktop_config.json):\n" + JsonSerializer.Serialize(claude, options);
    }

    private string CurrentUiLocale() =>
        _localization.CurrentLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";

    private async Task ShowErrorDialogAsync(Exception ex)
    {
        var dialog = new Views.ErrorDialog();
        dialog.ErrorMessage = $"Exception: {ex.GetType().FullName}\nMessage: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
        if (WindowService.MainWindow != null)
            await dialog.ShowDialog(WindowService.MainWindow);
        else
            dialog.Show();
    }

    private void OnLanguageChanged()
    {
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var option in TemplateOptions) option.Refresh(_localization.CurrentLanguage);
            foreach (var item in Resumes) item.RefreshLocalized();
            if (_currentDocument == null) UpdatePreview();
            this.RaisePropertyChanged(nameof(DataDirText));
        });
    }
}
