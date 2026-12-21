using System.Text;
using OmniQuill.Resume.Models;

namespace OmniQuill.Resume;

public sealed class ResumeStoreException : Exception
{
    public ResumeStoreException(string message) : base(message) { }
    public ResumeStoreException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>A resume plus the file it was loaded from.</summary>
public sealed record ResumeFileRecord(ResumeDocument Document, string FilePath, string FileName, DateTime LastWriteUtc)
{
    public string Signature => ResumeStore.GetFileSignature(FilePath);
}

/// <summary>
/// Folder-backed resume storage. Each resume is one JSON file; writes are atomic so
/// the desktop app can poll the folder while an MCP server writes to it.
/// </summary>
public sealed class ResumeStore
{
    public const string DataDirEnvVar = "OMNIQUILL_RESUME_DIR";

    public string DataDir { get; }

    public ResumeStore(string? dataDir = null)
    {
        DataDir = Path.GetFullPath(string.IsNullOrWhiteSpace(dataDir) ? ResolveDefaultDataDir() : dataDir!.Trim());
    }

    /// <summary>Resolves the shared resume folder (env override, otherwise LocalAppData/OmniQuill/resumes).</summary>
    public static string ResolveDefaultDataDir()
    {
        var env = Environment.GetEnvironmentVariable(DataDirEnvVar);
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env.Trim());

        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(baseDir))
            baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(baseDir))
            baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".omniquill");

        return Path.Combine(baseDir, "OmniQuill", "resumes");
    }

    public void EnsureDirectory() => Directory.CreateDirectory(DataDir);

    public static string SafeFileName(string? title)
    {
        var cleaned = ResumeText.Text(title);
        foreach (var c in Path.GetInvalidFileNameChars()) cleaned = cleaned.Replace(c, '_');
        cleaned = cleaned.Replace('\\', '_').Replace('/', '_').Replace(':', '_').Replace('*', '_')
            .Replace('?', '_').Replace('"', '_').Replace('<', '_').Replace('>', '_').Replace('|', '_');
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+", " ").Trim().TrimEnd('.', ' ');
        if (cleaned.Length > 120) cleaned = cleaned[..120].TrimEnd('.', ' ');
        return cleaned.Length == 0 ? "resume" : cleaned;
    }

    public static string GetFileSignature(string filePath)
    {
        try
        {
            var info = new FileInfo(filePath);
            return info.Exists ? $"{info.Length}:{info.LastWriteTimeUtc.Ticks}" : "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>Cheap fingerprint of the folder used by the desktop app to detect external changes.</summary>
    public string ComputeSignature()
    {
        try
        {
            if (!Directory.Exists(DataDir)) return "";
            var files = Directory.EnumerateFiles(DataDir, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => $"{Path.GetFileName(p)}|{GetFileSignature(p)}");
            return string.Join("\n", files);
        }
        catch
        {
            return "";
        }
    }

    private static ResumeDocument ReadResumeFile(string path)
    {
        var raw = File.ReadAllText(path, Encoding.UTF8);
        ResumeDocument? doc;
        try
        {
            doc = ResumeJson.Deserialize(raw);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON in {Path.GetFileName(path)}: {ex.Message}", ex);
        }
        if (doc == null || string.IsNullOrWhiteSpace(doc.Id))
            throw new InvalidDataException($"Not a resume file: {Path.GetFileName(path)}");
        ResumeOperations.NormalizeDocument(doc);
        return doc;
    }

    public List<ResumeFileRecord> ReadAll()
    {
        var results = new List<ResumeFileRecord>();
        if (!Directory.Exists(DataDir)) return results;
        foreach (var path in Directory.EnumerateFiles(DataDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var doc = ReadResumeFile(path);
                results.Add(new ResumeFileRecord(doc, path, Path.GetFileName(path), File.GetLastWriteTimeUtc(path)));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"[OmniQuill.Resume] skipping {Path.GetFileName(path)}: {ex.Message}");
            }
        }
        results.Sort((a, b) =>
        {
            var cmp = string.CompareOrdinal(b.Document.UpdatedAt ?? "", a.Document.UpdatedAt ?? "");
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(a.FileName, b.FileName);
        });
        return results;
    }

    public ResumeFileRecord? FindRecord(string? id, string? title)
    {
        var all = ReadAll();
        if (!string.IsNullOrWhiteSpace(id))
            return all.FirstOrDefault(r => string.Equals(r.Document.Id, id!.Trim(), StringComparison.Ordinal));
        if (!string.IsNullOrWhiteSpace(title))
            return all.FirstOrDefault(r => string.Equals(ResumeText.Text(r.Document.Title), title!.Trim(), StringComparison.Ordinal));
        return null;
    }

    public ResumeFileRecord FindRequired(string? id, string? title)
    {
        if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(title))
            throw new ResumeStoreException("Provide either id or title.");
        var found = FindRecord(id, title);
        if (found == null)
            throw new ResumeStoreException($"Resume not found ({(string.IsNullOrWhiteSpace(id) ? $"title={title}" : $"id={id}")}).");
        return found;
    }

    public string Save(ResumeDocument resume, string? previousTitle = null)
    {
        if (string.IsNullOrWhiteSpace(resume.Id)) resume.Id = ResumeOperations.NewId();
        ResumeOperations.NormalizeDocument(resume);
        EnsureDirectory();

        string? existingFile = null;
        foreach (var path in Directory.EnumerateFiles(DataDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var candidate = ResumeJson.Deserialize(File.ReadAllText(path, Encoding.UTF8));
                if (candidate != null && string.Equals(candidate.Id, resume.Id, StringComparison.Ordinal))
                {
                    existingFile = path;
                    break;
                }
            }
            catch
            {
                // invalid files are left alone
            }
        }

        string targetName;
        if (existingFile != null &&
            (previousTitle == null || SafeFileName(previousTitle) == SafeFileName(resume.Title)))
        {
            targetName = Path.GetFileName(existingFile);
        }
        else
        {
            var baseName = SafeFileName(resume.Title);
            var candidateName = baseName + ".json";
            var suffix = 2;
            while (File.Exists(Path.Combine(DataDir, candidateName)))
            {
                try
                {
                    var occupant = ResumeJson.Deserialize(File.ReadAllText(Path.Combine(DataDir, candidateName), Encoding.UTF8));
                    if (occupant != null && string.Equals(occupant.Id, resume.Id, StringComparison.Ordinal)) break;
                }
                catch
                {
                    // invalid occupant: do not overwrite it
                }
                candidateName = $"{baseName} ({suffix++}).json";
            }
            targetName = candidateName;
        }

        var targetPath = Path.Combine(DataDir, targetName);
        if (existingFile != null && !string.Equals(existingFile, targetPath, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(existingFile);
        }

        var tempPath = $"{targetPath}.{Environment.ProcessId}.{DateTime.UtcNow.Ticks}.tmp";
        var json = ResumeJson.Serialize(resume);
        try
        {
            File.WriteAllText(tempPath, json, new UTF8Encoding(false));
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            try
            {
                File.Copy(tempPath, targetPath, overwrite: true);
            }
            finally
            {
                TryDelete(tempPath);
            }
        }
        return targetPath;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* ignore */ }
    }

    public bool Delete(string id)
    {
        var record = FindRecord(id, null);
        if (record == null) return false;
        try
        {
            File.Delete(record.FilePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Imports a resume JSON file into the store, assigning a fresh id when needed.</summary>
    public ResumeFileRecord ImportFile(string sourcePath)
    {
        ResumeDocument doc;
        try
        {
            doc = ReadResumeFile(sourcePath);
        }
        catch (InvalidDataException ex)
        {
            throw new ResumeStoreException(ex.Message, ex);
        }

        var all = ReadAll();
        if (all.Any(r => string.Equals(r.Document.Id, doc.Id, StringComparison.Ordinal)))
            doc.Id = ResumeOperations.NewId();
        var now = ResumeOperations.NowIso();
        if (string.IsNullOrWhiteSpace(doc.CreatedAt)) doc.CreatedAt = now;
        doc.UpdatedAt = now;

        var savedPath = Save(doc);
        ResumeOperations.NormalizeDocument(doc);
        return new ResumeFileRecord(doc, savedPath, Path.GetFileName(savedPath), File.GetLastWriteTimeUtc(savedPath));
    }
}
