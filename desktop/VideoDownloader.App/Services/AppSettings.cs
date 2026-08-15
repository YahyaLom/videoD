using System.IO;
using System.Text.Json;

namespace VideoDownloader.App.Services;

public class AppSettings
{
    public string DownloadFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads", "VideoD");

    public int MaxConcurrent { get; set; } = 2;

    /// <summary>best | 1080 | 720 | 480 | audio</summary>
    public string Quality { get; set; } = "best";

    /// <summary>Uygulamaya elle yapistirilan adreslerde Chrome'un oturum
    /// cerezlerini kullan (giris gerektiren ders platformlari icin).</summary>
    public bool UseBrowserCookies { get; set; }

    /// <summary>Altyazilari indirip videoya goem (cevrimdisi izlerken ise yarar).</summary>
    public bool DownloadSubtitles { get; set; }

    /// <summary>Adres bir oynatma listesi/bolum ise tamamini indir.</summary>
    public bool AllowPlaylist { get; set; }

    /// <summary>Hiz merdivenini atla, dogrudan tek baglantiyla indir.
    /// Yavas ama sunucu korumalarina en az takilan mod.</summary>
    public bool SingleConnection { get; set; }

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "VideoD", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new();
        }
        catch { /* bozuk ayar dosyasi - varsayilanlara don */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath,
                JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* ayar kaydedilemezse uygulama calismaya devam eder */ }
    }
}
