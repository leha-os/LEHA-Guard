using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Views;

public partial class EvidenceViewerDialog : Window
{
    private readonly IntrusionEvent _ev;

    public EvidenceViewerDialog(IntrusionEvent ev)
    {
        InitializeComponent();
        _ev = ev;

        TitleText.Text = $"{ev.TriggerType} • {ev.TimestampUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}";
        MetaText.Text = $"Session: {ev.SessionId} • Device: {ev.DeviceState} • Details: {ev.Details}";

        var images = ev.PhotoPaths.Where(File.Exists).ToList();
        if (!string.IsNullOrWhiteSpace(ev.ScreenshotPath) && File.Exists(ev.ScreenshotPath))
        {
            images.Add(ev.ScreenshotPath);
        }

        PhotosList.ItemsSource = images;
        if (images.Count > 0)
        {
            PhotosList.SelectedIndex = 0;
        }

        if (!string.IsNullOrWhiteSpace(ev.VideoPath) && File.Exists(ev.VideoPath))
        {
            VideoPlayer.Source = new Uri(ev.VideoPath);
        }
        else
        {
            NoVideoText.Visibility = Visibility.Visible;
        }
    }

    private void OnPhotoSelected(object sender, SelectionChangedEventArgs e)
    {
        if (PhotosList.SelectedItem is string path && File.Exists(path))
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            FullPhotoImage.Source = bmp;
        }
    }

    private void OnPlayVideo(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.Source is not null) VideoPlayer.Play();
    }

    private void OnPauseVideo(object sender, RoutedEventArgs e) => VideoPlayer.Pause();
    private void OnStopVideo(object sender, RoutedEventArgs e) => VideoPlayer.Stop();

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        string? anyFile = _ev.PrimaryThumbnailPath ?? _ev.VideoPath;
        string? dir = anyFile is not null ? Path.GetDirectoryName(anyFile) : null;
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
    }

    private void OnViewerClosing(object? sender, CancelEventArgs e) => VideoPlayer.Stop();
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
