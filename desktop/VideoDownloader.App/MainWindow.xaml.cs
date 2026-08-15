using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using VideoDownloader.App.Models;
using VideoDownloader.App.Services;

namespace VideoDownloader.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly DownloadManager _manager;
    private readonly PipeServer _pipeServer = new();

    /// <summary>Kurulum bitene kadar arayuz olaylari ayarlari degistirmemeli.</summary>
    private bool _initialized;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public MainWindow()
    {
        InitializeComponent();

        _manager = new DownloadManager(_settings.MaxConcurrent)
        {
            DownloadFolderProvider = () => _settings.DownloadFolder,
            QualityProvider = () => _settings.Quality,
            OptionsProvider = () => new DownloadOptions
            {
                UseBrowserCookies = _settings.UseBrowserCookies,
                DownloadSubtitles = _settings.DownloadSubtitles,
                AllowPlaylist = _settings.AllowPlaylist,
                SingleConnection = _settings.SingleConnection
            }
        };

        DownloadList.ItemsSource = _manager.Items;
        _manager.Items.CollectionChanged += Items_CollectionChanged;
        FolderText.Text = _settings.DownloadFolder;

        _pipeServer.MessageReceived += OnPipeMessage;
        _pipeServer.Start();

        RestoreQualitySelection();
        BrowserCookiesBox.IsChecked = _settings.UseBrowserCookies;
        SubtitlesBox.IsChecked = _settings.DownloadSubtitles;
        PlaylistBox.IsChecked = _settings.AllowPlaylist;
        SingleConnectionBox.IsChecked = _settings.SingleConnection;
        CheckTools();

        Closing += MainWindow_Closing;
        Closed += (_, _) =>
        {
            _pipeServer.Dispose();
            _manager.CancelAll();
        };

        _initialized = true;
    }

    private void RestoreQualitySelection()
    {
        foreach (ComboBoxItem cbItem in QualityBox.Items)
        {
            if ((string?)cbItem.Tag == _settings.Quality)
            {
                QualityBox.SelectedItem = cbItem;
                return;
            }
        }
    }

    /// <summary>Calisan indirme varsa kapatmadan once uyarir - sessizce
    /// kesilen indirmeler kullaniciya "sebepsiz hata" gibi gorunuyordu.</summary>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        int active = _manager.ActiveCount;
        if (active == 0) return;

        var answer = MessageBox.Show(
            $"{active} indirme sürüyor. Uygulamayı kapatırsanız bunlar duracak.\n\n" +
            "Yarım kalan dosyalar korunur; sonra 'Yeniden Dene' ile kaldığı yerden devam edebilirsiniz.\n\n" +
            "Yine de kapatılsın mı?",
            "VideoD", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (answer == MessageBoxResult.No) e.Cancel = true;
    }

    private void Items_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        EmptyHint.Visibility = _manager.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void CheckTools()
    {
        if (Tools.YtDlpPath == null)
        {
            ToolWarningText.Text =
                "yt-dlp.exe bulunamadı — indirme çalışmaz. Proje kökünde scripts\\setup-tools.ps1 betiğini çalıştırın.";
            ToolWarning.Visibility = Visibility.Visible;
        }
        else if (Tools.FfmpegDir == null)
        {
            ToolWarningText.Text =
                "ffmpeg bulunamadı — parçalı (HLS/DASH) videolar birleştirilemez. scripts\\setup-tools.ps1 betiğini çalıştırın.";
            ToolWarning.Visibility = Visibility.Visible;
        }
    }

    // ---- Eklentiden gelen mesajlar -----------------------------------------

    private void OnPipeMessage(string json)
    {
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var req = JsonSerializer.Deserialize<DownloadRequest>(json, JsonOpts);
                if (req == null) return;

                if (req.Type == "activate")
                {
                    BringToFront();
                    return;
                }

                if (req.Type == "download" &&
                    (!string.IsNullOrWhiteSpace(req.Url) || !string.IsNullOrWhiteSpace(req.PageUrl)))
                {
                    _manager.Enqueue(req);
                    BringToFront();
                }
            }
            catch
            {
                // bozuk mesaj - yoksay
            }
        });
    }

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        Topmost = true;
        Topmost = false;
    }

    // ---- Arayuz olaylari ----------------------------------------------------

    private void ManualDownload_Click(object sender, RoutedEventArgs e) => StartManualDownload();

    private void UrlBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) StartManualDownload();
    }

    private void StartManualDownload()
    {
        var url = UrlBox.Text.Trim();
        if (url.Length == 0) return;
        if (!url.StartsWith("http://") && !url.StartsWith("https://"))
        {
            MessageBox.Show("Geçerli bir http(s) adresi girin.", "VideoD",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _manager.Enqueue(new DownloadRequest
        {
            Type = "download",
            Kind = "page",
            PageUrl = url,
            Url = url,
            PageTitle = url
        });
        UrlBox.Clear();
    }

    private void CancelItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is DownloadItem item)
            _manager.Cancel(item);
    }

    private void RetryItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is DownloadItem item)
            _manager.Retry(item);
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not DownloadItem item) return;
        try
        {
            if (File.Exists(item.LogPath))
                Process.Start(new ProcessStartInfo("notepad.exe", item.LogPath));
        }
        catch { /* not defteri acilamadi */ }
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;

        _settings.UseBrowserCookies = BrowserCookiesBox.IsChecked == true;
        _settings.DownloadSubtitles = SubtitlesBox.IsChecked == true;
        _settings.AllowPlaylist = PlaylistBox.IsChecked == true;
        _settings.SingleConnection = SingleConnectionBox.IsChecked == true;
        _settings.Save();
    }

    private void Quality_Changed(object sender, SelectionChangedEventArgs e)
    {
        // InitializeComponent sirasinda XAML'deki SelectedIndex="0" bu olayi tetikler;
        // korumasiz birakilirsa kullanicinin kayitli tercihini "best" ile ezer.
        if (!_initialized) return;

        if (QualityBox.SelectedItem is ComboBoxItem cbItem && cbItem.Tag is string q)
        {
            _settings.Quality = q;
            _settings.Save();
        }
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not DownloadItem item) return;
        try
        {
            if (File.Exists(item.FilePath))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.FilePath}\""));
            else
                OpenDownloadFolder();
        }
        catch { /* explorer acilamadi */ }
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "İndirme klasörünü seçin",
            InitialDirectory = _settings.DownloadFolder
        };
        if (dialog.ShowDialog(this) == true)
        {
            _settings.DownloadFolder = dialog.FolderName;
            _settings.Save();
            FolderText.Text = _settings.DownloadFolder;
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => OpenDownloadFolder();

    private void OpenDownloadFolder()
    {
        try
        {
            Directory.CreateDirectory(_settings.DownloadFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", _settings.DownloadFolder));
        }
        catch { /* explorer acilamadi */ }
    }
}
