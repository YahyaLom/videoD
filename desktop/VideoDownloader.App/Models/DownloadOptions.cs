namespace VideoDownloader.App.Models;

/// <summary>Indirme sirasinda uygulanacak arayuz secenekleri.</summary>
public class DownloadOptions
{
    /// <summary>Elle girilen adreslerde Chrome oturum cerezlerini kullan.</summary>
    public bool UseBrowserCookies { get; set; }

    /// <summary>Altyazilari indir ve MP4'e goem.</summary>
    public bool DownloadSubtitles { get; set; }

    /// <summary>Oynatma listesi/bolum ise tamamini indir.</summary>
    public bool AllowPlaylist { get; set; }

    /// <summary>Hiz merdivenini atla, dogrudan tek baglantiyla indir.</summary>
    public bool SingleConnection { get; set; }
}
