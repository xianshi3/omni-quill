using System;
using System.Collections.Generic;
using System.IO;
using PdfSharpCore.Fonts;

namespace OmniQuill.Services;

/// <summary>
/// Registers <see cref="CustomFontResolver"/> with PdfSharpCore exactly once. Shared by the
/// Markdown PDF exporter (desktop app) and the resume PDF exporter (desktop app and MCP server).
/// </summary>
public static class PdfFontRegistry
{
    private static readonly object Sync = new();
    private static bool _registered;

    public static void EnsureRegistered()
    {
        if (_registered) return;
        lock (Sync)
        {
            if (_registered) return;
            try
            {
                if (GlobalFontSettings.FontResolver is not CustomFontResolver)
                    GlobalFontSettings.FontResolver = new CustomFontResolver();
            }
            catch
            {
                // A host may have locked the resolver already; keep using whatever is registered.
            }
            _registered = true;
        }
    }
}

/// <summary>
/// Provides font resolution for PdfSharpCore. Regular Markdown export always uses the
/// bundled SimSun font (CJK safe); resume export can request system CJK/Latin faces
/// through the "Resume-*" family keys, falling back to SimSun when unavailable.
/// </summary>
public class CustomFontResolver : IFontResolver
{
    public const string DefaultCodeFont = "SimSun";

    private static byte[]? _simSunCache;
    private static readonly object _lock = new();
    private static readonly Dictionary<string, byte[]> _fontCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, (string Regular, string Bold, string Italic)> ResumeFaces =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Resume-Deng"] = ("Deng.ttf", "Dengb.ttf", "Deng.ttf"),
            ["Resume-Hei"] = ("simhei.ttf", "simhei.ttf", "simhei.ttf"),
            ["Resume-Kai"] = ("simkai.ttf", "simkai.ttf", "simkai.ttf"),
            ["Resume-Fang"] = ("simfang.ttf", "simfang.ttf", "simfang.ttf"),
            ["Resume-Arial"] = ("arial.ttf", "arialbd.ttf", "ariali.ttf"),
            ["Resume-Georgia"] = ("georgia.ttf", "georgiab.ttf", "georgiai.ttf"),
            ["Resume-Times"] = ("times.ttf", "timesbd.ttf", "timesi.ttf"),
            ["Resume-Consolas"] = ("consola.ttf", "consolab.ttf", "consolai.ttf"),
            ["Resume-Segoe"] = ("segoeui.ttf", "segoeuib.ttf", "segoeuii.ttf"),
        };

    private static string FontPath =>
        Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts", "SimSun.ttf");

    public string DefaultFontName => DefaultCodeFont;

    private static string? FindFontFile(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!string.IsNullOrWhiteSpace(fontsDir))
        {
            var path = Path.Combine(fontsDir, fileName);
            if (File.Exists(path)) return path;
        }
        var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(winDir))
        {
            var path = Path.Combine(winDir, "Fonts", fileName);
            if (File.Exists(path)) return path;
        }
        var local = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(local)) return local;
        var resource = Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts", fileName);
        return File.Exists(resource) ? resource : null;
    }

    /// <summary>
    /// Resolves standard text to SimSun; resume export uses "Resume-*" keys for other fonts.
    /// </summary>
    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var key = (familyName ?? "").Trim();
        if (key.StartsWith("Resume-", StringComparison.OrdinalIgnoreCase) &&
            ResumeFaces.TryGetValue(key, out var files))
        {
            var boldAvailable = FindFontFile(files.Bold) != null;
            var italicAvailable = FindFontFile(files.Italic) != null;
            string suffix;
            if (isBold && boldAvailable) suffix = "b";
            else if (isItalic && italicAvailable) suffix = "i";
            else suffix = "r";
            if (FindFontFile(files.Regular) != null || boldAvailable || italicAvailable)
                return new FontResolverInfo($"{key}|{suffix}", isBold, isItalic);
        }
        return new FontResolverInfo("SimSun", isBold, isItalic);
    }

    /// <summary>
    /// Reads and caches font bytes from system fonts or the bundled Resources/Fonts directory.
    /// </summary>
    public byte[] GetFont(string faceName)
    {
        if (!string.IsNullOrEmpty(faceName) && faceName.StartsWith("Resume-", StringComparison.OrdinalIgnoreCase))
        {
            var sep = faceName.IndexOf('|');
            var key = sep >= 0 ? faceName[..sep] : faceName;
            var suffix = sep >= 0 ? faceName[(sep + 1)..] : "r";
            if (ResumeFaces.TryGetValue(key, out var files))
            {
                var fileName = suffix == "b" ? files.Bold : suffix == "i" ? files.Italic : files.Regular;
                var path = FindFontFile(fileName) ?? FindFontFile(files.Regular);
                if (path != null)
                {
                    lock (_lock)
                    {
                        if (!_fontCache.TryGetValue(path, out var bytes))
                        {
                            bytes = File.ReadAllBytes(path);
                            _fontCache[path] = bytes;
                        }
                        return _fontCache[path];
                    }
                }
            }
        }

        // Return cached bytes if already loaded.
        if (_simSunCache != null) return _simSunCache;

        var fontPath = FontPath;
        if (!File.Exists(fontPath))
            throw new FileNotFoundException(
                $"SimSun font not found at: {fontPath}. " +
                $"Base directory: {AppContext.BaseDirectory}. " +
                "Ensure the font is copied to the output directory (Resources/Fonts/SimSun.ttf).");

        // Thread-safe lazy loading of the font file.
        lock (_lock)
        {
            _simSunCache ??= File.ReadAllBytes(fontPath);
        }

        return _simSunCache;
    }
}
