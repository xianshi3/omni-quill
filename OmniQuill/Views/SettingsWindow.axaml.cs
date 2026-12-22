using System;
using System.Diagnostics;
using System.IO;
using System.Reactive.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using OmniQuill.Services;
using OmniQuill.ViewModels;

namespace OmniQuill.Views
{
    /// <summary>Integrated settings window: general, appearance (mode + accent palettes), editor, export and integrations.</summary>
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();
            LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
            Closed += (_, _) => LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) Close();
            };
            UpdateTitle();
            ShowSection("general");
        }

        private void OnLanguageChanged() => Dispatcher.UIThread.Post(UpdateTitle);

        private void UpdateTitle() => Title = LocalizationService.Instance.GetString("settings_title");

        /// <summary>Selects a settings section before the window is shown (e.g. "about" from the Help menu).</summary>
        public void SelectSection(string section) => ShowSection(section);

        private void OnNavClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string tag }) ShowSection(tag);
        }

        private void ShowSection(string section)
        {
            if (SectionGeneral == null) return;
            SectionGeneral.IsVisible = section == "general";
            SectionAppearance.IsVisible = section == "appearance";
            SectionEditor.IsVisible = section == "editor";
            SectionExport.IsVisible = section == "export";
            SectionIntegration.IsVisible = section == "integration";
            SectionAbout.IsVisible = section == "about";

            SetActive(NavGeneral, section == "general");
            SetActive(NavAppearance, section == "appearance");
            SetActive(NavEditor, section == "editor");
            SetActive(NavExport, section == "export");
            SetActive(NavIntegration, section == "integration");
            SetActive(NavAbout, section == "about");
        }

        private const string RepositoryUrl = "https://github.com/xianshi3/omni-quill";
        private const string AuthorUrl = "https://github.com/xianshi3";
        private const string IssuesUrl = "https://github.com/xianshi3/omni-quill/issues";

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Debug.WriteLine($"Open URL failed: {ex.Message}"); }
        }

        private void OnOpenRepositoryClick(object? sender, RoutedEventArgs e) => OpenUrl(RepositoryUrl);

        private void OnOpenAuthorClick(object? sender, RoutedEventArgs e) => OpenUrl(AuthorUrl);

        private void OnOpenIssuesClick(object? sender, RoutedEventArgs e) => OpenUrl(IssuesUrl);

        private async void OnCopyVersionClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                var version = LocalizationService.Instance.GetString("about_version");
                var text = $"OmniQuill {version} · {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture}) · .NET {Environment.Version}";
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard != null) await clipboard.SetTextAsync(text);
                if (AboutCopyStatus != null) AboutCopyStatus.IsVisible = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Copy version info failed: {ex.Message}");
            }
        }

        private static void SetActive(Button button, bool active)
        {
            if (button == null) return;
            if (active) button.Classes.Add("active");
            else button.Classes.Remove("active");
        }

        private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

        private void OnOpenDataFolderClick(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not MainViewModel vm) return;
            var dir = vm.Resume.DataDirText;
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Open resume folder failed: {ex.Message}");
            }
        }

        private void OnOpenMcpClick(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not MainViewModel vm) return;
            Close();
            Dispatcher.UIThread.Post(() =>
            {
                try { vm.Resume.ShowMcpInfoCommand.Execute().Subscribe(); }
                catch (Exception ex) { Debug.WriteLine($"Open MCP dialog failed: {ex.Message}"); }
            });
        }
    }
}
