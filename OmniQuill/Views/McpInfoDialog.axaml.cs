using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OmniQuill.Services;

namespace OmniQuill.Views
{
    /// <summary>Dialog that shows the resume data folder and an MCP client configuration snippet.</summary>
    public partial class McpInfoDialog : Window
    {
        public McpInfoDialog()
        {
            InitializeComponent();
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) Close();
            };
        }

        /// <summary>Populates the dialog with the generated config text and data folder.</summary>
        public void SetInfo(string configText, string dataDir)
        {
            if (ConfigBox != null) ConfigBox.Text = configText;
            if (DataDirBox != null) DataDirBox.Text = dataDir;
        }

        /// <summary>Copies the MCP configuration snippet to the clipboard.</summary>
        private async void OnCopyClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel?.Clipboard != null && ConfigBox != null)
                    await topLevel.Clipboard.SetTextAsync(ConfigBox.Text ?? string.Empty);
                if (CopyStatus != null)
                    CopyStatus.Text = LocalizationService.Instance.GetString("resume_status_copied");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"McpInfoDialog copy failed: {ex.Message}");
            }
        }

        /// <summary>Closes the dialog.</summary>
        private void OnCloseClick(object? sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
