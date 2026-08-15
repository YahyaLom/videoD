using System.IO;
using System.IO.Pipes;
using System.Text;

namespace VideoDownloader.App.Services;

/// <summary>
/// Native host'tan (ve ikinci uygulama orneklerinden) gelen JSON mesajlarini
/// dinleyen adli kanal sunucusu. Her baglanti tek satirlik bir JSON mesaji tasir.
/// </summary>
public class PipeServer : IDisposable
{
    public const string PipeName = "VideoD.Pipe";

    public event Action<string>? MessageReceived;

    private readonly CancellationTokenSource _cts = new();

    public void Start() => Task.Run(LoopAsync);

    private async Task LoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(_cts.Token);

                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                var line = await reader.ReadLineAsync(_cts.Token);
                if (!string.IsNullOrWhiteSpace(line))
                    MessageReceived?.Invoke(line);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // kanal hatasi - kisa bekleyip yeniden dinle
                try { await Task.Delay(300, _cts.Token); } catch { break; }
            }
        }
    }

    /// <summary>Calisan ornege mesaj gonderir (ikinci ornek "activate" icin kullanir).</summary>
    public static bool TrySendToRunningInstance(string json, int timeoutMs = 1500)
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

    public void Dispose() => _cts.Cancel();
}
