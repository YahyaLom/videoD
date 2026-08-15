using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using VideoDownloader.App.Models;

namespace VideoDownloader.App.Services;

/// <summary>
/// Indirme kuyrugunu yonetir; her is icin yt-dlp'yi alt surec olarak calistirir,
/// ilerleme ciktisini ayristirip DownloadItem uzerinden arayuze yansitir.
/// Her isin tam ciktisi ayri bir gunluk dosyasina yazilir; hata durumunda
/// kullanici bu gunlugu arayuzden acabilir.
/// </summary>
public class DownloadManager
{
    public ObservableCollection<DownloadItem> Items { get; } = new();

    public Func<string> DownloadFolderProvider { get; set; } =
        () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads", "VideoD");

    /// <summary>Arayuzdeki kalite secimi (yt-dlp format ifadesi uretilir).</summary>
    public Func<string> QualityProvider { get; set; } = () => "best";

    /// <summary>Arayuzdeki ek secenekler (oturum cerezi, altyazi, oynatma listesi).</summary>
    public Func<DownloadOptions> OptionsProvider { get; set; } = () => new DownloadOptions();

    private readonly SemaphoreSlim _slots;

    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VideoD", "logs");

    /// <summary>Hiz merdiveni: hizli baslar, sunucu direnirse kademeli yavaslar.</summary>
    private static readonly int[] ConcurrencyLadder = { 8, 4, 2, 1 };

    private static readonly Regex ProgressRe = new(
        @"\[download\]\s+(?<p>[\d\.]+)%(?:\s+of\s+~?\s*(?<size>[^\s]+))?(?:\s+at\s+(?<sp>[^\s]+))?(?:\s+ETA\s+(?<eta>[^\s]+))?",
        RegexOptions.Compiled);
    private static readonly Regex DestinationRe = new(
        @"\[download\]\s+Destination:\s+(?<f>.+)$", RegexOptions.Compiled);
    private static readonly Regex MergerRe = new(
        @"\[Merger\]\s+Merging formats into\s+""(?<f>.+)""", RegexOptions.Compiled);
    private static readonly Regex AlreadyRe = new(
        @"\[download\]\s+(?<f>.+?)\s+has already been downloaded", RegexOptions.Compiled);
    private static readonly Regex TitleRe = new(
        @"\[download\]\s+Downloading item|\[info\]\s+(?<id>\S+):\s+Downloading", RegexOptions.Compiled);

    public DownloadManager(int maxConcurrent = 2)
    {
        _slots = new SemaphoreSlim(Math.Max(1, maxConcurrent));
        try { Directory.CreateDirectory(LogDir); } catch { /* gunluk klasoru acilamadi */ }
    }

    public void Enqueue(DownloadRequest request)
    {
        var item = new DownloadItem(request);
        Items.Insert(0, item);
        _ = RunAsync(item);
    }

    public void Retry(DownloadItem item)
    {
        if (item.IsActive) return;
        item.IsFailed = false;
        item.Progress = 0;
        item.Status = "Sırada";
        item.Detail = "Kaldığı yerden devam edilecek";
        _ = RunAsync(item);
    }

    public void Cancel(DownloadItem item)
    {
        try
        {
            if (item.Process is { HasExited: false } p)
                p.Kill(entireProcessTree: true);
            item.Status = "İptal edildi";
            item.Detail = "Yeniden denerseniz kaldığı yerden devam eder";
            item.IsActive = false;
            item.IsFailed = true;
        }
        catch { /* surec zaten bitmis olabilir */ }
    }

    /// <summary>Uygulama kapanirken calisan tum indirmeleri sonlandirir.</summary>
    public void CancelAll()
    {
        foreach (var item in Items.ToList())
        {
            try
            {
                if (item.Process is { HasExited: false } p)
                    p.Kill(entireProcessTree: true);
            }
            catch { /* yoksay */ }
        }
    }

    public int ActiveCount => Items.Count(i => i.IsActive);

    private async Task RunAsync(DownloadItem item)
    {
        await _slots.WaitAsync();
        try
        {
            if (Tools.YtDlpPath == null)
            {
                Fail(item, "yt-dlp.exe bulunamadı. scripts\\setup-tools.ps1 betiğini çalıştırın.");
                return;
            }

            var folder = DownloadFolderProvider();
            Directory.CreateDirectory(folder);

            var logPath = Path.Combine(LogDir,
                $"{DateTime.Now:yyyyMMdd-HHmmss}-{Math.Abs(item.Url.GetHashCode()):x8}.log");
            item.LogPath = logPath;

            // FileShare.ReadWrite sart: kullanici "Gunluk" dugmesine cogunlukla indirme
            // SURERKEN basar; ozel kilit tutarsak Not Defteri dosyayi hic acamaz.
            // BOM'lu UTF-8: Not Defteri BOM'suz dosyalarda Turkce karakterleri
            // ANSI sanip bozuk gosterebiliyor.
            await using var logStream = new FileStream(
                logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            await using var log = new StreamWriter(logStream, new UTF8Encoding(true))
            { AutoFlush = true };
            await log.WriteLineAsync($"# VideoD günlüğü — {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            await log.WriteLineAsync($"# URL: {item.Url}");

            item.IsFailed = false;

            var opts = OptionsProvider();

            // Tek baglanti modu: merdiveni hic kullanma, dogrudan en uyumlu
            // kademeden basla. Hizdan feragat edip basari sansini en yuksege cikarir.
            // Aksi halde hiz merdiveni: sunucu korumasi 8 paralel baglantiyi
            // engellerse basarisiz saymak yerine kademeli yavaslatip yeniden dene.
            int[] ladder;
            if (opts.SingleConnection)
            {
                ladder = new[] { 1 };
                await log.WriteLineAsync("# Mod: tek bağlantı (kullanıcı seçimi)");
            }
            else
            {
                ladder = ConcurrencyLadder
                    .SkipWhile(c => c > item.Concurrency)   // elle yeniden denemede kaldigi seviyeden basla
                    .ToArray();
                if (ladder.Length == 0) ladder = new[] { ConcurrencyLadder[^1] };
            }

            for (int attempt = 0; attempt < ladder.Length; attempt++)
            {
                int frags = ladder[attempt];
                item.Concurrency = frags;

                var psi = BuildStartInfo(item.Request, folder, QualityProvider(), opts, frags);

                await log.WriteLineAsync();
                await log.WriteLineAsync($"# --- Deneme {attempt + 1}/{ladder.Length} " +
                                         $"({frags} eşzamanlı bağlantı) ---");
                await log.WriteLineAsync($"# Komut: {psi.FileName} {string.Join(" ", psi.ArgumentList)}");
                await log.WriteLineAsync();

                item.Status = "İndiriliyor";
                item.IsActive = true;
                item.IsIndeterminate = true;
                item.Detail = attempt == 0
                    ? (opts.SingleConnection ? "Tek bağlantı modu" : $"{frags} bağlantı")
                    : $"{frags} bağlantıyla yeniden deneniyor (daha yavaş, daha güvenli)";

                var (exitCode, tailLines) = await RunProcessAsync(item, psi, log);

                item.IsActive = false;
                item.IsIndeterminate = false;

                if (item.Status == "İptal edildi") return;

                if (exitCode == 0)
                {
                    item.Status = "Tamamlandı";
                    item.IsFailed = false;
                    item.Progress = 100;
                    item.Detail = item.FilePath.Length > 0
                        ? Path.GetFileName(item.FilePath)
                        : "İndirme bitti";
                    await log.WriteLineAsync($"\n# SONUÇ: başarılı ({frags} bağlantı)");
                    return;
                }

                var reason = Explain(tailLines, exitCode, item.Request.Kind);
                bool slowerMayHelp = IsThrottleError(tailLines);
                bool hasNextStep = attempt < ladder.Length - 1;

                await log.WriteLineAsync(
                    $"\n# Deneme {attempt + 1} başarısız (çıkış kodu {exitCode}) — {reason}");

                if (slowerMayHelp && hasNextStep)
                {
                    int next = ladder[attempt + 1];
                    item.Status = "Yavaşlatılıyor";
                    item.Detail = $"Sunucu hız sınırı uyguladı — {next} bağlantıyla yeniden denenecek";
                    item.Progress = 0;
                    await log.WriteLineAsync(
                        $"# Hız sınırı algılandı; {next} bağlantıyla yeniden denenecek.");
                    await Task.Delay(TimeSpan.FromSeconds(5));
                    continue;
                }

                // Yavaslatmanin fayda etmeyecegi hata (DRM, 404, yetki...) ya da
                // merdivenin sonu: burada dur.
                if (slowerMayHelp && !hasNextStep)
                    reason = "Tek bağlantıyla bile indirilemedi — sunucu engelliyor olabilir. " + reason;

                Fail(item, reason);
                await log.WriteLineAsync($"\n# SONUÇ: hata — {reason}");
                return;
            }
        }
        catch (Exception ex)
        {
            Fail(item, ex.Message);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>yt-dlp'yi calistirir; cikis kodunu ve son ciktu satirlarini dondurur.</summary>
    private static async Task<(int ExitCode, string[] Tail)> RunProcessAsync(
        DownloadItem item, ProcessStartInfo psi, StreamWriter log)
    {
        var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        item.Process = proc;

        var tail = new Queue<string>();   // son satirlar - hata ozeti icin
        var lockObj = new object();

        void Capture(string line)
        {
            lock (lockObj)
            {
                log.WriteLine(line);
                tail.Enqueue(line);
                while (tail.Count > 60) tail.Dequeue();
            }
            OnOutputLine(item, line);
        }

        proc.OutputDataReceived += (_, e) => { if (e.Data != null) Capture(e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) Capture(e.Data); };

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        await proc.WaitForExitAsync();

        lock (lockObj) return (proc.ExitCode, tail.ToArray());
    }

    /// <summary>Hata, es zamanli baglanti sayisini dusurmekle asilabilir mi?
    /// Hiz siniri / baglanti kesilmesi evet; DRM, 404, yetki hatasi hayir.</summary>
    private static bool IsThrottleError(string[] tailLines)
    {
        var all = string.Join("\n", tailLines);

        // Kalici hatalar: yavaslatmak bunlari cozmez, bosuna zaman harcamayalim.
        // Cloudflare/bot korumasi da buraya dahil - bir erisim denetimidir ve
        // yavaslayarak "asilacak" bir sey degil; israrla denemek de dogru olmaz.
        if (Regex.IsMatch(all,
                @"DRM|Widevine|PlayReady|ContentProtection|Unsupported URL|Private video|" +
                @"members-only|No space left|HTTP Error 404|geo.?restrict|" +
                @"could not (copy|decrypt).*cookie|Sign in to confirm|" +
                @"Cloudflare|anti-?bot|challenge|impersonate",
                RegexOptions.IgnoreCase))
            return false;

        // Hiz siniri / asiri yuk / baglanti kopmasi belirtileri
        return Regex.IsMatch(all,
            @"HTTP Error 429|Too Many Requests|HTTP Error 5\d\d|Service Unavailable|" +
            @"Connection (reset|aborted|refused)|timed out|timeout|" +
            @"fragment.{0,40}(not found|error|failed)|Unable to download fragment|" +
            @"giving up after|HTTP Error 403|IncompleteRead|ConnectionError|" +
            @"RemoteDisconnected|BadStatusLine",
            RegexOptions.IgnoreCase);
    }

    private static void Fail(DownloadItem item, string reason)
    {
        item.Status = "Hata";
        item.Detail = reason;
        item.IsActive = false;
        item.IsFailed = true;
        item.IsIndeterminate = false;
    }

    /// <summary>yt-dlp ciktisindaki ham hatayi kullanicinin anlayacagi bir cumleye cevirir.
    /// kind bilgisi onemli: kullanici zaten eklentiden gonderdiyse "eklentiden gonderin"
    /// demek yaniltici olur; bunun yerine yakalanan akisi secmesini onerir.</summary>
    private static string Explain(string[] tailLines, int exitCode, string kind = "page")
    {
        var all = string.Join("\n", tailLines);
        bool fromPage = kind == "page";

        // Cloudflare gibi bot korumasi: bu bir erisim denetimi. Ne asariz ne de
        // etrafindan dolasmayi oneririz - site otomatik erisim istemedigini soyluyor.
        if (Regex.IsMatch(all, @"Cloudflare|anti-?bot|challenge|impersonate|JavaScript is required",
                RegexOptions.IgnoreCase))
            return "Site otomatik erişimi engelliyor (Cloudflare bot koruması). " +
                   "Bu bir erişim denetimidir; VideoD bunu aşmaz. Bu siteden indirme yapılamaz.";

        // DRM once kontrol edilir - bu asilamaz bir sinirdir, cozum onerilmez
        if (Regex.IsMatch(all, @"DRM|Widevine|PlayReady|ContentProtection|cenc|encrypted",
                RegexOptions.IgnoreCase))
            return "Bu içerik DRM korumalı — indirilemez. (Netflix, Disney+ gibi platformlar)";

        if (Regex.IsMatch(all, @"could not (copy|decrypt).*cookie|failed to decrypt.*cookie|DPAPI|unable to (open|read).*Cookies",
                RegexOptions.IgnoreCase))
            return "Chrome çerezleri okunamadı. Chrome'u tamamen kapatıp tekrar deneyin; " +
                   "olmazsa videoyu tarayıcıda açıp eklentiden gönderin (en güvenilir yol).";

        if (all.Contains("Sign in to confirm", StringComparison.OrdinalIgnoreCase) ||
            all.Contains("bot", StringComparison.OrdinalIgnoreCase) && all.Contains("confirm", StringComparison.OrdinalIgnoreCase))
            return "Site oturum açmanızı istiyor. Videoyu tarayıcıda açıp eklentiden tekrar gönderin (çerezler aktarılır).";

        if (all.Contains("HTTP Error 403", StringComparison.OrdinalIgnoreCase))
            return fromPage
                ? "Sunucu sayfaya erişimi reddetti (403). Popup'ta listelenen HLS/DASH " +
                  "akışını seçip gönderin — sayfa yerine videonun kendisi istenir."
                : "Sunucu akışa erişimi reddetti (403). Bağlantının süresi dolmuş olabilir; " +
                  "sayfayı yenileyip videoyu yeniden başlatın, sonra tekrar gönderin.";

        if (all.Contains("HTTP Error 404", StringComparison.OrdinalIgnoreCase))
            return "Video adresi bulunamadı (404). Bağlantı süresi dolmuş olabilir; sayfayı yenileyip tekrar deneyin.";

        if (all.Contains("Private video", StringComparison.OrdinalIgnoreCase) ||
            all.Contains("members-only", StringComparison.OrdinalIgnoreCase))
            return "Video özel veya üyelere özel — erişim yetkiniz yok.";

        if (all.Contains("geo", StringComparison.OrdinalIgnoreCase) &&
            all.Contains("restrict", StringComparison.OrdinalIgnoreCase))
            return "İçerik bulunduğunuz ülkede erişime kapalı.";

        if (all.Contains("Unsupported URL", StringComparison.OrdinalIgnoreCase))
            return fromPage
                ? "yt-dlp bu sayfayı tanımıyor. Popup'ta listelenen HLS/DASH akışını seçin " +
                  "(sayfa düğmesi yerine listedeki M3U8/DASH satırındaki İndir'e basın)."
                : "Bu akış biçimi çözümlenemedi. Videoyu tarayıcıda başlatıp popup'taki " +
                  "listeyi yenileyin, başka bir akış görünebilir.";

        if (all.Contains("ffmpeg", StringComparison.OrdinalIgnoreCase) &&
            all.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "ffmpeg bulunamadı — parçalar birleştirilemedi. scripts\\setup-tools.ps1 çalıştırın.";

        if (all.Contains("No space left", StringComparison.OrdinalIgnoreCase) ||
            all.Contains("disk", StringComparison.OrdinalIgnoreCase) && all.Contains("full", StringComparison.OrdinalIgnoreCase))
            return "Diskte yer kalmadı.";

        if (Regex.IsMatch(all, @"Temporary failure|getaddrinfo|Connection (reset|refused|aborted)|timed out",
                RegexOptions.IgnoreCase))
            return "Ağ bağlantısı koptu. 'Yeniden Dene' kaldığı yerden devam eder.";

        // Ham ERROR satirini goster - en azindan bir ipucu olsun
        var errLine = tailLines.LastOrDefault(l =>
            l.TrimStart().StartsWith("ERROR", StringComparison.OrdinalIgnoreCase));
        if (errLine != null)
        {
            var clean = errLine.Trim();
            if (clean.Length > 160) clean = clean[..160] + "…";
            return clean;
        }

        return $"Beklenmeyen hata (çıkış kodu {exitCode}). Ayrıntılar için günlüğe bakın.";
    }

    private static string FormatSelector(string quality) => quality switch
    {
        "1080" => "bv*[height<=1080]+ba/b[height<=1080]/b",
        "720"  => "bv*[height<=720]+ba/b[height<=720]/b",
        "480"  => "bv*[height<=480]+ba/b[height<=480]/b",
        "audio" => "ba/b",
        _ => "bv*+ba/b"
    };

    private static ProcessStartInfo BuildStartInfo(
        DownloadRequest req, string folder, string quality, DownloadOptions opts, int concurrentFragments)
    {
        var psi = new ProcessStartInfo(Tools.YtDlpPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

        var a = psi.ArgumentList;
        a.Add("--newline");
        if (!opts.AllowPlaylist) a.Add("--no-playlist");
        a.Add("--windows-filenames");
        a.Add("--no-mtime");
        a.Add("--continue");                            // yarida kalani kaldigi yerden surdur
        a.Add("--concurrent-fragments"); a.Add(concurrentFragments.ToString());
        a.Add("--retries"); a.Add("10");
        a.Add("--fragment-retries"); a.Add("10");
        a.Add("--file-access-retries"); a.Add("5");

        // Merdivenin alt basamaklarinda sunucuyu daha az zorla: istekler arasi
        // bekleme koy. Yavaslatiyoruz ama amac zaten "yavas ama bitsin".
        if (concurrentFragments <= 2)
        {
            a.Add("--sleep-requests"); a.Add("1");
            a.Add("--retry-sleep"); a.Add("linear=1::5");
        }
        a.Add("-o"); a.Add(Path.Combine(folder, "%(title).200B [%(id)s].%(ext)s"));

        if (quality == "audio")
        {
            a.Add("-f"); a.Add(FormatSelector(quality));
            a.Add("-x");
            a.Add("--audio-format"); a.Add("mp3");
        }
        else
        {
            a.Add("-f"); a.Add(FormatSelector(quality));
            a.Add("--merge-output-format"); a.Add("mp4");
        }

        if (opts.DownloadSubtitles && quality != "audio")
        {
            // Cevrimdisi izlerken altyazi ise yarar; goemme basarisiz olursa
            // yan dosya olarak kalir (--write-subs sayesinde)
            a.Add("--write-subs");
            a.Add("--write-auto-subs");
            a.Add("--sub-langs"); a.Add("tr,en,-live_chat");
            a.Add("--embed-subs");
        }

        if (Tools.FfmpegDir != null)
        {
            a.Add("--ffmpeg-location"); a.Add(Tools.FfmpegDir);
        }

        var h = req.Headers;
        if (!string.IsNullOrWhiteSpace(h.UserAgent))
        {
            a.Add("--user-agent"); a.Add(h.UserAgent);
        }

        string targetUrl = req.Kind == "page" ? req.PageUrl : req.Url;

        // Dogrudan akis URL'sinde CDN cogu zaman Referer ister
        if (req.Kind != "page" && !string.IsNullOrWhiteSpace(h.Referer))
        {
            a.Add("--referer"); a.Add(h.Referer);
        }

        if (!string.IsNullOrWhiteSpace(h.Cookie))
        {
            // Eklentiden gelen cerez en isabetlisi: tam o sayfaya ait
            a.Add("--add-header"); a.Add("Cookie: " + h.Cookie);
        }
        else if (opts.UseBrowserCookies)
        {
            // Elle yapistirilan adreslerde eklenti cerezi yok; giris gerektiren
            // platformlar icin Chrome profilinden okumayi dene
            a.Add("--cookies-from-browser"); a.Add("chrome");
        }

        a.Add(targetUrl);
        return psi;
    }

    private static void OnOutputLine(DownloadItem item, string line)
    {
        // UI thread'ine gecis: bagli ozellikler oradan guncellenmeli
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            var m = ProgressRe.Match(line);
            if (m.Success)
            {
                if (double.TryParse(m.Groups["p"].Value,
                        System.Globalization.CultureInfo.InvariantCulture, out var pct))
                {
                    item.IsIndeterminate = false;
                    item.Progress = pct;
                }
                var parts = new List<string>();
                if (m.Groups["size"].Success) parts.Add(m.Groups["size"].Value);
                if (m.Groups["sp"].Success) parts.Add(m.Groups["sp"].Value);
                if (m.Groups["eta"].Success) parts.Add("ETA " + m.Groups["eta"].Value);
                if (parts.Count > 0) item.Detail = string.Join("  ·  ", parts);
                return;
            }

            var dest = DestinationRe.Match(line);
            if (dest.Success)
            {
                var f = dest.Groups["f"].Value.Trim();
                item.FilePath = f;
                if (item.Title == item.Request.Url || item.Title.Length == 0)
                    item.Title = Path.GetFileNameWithoutExtension(f);
                return;
            }

            var merged = MergerRe.Match(line);
            if (merged.Success)
            {
                item.Status = "Birleştiriliyor";
                item.IsIndeterminate = true;
                item.FilePath = merged.Groups["f"].Value.Trim();
                return;
            }

            var already = AlreadyRe.Match(line);
            if (already.Success)
            {
                item.FilePath = already.Groups["f"].Value.Trim();
                return;
            }

            if (line.StartsWith("[ffmpeg]") || line.StartsWith("[Fixup"))
            {
                item.Status = "İşleniyor";
                item.IsIndeterminate = true;
            }
        });
    }
}
