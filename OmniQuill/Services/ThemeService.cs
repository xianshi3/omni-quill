using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniQuill.Services
{
    /// <summary>One selectable accent colour scheme, tuned separately for dark, light and graphite modes.</summary>
    public sealed record AccentPalette(string Id, string NameZh, string NameEn, string Swatch, string Dark, string Light, string Gray)
    {
        public string DisplayName(string? language) =>
            !string.IsNullOrEmpty(language) && language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? NameEn : NameZh;
    }

    /// <summary>
    /// Provides theming functionality (Dark, Light, Gray modes + accent palettes) with resource lookup
    /// and application-wide updates. Palettes are persisted through <see cref="AppSettingsService"/>.
    /// </summary>
    public interface IThemeService
    {
        string CurrentTheme { get; }
        ThemeResources CurrentResources { get; }
        string CurrentAccentId { get; }
        AccentPalette CurrentAccent { get; }
        IReadOnlyList<AccentPalette> AccentPalettes { get; }
        void SetTheme(string themeName);
        void SetAccent(string accentId);
        void ApplyToApplication();
        event Action? ThemeChanged;
        ThemeResources GetResources(string themeName);
    }

    public class ThemeService : IThemeService
    {
        public static ThemeService Instance { get; } = new();

        private string _currentTheme = "Light";
        private string _currentAccentId = "azure";
        public event Action? ThemeChanged;

        public IReadOnlyList<AccentPalette> AccentPalettes { get; } = new List<AccentPalette>
        {
            new("azure", "蔚蓝", "Azure", "#4F8DF7", "#6AA6FF", "#2563EB", "#74ADFF"),
            new("indigo", "靛蓝", "Indigo", "#6366F1", "#8C93FF", "#4F46E5", "#9AA2FF"),
            new("violet", "紫罗兰", "Violet", "#8B5CF6", "#B195FF", "#7C3AED", "#C0A7FF"),
            new("magenta", "洋红", "Magenta", "#D946EF", "#E98BFB", "#A21CAF", "#F0A2FF"),
            new("rose", "玫瑰", "Rose", "#EC4899", "#FF86B9", "#DB2777", "#FF97C5"),
            new("coral", "珊瑚", "Coral", "#F06449", "#FF927C", "#D9482F", "#FFA08E"),
            new("amber", "琥珀", "Amber", "#F59E0B", "#F7BA4F", "#D97706", "#F9C766"),
            new("emerald", "翡翠", "Emerald", "#10B981", "#4ADEA0", "#059669", "#5EE4AA"),
            new("teal", "松石", "Teal", "#14B8A6", "#3FD8C9", "#0D9488", "#57E2D4"),
            new("cyan", "青空", "Cyan", "#06B6D4", "#4DCBF0", "#0891B2", "#67D4F4"),
            new("terracotta", "赤陶", "Terracotta", "#D97757", "#EE9A79", "#C2410C", "#F2A78A"),
            new("gold", "香槟", "Champagne", "#C9A46A", "#DDBB7E", "#A16207", "#E6C98C"),
        };

        private readonly Dictionary<string, ThemeResources> _themes = new()
        {
            ["Dark"] = new ThemeResources
            {
                Background = Brush("#0B1018"),
                SurfaceBackground = Brush("#111823"),
                SurfaceRaised = Brush("#182130"),
                Foreground = Brush("#E9EFF8"),
                SecondaryForeground = Brush("#95A3B8"),
                TertiaryForeground = Brush("#66758C"),
                BorderBrush = Brush("#233045"),
                BorderStrongBrush = Brush("#33435C"),
                TextBoxBackground = Brush("#0D131D"),
                TextBoxForeground = Brush("#E9EFF8"),
                ButtonBackground = Brush("#182130"),
                ButtonHoverBackground = Brush("#212C3F"),
                ButtonForeground = Brush("#DCE5F2"),
                StatusBarBackground = Brush("#101722"),
                TabItemForeground = Brush("#8B9AB1"),
                TabItemSelectedForeground = Brush("#E9EFF8"),
                PrimaryButtonBackground = Brush("#F0F4FA"),
                PrimaryButtonHoverBackground = Brush("#FFFFFF"),
                PrimaryButtonForeground = Brush("#0B1018"),
                SuccessAccent = Brush("#3FB984"),
                SuccessAccentHover = Brush("#52C997"),
                ReadyDotColor = Brush("#4FCB93"),
                ScrollBarThumb = Brush("#2C3A50"),
                ScrollBarThumbHover = Brush("#445A7A"),
                TitleBarBackground = Brush("#0B1018"),
                WindowButtonHoverBackground = Brush("#1C2637"),
                WindowButtonCloseHoverBackground = Brush("#C8402F"),
                DangerBrush = Brush("#E06C61"),
                DangerSoftBrush = Brush("#331D1E"),
            },
            ["Light"] = new ThemeResources
            {
                Background = Brush("#F3F6FB"),
                SurfaceBackground = Brush("#FFFFFF"),
                SurfaceRaised = Brush("#F8FAFD"),
                Foreground = Brush("#111827"),
                SecondaryForeground = Brush("#5F6B7E"),
                TertiaryForeground = Brush("#8D99AC"),
                BorderBrush = Brush("#E1E8F2"),
                BorderStrongBrush = Brush("#C6D2E3"),
                TextBoxBackground = Brush("#FFFFFF"),
                TextBoxForeground = Brush("#111827"),
                ButtonBackground = Brush("#FFFFFF"),
                ButtonHoverBackground = Brush("#EEF3FA"),
                ButtonForeground = Brush("#1E293B"),
                StatusBarBackground = Brush("#F8FAFD"),
                TabItemForeground = Brush("#6B7890"),
                TabItemSelectedForeground = Brush("#111827"),
                PrimaryButtonBackground = Brush("#101828"),
                PrimaryButtonHoverBackground = Brush("#24324A"),
                PrimaryButtonForeground = Brush("#F8FAFC"),
                SuccessAccent = Brush("#15803D"),
                SuccessAccentHover = Brush("#166534"),
                ReadyDotColor = Brush("#16A34A"),
                ScrollBarThumb = Brush("#C8D3E2"),
                ScrollBarThumbHover = Brush("#A6B6CB"),
                TitleBarBackground = Brush("#F3F6FB"),
                WindowButtonHoverBackground = Brush("#E4EBF5"),
                WindowButtonCloseHoverBackground = Brush("#C8402F"),
                DangerBrush = Brush("#C43D33"),
                DangerSoftBrush = Brush("#FCE8E6"),
            },
            ["Gray"] = new ThemeResources
            {
                Background = Brush("#12151C"),
                SurfaceBackground = Brush("#191D26"),
                SurfaceRaised = Brush("#222734"),
                Foreground = Brush("#EAEEF6"),
                SecondaryForeground = Brush("#9CA7BA"),
                TertiaryForeground = Brush("#6E7A90"),
                BorderBrush = Brush("#2A3242"),
                BorderStrongBrush = Brush("#3C475C"),
                TextBoxBackground = Brush("#141822"),
                TextBoxForeground = Brush("#EAEEF6"),
                ButtonBackground = Brush("#222734"),
                ButtonHoverBackground = Brush("#2C3343"),
                ButtonForeground = Brush("#DCE3EF"),
                StatusBarBackground = Brush("#171B24"),
                TabItemForeground = Brush("#8B97AC"),
                TabItemSelectedForeground = Brush("#EAEEF6"),
                PrimaryButtonBackground = Brush("#E8EDF6"),
                PrimaryButtonHoverBackground = Brush("#FFFFFF"),
                PrimaryButtonForeground = Brush("#11151D"),
                SuccessAccent = Brush("#3FB984"),
                SuccessAccentHover = Brush("#52C997"),
                ReadyDotColor = Brush("#4FCB93"),
                ScrollBarThumb = Brush("#333C4E"),
                ScrollBarThumbHover = Brush("#4A5770"),
                TitleBarBackground = Brush("#12151C"),
                WindowButtonHoverBackground = Brush("#242A38"),
                WindowButtonCloseHoverBackground = Brush("#C8402F"),
                DangerBrush = Brush("#E06C61"),
                DangerSoftBrush = Brush("#331D1E"),
            }
        };

        public ThemeService()
        {
            var settings = AppSettingsService.Instance.Current;
            if (_themes.ContainsKey(settings.Theme)) _currentTheme = settings.Theme;
            if (AccentPalettes.Any(p => p.Id == settings.Accent)) _currentAccentId = settings.Accent;
        }

        private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

        private static IBrush Brush(Color color) => new SolidColorBrush(color);

        public string CurrentTheme => _currentTheme;
        public string CurrentAccentId => _currentAccentId;
        public AccentPalette CurrentAccent =>
            AccentPalettes.FirstOrDefault(p => p.Id == _currentAccentId) ?? AccentPalettes[0];
        public ThemeResources CurrentResources => _themes[_currentTheme];

        /// <summary>
        /// Switches to the specified theme if it exists and differs from the current one.
        /// </summary>
        public void SetTheme(string themeName)
        {
            if (_themes.ContainsKey(themeName) && _currentTheme != themeName)
            {
                _currentTheme = themeName;
                AppSettingsService.Instance.Current.Theme = themeName;
                AppSettingsService.Instance.Save();
                ApplyToApplication();
                ThemeChanged?.Invoke();
            }
        }

        /// <summary>Switches the accent colour palette (persisted between sessions).</summary>
        public void SetAccent(string accentId)
        {
            if (string.IsNullOrWhiteSpace(accentId) || _currentAccentId == accentId) return;
            if (!AccentPalettes.Any(p => p.Id == accentId)) return;
            _currentAccentId = accentId;
            AppSettingsService.Instance.Current.Accent = accentId;
            AppSettingsService.Instance.Save();
            ApplyToApplication();
            ThemeChanged?.Invoke();
        }

        private Color ResolveAccentColor()
        {
            var p = CurrentAccent;
            var hex = _currentTheme switch
            {
                "Light" => p.Light,
                "Gray" => p.Gray,
                _ => p.Dark,
            };
            return Color.Parse(hex);
        }

        private static Color Blend(Color baseColor, Color overlay, double overlayAmount)
        {
            overlayAmount = Math.Clamp(overlayAmount, 0, 1);
            return Color.FromArgb(255,
                (byte)Math.Round(baseColor.R * (1 - overlayAmount) + overlay.R * overlayAmount),
                (byte)Math.Round(baseColor.G * (1 - overlayAmount) + overlay.G * overlayAmount),
                (byte)Math.Round(baseColor.B * (1 - overlayAmount) + overlay.B * overlayAmount));
        }

        private static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

        /// <summary>
        /// Applies all theme resource brushes (mode neutrals + accent palette) to the application's resource dictionary.
        /// </summary>
        public void ApplyToApplication()
        {
            var app = Application.Current;
            if (app == null) return;

            var r = CurrentResources;
            var isLight = _currentTheme == "Light";
            var accent = ResolveAccentColor();
            var accentHover = isLight ? Blend(accent, Colors.Black, 0.14) : Blend(accent, Colors.White, 0.16);
            var accentSoft = isLight
                ? Blend(Colors.White, accent, 0.12)
                : Blend(((ISolidColorBrush)r.SurfaceBackground).Color, accent, 0.22);
            var accentFg = Luminance(accent) > 0.62 ? Color.Parse("#0B1018") : Colors.White;

            IBrush accentBrush = Brush(accent);
            IBrush accentHoverBrush = Brush(accentHover);
            IBrush accentSoftBrush = Brush(accentSoft);
            IBrush accentFgBrush = Brush(accentFg);
            IBrush statValueBrush = Brush(isLight ? Blend(accent, Colors.Black, 0.12) : accent);

            app.Resources["ThemeBackground"] = r.Background;
            app.Resources["ThemeSurfaceBackground"] = r.SurfaceBackground;
            app.Resources["ThemeSurfaceRaised"] = r.SurfaceRaised;
            app.Resources["ThemeForeground"] = r.Foreground;
            app.Resources["ThemeSecondaryForeground"] = r.SecondaryForeground;
            app.Resources["ThemeTertiaryForeground"] = r.TertiaryForeground;
            app.Resources["ThemeBorderBrush"] = r.BorderBrush;
            app.Resources["ThemeBorderStrongBrush"] = r.BorderStrongBrush;
            app.Resources["ThemeAccentBrush"] = accentBrush;
            app.Resources["ThemeAccentHoverBrush"] = accentHoverBrush;
            app.Resources["ThemeAccentForeground"] = accentFgBrush;
            app.Resources["ThemeAccentSoftBrush"] = accentSoftBrush;
            app.Resources["ThemePrimaryButtonBackground"] = r.PrimaryButtonBackground;
            app.Resources["ThemePrimaryButtonHoverBackground"] = r.PrimaryButtonHoverBackground;
            app.Resources["ThemePrimaryButtonForeground"] = r.PrimaryButtonForeground;
            app.Resources["ThemeTextBoxBackground"] = r.TextBoxBackground;
            app.Resources["ThemeTextBoxForeground"] = r.TextBoxForeground;
            app.Resources["ThemeButtonBackground"] = r.ButtonBackground;
            app.Resources["ThemeButtonHoverBackground"] = r.ButtonHoverBackground;
            app.Resources["ThemeButtonForeground"] = r.ButtonForeground;
            app.Resources["ThemeStatusBarBackground"] = r.StatusBarBackground;
            app.Resources["ThemeTabItemForeground"] = r.TabItemForeground;
            app.Resources["ThemeTabItemSelectedForeground"] = r.TabItemSelectedForeground;
            app.Resources["ThemeTabSelectedBorder"] = accentBrush;
            app.Resources["ThemeSuccessAccent"] = r.SuccessAccent;
            app.Resources["ThemeSuccessAccentHover"] = r.SuccessAccentHover;
            app.Resources["ThemeReadyDotColor"] = r.ReadyDotColor;
            app.Resources["ThemeStatValueColor"] = statValueBrush;
            app.Resources["ThemeScrollBarThumb"] = r.ScrollBarThumb;
            app.Resources["ThemeScrollBarThumbHover"] = r.ScrollBarThumbHover;
            app.Resources["ThemeTitleBarBackground"] = r.TitleBarBackground;
            app.Resources["ThemeWindowButtonHoverBackground"] = r.WindowButtonHoverBackground;
            app.Resources["ThemeWindowButtonCloseHoverBackground"] = r.WindowButtonCloseHoverBackground;
            app.Resources["ThemeDangerBrush"] = r.DangerBrush;
            app.Resources["ThemeDangerSoftBrush"] = r.DangerSoftBrush;

            // Keep native controls (flyouts, menus, scrollbars, toggles) in the matching variant
            // and tint system accents with the selected palette.
            app.RequestedThemeVariant = isLight ? ThemeVariant.Light : ThemeVariant.Dark;
            ApplySystemAccent(app, accent);
            ApplyFluentOverrides(app, r, accentBrush, accentHoverBrush, accentSoftBrush, accentFgBrush);
        }

        private static void ApplySystemAccent(Application app, Color accent)
        {
            app.Resources["SystemAccentColor"] = accent;
            app.Resources["SystemAccentColorLight1"] = Blend(accent, Colors.White, 0.12);
            app.Resources["SystemAccentColorLight2"] = Blend(accent, Colors.White, 0.24);
            app.Resources["SystemAccentColorLight3"] = Blend(accent, Colors.White, 0.36);
            app.Resources["SystemAccentColorDark1"] = Blend(accent, Colors.Black, 0.12);
            app.Resources["SystemAccentColorDark2"] = Blend(accent, Colors.Black, 0.24);
            app.Resources["SystemAccentColorDark3"] = Blend(accent, Colors.Black, 0.36);
        }

        /// <summary>Overrides FluentTheme resource keys so stock controls (buttons, inputs, menus,
        /// flyouts, tooltips) follow our palette instead of the default blue theme.</summary>
        private static void ApplyFluentOverrides(Application app, ThemeResources r, IBrush accentBrush, IBrush accentHoverBrush,
            IBrush accentSoftBrush, IBrush accentFgBrush)
        {
            void Set(string key, IBrush value) => app.Resources[key] = value;

            Set("ButtonBackground", r.ButtonBackground);
            Set("ButtonBackgroundPointerOver", r.ButtonHoverBackground);
            Set("ButtonBackgroundPressed", r.SurfaceRaised);
            Set("ButtonBackgroundDisabled", r.SurfaceBackground);
            Set("ButtonForeground", r.ButtonForeground);
            Set("ButtonForegroundPointerOver", r.Foreground);
            Set("ButtonForegroundPressed", r.Foreground);
            Set("ButtonForegroundDisabled", r.TertiaryForeground);
            Set("ButtonBorderBrush", r.BorderBrush);
            Set("ButtonBorderBrushPointerOver", r.BorderStrongBrush);
            Set("ButtonBorderBrushPressed", r.BorderStrongBrush);
            Set("ButtonBorderBrushDisabled", r.BorderBrush);

            Set("TextControlBackground", r.TextBoxBackground);
            Set("TextControlBackgroundPointerOver", r.TextBoxBackground);
            Set("TextControlBackgroundFocused", r.TextBoxBackground);
            Set("TextControlBackgroundDisabled", r.SurfaceBackground);
            Set("TextControlForeground", r.TextBoxForeground);
            Set("TextControlForegroundPointerOver", r.TextBoxForeground);
            Set("TextControlForegroundFocused", r.TextBoxForeground);
            Set("TextControlForegroundDisabled", r.TertiaryForeground);
            Set("TextControlBorderBrush", r.BorderBrush);
            Set("TextControlBorderBrushPointerOver", r.BorderStrongBrush);
            Set("TextControlBorderBrushFocused", accentBrush);
            Set("TextControlBorderBrushDisabled", r.BorderBrush);
            Set("TextControlPlaceholderForeground", r.TertiaryForeground);
            Set("TextControlPlaceholderForegroundPointerOver", r.SecondaryForeground);
            Set("TextControlPlaceholderForegroundFocused", r.TertiaryForeground);

            Set("ComboBoxBackground", r.TextBoxBackground);
            Set("ComboBoxBackgroundPointerOver", r.SurfaceRaised);
            Set("ComboBoxBackgroundPressed", r.SurfaceRaised);
            Set("ComboBoxBackgroundFocused", r.SurfaceRaised);
            Set("ComboBoxBackgroundDisabled", r.SurfaceBackground);
            Set("ComboBoxForeground", r.Foreground);
            Set("ComboBoxForegroundPointerOver", r.Foreground);
            Set("ComboBoxForegroundFocused", r.Foreground);
            Set("ComboBoxBorderBrush", r.BorderBrush);
            Set("ComboBoxBorderBrushPointerOver", r.BorderStrongBrush);
            Set("ComboBoxBorderBrushPressed", accentBrush);
            Set("ComboBoxBorderBrushFocused", accentBrush);
            Set("ComboBoxDropDownBackground", r.SurfaceRaised);
            Set("ComboBoxDropDownBorderBrush", r.BorderBrush);
            Set("ComboBoxDropDownForeground", r.Foreground);
            Set("ComboBoxItemBackgroundPointerOver", r.ButtonHoverBackground);
            Set("ComboBoxItemBackgroundSelected", accentSoftBrush);
            Set("ComboBoxItemForegroundPointerOver", r.Foreground);
            Set("ComboBoxItemForegroundSelected", r.Foreground);

            Set("MenuFlyoutPresenterBackground", r.SurfaceRaised);
            Set("MenuFlyoutPresenterBorderBrush", r.BorderBrush);
            Set("MenuFlyoutPresenterForeground", r.Foreground);
            Set("MenuFlyoutItemBackground", Brushes.Transparent);
            Set("MenuFlyoutItemBackgroundPointerOver", r.ButtonHoverBackground);
            Set("MenuFlyoutItemBackgroundPressed", r.ButtonHoverBackground);
            Set("MenuFlyoutItemForeground", r.Foreground);
            Set("MenuFlyoutItemForegroundPointerOver", r.Foreground);
            Set("MenuFlyoutItemForegroundPressed", r.Foreground);
            Set("MenuBarItemBackgroundPointerOver", r.ButtonHoverBackground);
            Set("MenuBarItemBackgroundPressed", r.ButtonHoverBackground);
            Set("MenuBarItemForegroundPointerOver", r.Foreground);
            Set("MenuBarItemForegroundPressed", r.Foreground);

            Set("ToolTipBackground", r.SurfaceRaised);
            Set("ToolTipBorderBrush", r.BorderStrongBrush);
            Set("ToolTipForeground", r.Foreground);

            Set("CheckBoxForeground", r.Foreground);
            Set("CheckBoxCheckBackgroundFillChecked", accentBrush);
            Set("CheckBoxCheckBackgroundFillCheckedPointerOver", accentHoverBrush);
            Set("CheckBoxCheckBackgroundStrokeChecked", accentBrush);
            Set("CheckBoxCheckBackgroundStrokeCheckedPointerOver", accentHoverBrush);
            Set("CheckBoxCheckGlyphForegroundChecked", accentFgBrush);
            Set("CheckBoxCheckGlyphForegroundCheckedPointerOver", accentFgBrush);
            Set("CheckBoxCheckBackgroundFillUnchecked", r.TextBoxBackground);
            Set("CheckBoxCheckBackgroundStrokeUnchecked", r.BorderStrongBrush);
            Set("CheckBoxCheckBackgroundFillUncheckedPointerOver", r.SurfaceRaised);
            Set("CheckBoxCheckBackgroundStrokeUncheckedPointerOver", accentBrush);
            Set("CheckBoxCheckBackgroundFillUncheckedPressed", r.SurfaceRaised);
            Set("CheckBoxCheckBackgroundStrokeUncheckedPressed", r.BorderStrongBrush);

            Set("SliderTrackFill", accentBrush);
            Set("SliderTrackFillPointerOver", accentHoverBrush);
            Set("SliderTrackFillPressed", accentBrush);
            Set("SliderTrackValueFill", accentBrush);
            Set("SliderTrackValueFillPointerOver", accentHoverBrush);
            Set("SliderTrackValueFillPressed", accentBrush);
            Set("SliderThumbBackground", accentBrush);
            Set("SliderThumbBackgroundPointerOver", accentHoverBrush);
            Set("SliderThumbBackgroundPressed", accentBrush);
            Set("SliderTrackBackground", r.BorderBrush);

            Set("ScrollBarBackground", Brushes.Transparent);
            Set("ScrollBarThumbFill", r.ScrollBarThumb);
            Set("ScrollBarThumbFillPointerOver", r.ScrollBarThumbHover);
            Set("ScrollBarThumbFillPressed", r.ScrollBarThumbHover);

            Set("TabItemBackground", Brushes.Transparent);
            Set("TabItemBackgroundPointerOver", Brushes.Transparent);
            Set("TabItemBackgroundPressed", Brushes.Transparent);
            Set("TabItemHeaderBackgroundSelected", Brushes.Transparent);
            Set("TabItemHeaderBackgroundPointerOver", Brushes.Transparent);
            Set("TabItemForeground", r.TabItemForeground);
            Set("TabItemForegroundPointerOver", r.Foreground);
            Set("TabItemForegroundSelected", r.TabItemSelectedForeground);
            Set("TabItemForegroundSelectedPointerOver", r.TabItemSelectedForeground);
        }

        /// <summary>
        /// Returns the theme resources for the given name, falling back to Dark if not found.
        /// </summary>
        public ThemeResources GetResources(string themeName) =>
            _themes.TryGetValue(themeName, out var resources) ? resources : _themes["Dark"];
    }

    /// <summary>
    /// Holds neutral (mode-specific) brushes; accent-dependent brushes are computed in ThemeService.
    /// </summary>
    public class ThemeResources
    {
        public IBrush Background { get; set; } = Brushes.Transparent;
        public IBrush SurfaceBackground { get; set; } = Brushes.Transparent;
        public IBrush SurfaceRaised { get; set; } = Brushes.Transparent;
        public IBrush Foreground { get; set; } = Brushes.White;
        public IBrush SecondaryForeground { get; set; } = Brushes.Gray;
        public IBrush TertiaryForeground { get; set; } = Brushes.DarkGray;
        public IBrush BorderBrush { get; set; } = Brushes.Gray;
        public IBrush BorderStrongBrush { get; set; } = Brushes.Gray;
        public IBrush AccentBrush { get; set; } = Brushes.Blue;
        public IBrush AccentHoverBrush { get; set; } = Brushes.LightBlue;
        public IBrush AccentForeground { get; set; } = Brushes.White;
        public IBrush AccentSoftBrush { get; set; } = Brushes.Transparent;
        public IBrush PrimaryButtonBackground { get; set; } = Brushes.White;
        public IBrush PrimaryButtonHoverBackground { get; set; } = Brushes.WhiteSmoke;
        public IBrush PrimaryButtonForeground { get; set; } = Brushes.Black;
        public IBrush TextBoxBackground { get; set; } = Brushes.Black;
        public IBrush TextBoxForeground { get; set; } = Brushes.White;
        public IBrush ButtonBackground { get; set; } = Brushes.DarkGray;
        public IBrush ButtonHoverBackground { get; set; } = Brushes.Gray;
        public IBrush ButtonForeground { get; set; } = Brushes.White;
        public IBrush StatusBarBackground { get; set; } = Brushes.DarkGray;
        public IBrush TabItemForeground { get; set; } = Brushes.Gray;
        public IBrush TabItemSelectedForeground { get; set; } = Brushes.White;
        public IBrush TabSelectedBorder { get; set; } = Brushes.Orange;
        public IBrush SuccessAccent { get; set; } = Brushes.Green;
        public IBrush SuccessAccentHover { get; set; } = Brushes.DarkGreen;
        public IBrush ReadyDotColor { get; set; } = Brushes.Green;
        public IBrush StatValueColor { get; set; } = Brushes.Blue;
        public IBrush ScrollBarThumb { get; set; } = Brushes.Gray;
        public IBrush ScrollBarThumbHover { get; set; } = Brushes.DarkGray;
        public IBrush TitleBarBackground { get; set; } = Brushes.Black;
        public IBrush WindowButtonHoverBackground { get; set; } = Brushes.DimGray;
        public IBrush WindowButtonCloseHoverBackground { get; set; } = Brushes.Red;
        public IBrush DangerBrush { get; set; } = Brushes.IndianRed;
        public IBrush DangerSoftBrush { get; set; } = Brushes.Transparent;
    }
}
