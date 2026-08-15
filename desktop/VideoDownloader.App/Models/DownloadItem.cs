using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace VideoDownloader.App.Models;

public class DownloadItem : INotifyPropertyChanged
{
    public DownloadRequest Request { get; }
    public Process? Process { get; set; }

    public DownloadItem(DownloadRequest request)
    {
        Request = request;
        _title = string.IsNullOrWhiteSpace(request.PageTitle)
            ? request.Url
            : request.PageTitle;
    }

    private string _title;
    public string Title { get => _title; set => Set(ref _title, value); }

    private string _status = "Sırada";
    public string Status { get => _status; set => Set(ref _status, value); }

    private double _progress;
    public double Progress { get => _progress; set => Set(ref _progress, value); }

    private bool _isIndeterminate;
    public bool IsIndeterminate { get => _isIndeterminate; set => Set(ref _isIndeterminate, value); }

    private string _detail = "";
    /// <summary>Hiz / ETA / boyut gibi anlik bilgiler.</summary>
    public string Detail { get => _detail; set => Set(ref _detail, value); }

    private string _filePath = "";
    public string FilePath { get => _filePath; set { Set(ref _filePath, value); Raise(nameof(CanOpen)); } }

    private bool _isActive;
    public bool IsActive
    {
        get => _isActive;
        set { Set(ref _isActive, value); Raise(nameof(CanCancel)); Raise(nameof(CanRetry)); }
    }

    private bool _isFailed;
    public bool IsFailed
    {
        get => _isFailed;
        set { Set(ref _isFailed, value); Raise(nameof(CanRetry)); }
    }

    private string _logPath = "";
    /// <summary>Bu ise ait tam yt-dlp ciktisinin dosya yolu.</summary>
    public string LogPath { get => _logPath; set { Set(ref _logPath, value); Raise(nameof(HasLog)); } }

    private int _concurrency = int.MaxValue;
    /// <summary>Son kullanilan es zamanli baglanti sayisi. Baslangicta MaxValue,
    /// boylece hiz merdiveninin en ustunden (en hizli) baslanir; sunucu direnip
    /// kademe dustukten sonra elle yeniden deneme o kademeden devam eder.</summary>
    public int Concurrency { get => _concurrency; set => Set(ref _concurrency, value); }

    public bool CanCancel => IsActive;
    public bool CanRetry => IsFailed && !IsActive;
    public bool CanOpen => !string.IsNullOrEmpty(FilePath);
    public bool HasLog => !string.IsNullOrEmpty(LogPath);

    public string Url => Request.Kind == "page" ? Request.PageUrl : Request.Url;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    private void Raise(string? name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
