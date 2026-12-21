using Avalonia.Media;
using ReactiveUI;
using OmniQuill.Services;

namespace OmniQuill.ViewModels
{
    /// <summary>Selectable accent palette shown in the settings dialog.</summary>
    public sealed class AccentOptionViewModel : ReactiveObject
    {
        private bool _isSelected;

        public AccentOptionViewModel(AccentPalette palette, string language)
        {
            Id = palette.Id;
            NameZh = palette.NameZh;
            NameEn = palette.NameEn;
            Swatch = new SolidColorBrush(Color.Parse(palette.Swatch));
            _name = palette.DisplayName(language);
        }

        public string Id { get; }
        public string NameZh { get; }
        public string NameEn { get; }
        public IBrush Swatch { get; }
        private string _name;

        public string Name
        {
            get => _name;
            private set => this.RaiseAndSetIfChanged(ref _name, value);
        }

        public bool IsSelected
        {
            get => _isSelected;
            set => this.RaiseAndSetIfChanged(ref _isSelected, value);
        }

        public void RefreshName(string language) => Name = language.StartsWith("en") ? NameEn : NameZh;
    }
}
