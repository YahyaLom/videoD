// VideoD Native Messaging Host
// Chrome tarafindan baslatilir. Chrome'un native messaging protokolunu konusur:
// stdin'den [4 bayt uzunluk][UTF-8 JSON] cerceveleri okur, mesaji calisan
// VideoD uygulamasina adli kanal (named pipe) uzerinden iletir. Uygulama
// calismiyorsa baslatir.

using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

const string PipeName = "VideoD.Pipe";
string baseDir = AppContext.BaseDirectory;
string logPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VideoD", "host.log");
Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

var stdin = Console.OpenStandardInput();
var stdout = Console.OpenStandardOutput();

while (true)
{
    var lenBuf = new byte[4];
    if (!ReadExact(stdin, lenBuf)) break;
    int len = BitConverter.ToInt32(lenBuf, 0);
    if (len <= 0 || len > 16 * 1024 * 1024) break;

    var buf = new byte[len];
    if (!ReadExact(stdin, buf)) break;
    string json = Encoding.UTF8.GetString(buf);
    Log($"Mesaj alindi ({len} bayt)");

    string response;
    try
    {
        ForwardToApp(json);
        response = "{\"ok\":true}";
    }
    catch (Exception ex)
    {
        Log("HATA: " + ex.Message);
        response = JsonSerializer.Serialize(new { ok = false, error = ex.Message });
    }

    var respBytes = Encoding.UTF8.GetBytes(response);
    stdout.Write(BitConverter.GetBytes(respBytes.Length));
    stdout.Write(respBytes);
    stdout.Flush();
}

return;

void Log(string s)
{
    try { File.AppendAllText(logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}\r\n"); }
    catch { /* log yazilamazsa sessizce devam */ }
}

static bool ReadExact(Stream s, byte[] buf)
{
    int off = 0;
    while (off < buf.Length)
    {
        int n = s.Read(buf, off, buf.Length - off);
        if (n == 0) return false;
        off += n;
    }
    return true;
}

void ForwardToApp(string json)
{
    if (TrySend(json, 700)) return;

    // Uygulama calismiyor - baslat ve kanal acilana kadar bekle
    string appPath = ResolveAppPath();
    Log("Uygulama baslatiliyor: " + appPath);
    Process.Start(new ProcessStartInfo(appPath) { UseShellExecute = true });

    var sw = Stopwatch.StartNew();
    while (sw.Elapsed < TimeSpan.FromSeconds(20))
    {
        if (TrySend(json, 1000)) return;
        Thread.Sleep(300);
    }
    throw new Exception("VideoD uygulamasina baglanilamadi (20 sn zaman asimi).");
}

bool TrySend(string json, int timeoutMs)
{
    try
    {
        using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
        pipe.Connect(timeoutMs);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
        writer.WriteLine(json);
        pipe.WaitForPipeDrain();
        return true;
    }
    catch
    {
        return false;
    }
}

string ResolveAppPath()
{
    // 1) Kurulum betiginin yazdigi apppath.txt
    string cfg = Path.Combine(baseDir, "apppath.txt");
    if (File.Exists(cfg))
    {
        string p = File.ReadAllText(cfg).Trim();
        if (File.Exists(p)) return p;
    }

    // 2) Ayni klasor (dagitim senaryosu)
    string sameDir = Path.Combine(baseDir, "VideoDownloader.App.exe");
    if (File.Exists(sameDir)) return sameDir;

    // 3) Gelistirme yerlesimi (bin klasorleri kardes konumda)
    string dev = Path.GetFullPath(Path.Combine(baseDir,
        @"..\..\..\..\VideoDownloader.App\bin\Debug\net9.0-windows\VideoDownloader.App.exe"));
    if (File.Exists(dev)) return dev;

    throw new FileNotFoundException(
        "VideoDownloader.App.exe bulunamadi. Host klasorune apppath.txt yerlestirin.");
}
