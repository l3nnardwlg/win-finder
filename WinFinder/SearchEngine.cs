using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinFinder;

public class SearchResult
{
    public string Icon { get; set; } = "📄";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Category { get; set; } = "";
    public Action? OnExecute { get; set; }

    public void Execute() => OnExecute?.Invoke();
}

public class SearchEngine
{
    private static readonly string[] ProgramDirs =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Windows\Start Menu"),
    ];

    public async Task<List<SearchResult>> SearchAsync(string query, CancellationToken ct)
    {
        var results = new List<SearchResult>();

        // 1. Programme (Startmenü .lnk)
        var apps = await Task.Run(() => SearchApps(query, ct), ct);
        results.AddRange(apps.Take(5));

        ct.ThrowIfCancellationRequested();

        // 2. Dateien via Windows Search Index (alle Laufwerke, sofort)
        var files = await Task.Run(() => SearchFilesViaIndex(query, ct), ct);
        results.AddRange(files.Take(8));

        ct.ThrowIfCancellationRequested();

        // 3. Web-Suche (immer am Ende)
        results.Add(new SearchResult
        {
            Icon = "🌐",
            Title = $"Im Web suchen: {query}",
            Subtitle = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}",
            Category = "Web",
            OnExecute = () => Process.Start(new ProcessStartInfo
            {
                FileName = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}",
                UseShellExecute = true
            })
        });

        return results;
    }

    private List<SearchResult> SearchApps(string query, CancellationToken ct)
    {
        var results = new List<SearchResult>();
        foreach (var dir in ProgramDirs)
        {
            if (!Directory.Exists(dir)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*.lnk", SearchOption.AllDirectories))
                {
                    ct.ThrowIfCancellationRequested();
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        results.Add(new SearchResult
                        {
                            Icon = "🚀",
                            Title = name,
                            Subtitle = file,
                            Category = "App",
                            OnExecute = () => Process.Start(new ProcessStartInfo
                            {
                                FileName = file,
                                UseShellExecute = true
                            })
                        });
                    }
                    if (results.Count >= 8) return results;
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
        return results;
    }

    /// <summary>
    /// Sucht per Windows Search Index (SystemIndex), Fallback: Benutzerordner rekursiv.
    /// </summary>
    private List<SearchResult> SearchFilesViaIndex(string query, CancellationToken ct)
    {
        try
        {
            return SearchViaWindowsIndex(query, ct);
        }
        catch (OperationCanceledException)
        {
            throw; // Abbruch immer durchreichen
        }
        catch
        {
            // OleDB nicht verfügbar → direkter Fallback
            return SearchFilesFallback(query, ct);
        }
    }

    private List<SearchResult> SearchViaWindowsIndex(string query, CancellationToken ct)
    {
        var results = new List<SearchResult>();
        const string conn = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";

        var safe = query.Replace("'", "''");
        var sql = $"SELECT TOP 12 System.FileName, System.ItemPathDisplay " +
                  $"FROM SystemIndex " +
                  $"WHERE System.FileName LIKE '%{safe}%' " +
                  $"ORDER BY System.DateModified DESC";

        using var connection = new OleDbConnection(conn);
        connection.Open();
        using var cmd = new OleDbCommand(sql, connection);
        cmd.CommandTimeout = 3;
        using var reader = cmd.ExecuteReader();
        while (reader != null && reader.Read())
        {
            ct.ThrowIfCancellationRequested();
            var name = reader.IsDBNull(0) ? "" : reader.GetString(0);
            var path = reader.IsDBNull(1) ? "" : reader.GetString(1);
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
            var capturedPath = path;
            results.Add(new SearchResult
            {
                Icon = GetFileIcon(path),
                Title = name,
                Subtitle = path,
                Category = "Datei",
                OnExecute = () => Process.Start(new ProcessStartInfo
                    { FileName = capturedPath, UseShellExecute = true })
            });
            if (results.Count >= 10) break;
        }
        return results;
    }

    /// <summary>Fallback: alle wichtigen Benutzerordner, rekursiv bis Tiefe 3.</summary>
    private List<SearchResult> SearchFilesFallback(string query, CancellationToken ct)
    {
        var results = new List<SearchResult>();
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var searchDirs = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            profile,
        };

        foreach (var dir in searchDirs.Where(Directory.Exists).Distinct())
        {
            SearchDirRecursive(dir, query, 0, maxDepth: 3, results, ct);
            if (results.Count >= 10) break;
        }

        // Wenn immer noch nichts: alle Laufwerke, Tiefe 1
        if (results.Count == 0)
        {
            foreach (var drive in DriveInfo.GetDrives()
                         .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
            {
                SearchDirRecursive(drive.RootDirectory.FullName, query, 0, maxDepth: 1, results, ct);
                if (results.Count >= 10) break;
            }
        }

        return results;
    }

    private void SearchDirRecursive(string dir, string query, int depth, int maxDepth,
        List<SearchResult> results, CancellationToken ct)
    {
        if (depth > maxDepth || results.Count >= 10) return;
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly))
            {
                ct.ThrowIfCancellationRequested();
                if (!Path.GetFileName(file).Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
                var capturedFile = file;
                results.Add(new SearchResult
                {
                    Icon = GetFileIcon(file),
                    Title = Path.GetFileName(file),
                    Subtitle = file,
                    Category = "Datei",
                    OnExecute = () => Process.Start(new ProcessStartInfo
                        { FileName = capturedFile, UseShellExecute = true })
                });
                if (results.Count >= 10) return;
            }

            if (depth < maxDepth)
            {
                foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.TopDirectoryOnly))
                {
                    ct.ThrowIfCancellationRequested();
                    SearchDirRecursive(sub, query, depth + 1, maxDepth, results, ct);
                    if (results.Count >= 10) return;
                }
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private static string GetFileIcon(string path) =>
        Path.GetExtension(path).ToLower() switch
        {
            ".pdf" => "📕",
            ".doc" or ".docx" => "📝",
            ".xls" or ".xlsx" => "📊",
            ".ppt" or ".pptx" => "📊",
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" => "🖼️",
            ".mp4" or ".avi" or ".mkv" or ".mov" => "🎬",
            ".mp3" or ".wav" or ".flac" => "🎵",
            ".zip" or ".rar" or ".7z" => "📦",
            ".exe" or ".msi" => "⚙️",
            ".txt" or ".md" => "📄",
            _ => "📄"
        };
}

