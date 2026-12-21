using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OmniQuill.Views
{
    /// <summary>Dialog listing the one-click resume optimization options.</summary>
    public partial class ResumeOptimizeDialog : Window
    {
        public ResumeOptimizeDialog()
        {
            InitializeComponent();
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) Close(null);
            };
        }

        /// <summary>Shows the current page estimate and whether a previous optimization can be undone.</summary>
        public void SetInfo(bool canUndo, string summary)
        {
            if (SummaryText != null) SummaryText.Text = summary;
            if (UndoButton != null) UndoButton.IsEnabled = canUndo;
        }

        private void OnOnePageClick(object? sender, RoutedEventArgs e) => Close("onepage");

        private void OnBeautifyClick(object? sender, RoutedEventArgs e) => Close("beautify");

        private void OnFormatClick(object? sender, RoutedEventArgs e) => Close("format");

        private void OnCondenseClick(object? sender, RoutedEventArgs e) => Close("condense");

        private void OnUndoClick(object? sender, RoutedEventArgs e) => Close("undo");

        private void OnCloseClick(object? sender, RoutedEventArgs e) => Close(null);
    }
}
