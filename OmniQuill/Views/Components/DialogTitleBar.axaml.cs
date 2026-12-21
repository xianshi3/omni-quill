using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OmniQuill.Views.Components
{
    /// <summary>Compact borderless dialog title bar with drag-to-move and a close button.</summary>
    public partial class DialogTitleBar : UserControl
    {
        public static readonly StyledProperty<string?> TitleProperty =
            AvaloniaProperty.Register<DialogTitleBar, string?>(nameof(Title));

        public DialogTitleBar()
        {
            InitializeComponent();
            UpdateTitle();
        }

        /// <summary>Text shown in the dialog title bar.</summary>
        public string? Title
        {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == TitleProperty) UpdateTitle();
        }

        private void UpdateTitle()
        {
            if (TitleText != null) TitleText.Text = Title ?? string.Empty;
        }

        private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            if (e.Source is Button) return;
            if (TopLevel.GetTopLevel(this) is Window window)
                window.BeginMoveDrag(e);
        }

        private void OnCloseClick(object? sender, RoutedEventArgs e)
        {
            if (TopLevel.GetTopLevel(this) is Window window) window.Close();
        }
    }
}
