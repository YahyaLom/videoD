using System.IO;

namespace VideoDownloader.App.Services;

/// <summary>yt-dlp ve ffmpeg konumlarini bulur.</summary>
public static class Tools
{
    public static string? YtDlpPath { get; } = FindFile("yt-dlp.exe");
    public static string? FfmpegDir { get; } = FindDirOf("ffmpeg.exe");

    public static bool Ready => YtDlpPath != null;

    private static string? FindFile(string exeName)
    {
        foreach (var dir in CandidateDirs())
        {
            var p = Path.Combine(dir, exeName);
            if (File.Exists(p)) return p;
        }
        return FindOnPath(exeName);
    }

    private static string? FindDirOf(string exeName)
    {
        var f = FindFile(exeName);
        return f == null ? null : Path.GetDirectoryName(f);
    }

    /// <summary>exe klasorunden yukari dogru cikarak "tools" klasorlerini dener
    /// (gelistirmede depo koku, dagitimda exe yani).</summary>
    private static IEnumerable<string> CandidateDirs()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 7; i++)
        {
            yield return Path.Combine(dir, "tools");
            yield return dir;
            var parent = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            if (parent == null) break;
            dir = parent;
        }
    }

    private static string? FindOnPath(string exeName)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(p)) return p;
            }
            catch { /* bozuk PATH girdisi */ }
        }
        return null;
    }
}
