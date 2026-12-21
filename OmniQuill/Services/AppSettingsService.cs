using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace OmniQuill.Services
{
    /// <summary>User preferences persisted between sessions (appearance, editor and export defaults).</summary>
    public sealed class AppSettings
    {
        public string Theme { get; set; } = "Light";
        public string Accent { get; set; } = "azure";
        public string Language { get; set; } = "";
        public double EditorFontSize { get; set; } = 16;
        public string EditorFont { get; set; } = "Cascadia Code";
        public string PageSize { get; set; } = "A4";
        public double PageMargin { get; set; } = 20;
        public string ExportFont { get; set; } = "Segoe UI";
    }

    /// <summary>Loads and saves <see cref="AppSettings"/> to %LocalAppData%/OmniQuill/settings.json.</summary>
    public sealed class AppSettingsService
    {
        public static AppSettingsService Instance { get; } = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        private readonly object _sync = new();
        private bool _loaded;
        private AppSettings _current = new();

        public string SettingsDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniQuill");

        public string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

        public AppSettings Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public void EnsureLoaded()
        {
            if (_loaded) return;
            lock (_sync)
            {
                if (_loaded) return;
                try
                {
                    if (File.Exists(SettingsPath))
                    {
                        var json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                        var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                        if (loaded != null) _current = loaded;
                    }
                }
                catch
                {
                    _current = new AppSettings();
                }
                _loaded = true;
            }
        }

        public void Save()
        {
            EnsureLoaded();
            lock (_sync)
            {
                try
                {
                    Directory.CreateDirectory(SettingsDirectory);
                    var json = JsonSerializer.Serialize(_current, JsonOptions);
                    File.WriteAllText(SettingsPath, json, new UTF8Encoding(false));
                }
                catch
                {
                    // Settings persistence must never interrupt editing.
                }
            }
        }
    }
}
