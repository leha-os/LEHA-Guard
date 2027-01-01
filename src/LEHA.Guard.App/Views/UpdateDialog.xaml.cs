using System.Diagnostics;
using System.Windows;
using LEHA.Guard.App.Services;
using LEHA.Guard.Core;
using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Services;

namespace LEHA.Guard.App.Views;

public partial class UpdateDialog : Window
{
    private readonly UpdateManifest _manifest;
    private readonly UpdateService _updater;
    private readonly ProtectionCoordinator _coordinator;

    public UpdateDialog(UpdateManifest manifest, UpdateService updater, ProtectionCoordinator coordinator)
    {
        InitializeComponent();
        _manifest = manifest;
        _updater = updater;
        _coordinator = coordinator;

        VersionHeading.Text = $"LEHA Guard {manifest.VersionName}";
        ReleaseDateText.Text = $"Installed: {AppVersion.VersionName} • Release Date: {manifest.ReleaseDate}";
        HighlightsList.ItemsSource = manifest.Highlights;

        if (manifest.ForceUpdate)
        {
            SkipButton.Visibility = Visibility.Collapsed;
            LaterButton.Visibility = Visibility.Collapsed;
        }
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_manifest.ExeUrl))
        {
            if (!string.IsNullOrWhiteSpace(_manifest.ReleasePageUrl))
            {
                Process.Start(new ProcessStartInfo(_manifest.ReleasePageUrl) { UseShellExecute = true });
            }
            Close();
            return;
        }

        UpdateNowButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        SkipButton.IsEnabled = false;
        DownloadProgress.Visibility = Visibility.Visible;
        StatusText.Text = "Downloading installer and verifying SHA-256...";

        try
        {
            var progress = new Progress<double>(pct => DownloadProgress.Value = pct);
            string installerPath = await _updater.DownloadAndVerifyInstallerAsync(_manifest, progress);
            StatusText.Text = "Verified. Launching installer...";

            var confirm = System.Windows.MessageBox.Show(
                "The installer has been downloaded and verified. LEHA Guard will close and preserve all settings and evidence during installation. Continue?",
                AppVersion.ProductName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(installerPath) { UseShellExecute = true });
                ((App)System.Windows.Application.Current).ExitApplication();
            }
            else
            {
                UpdateNowButton.IsEnabled = true;
                LaterButton.IsEnabled = true;
                SkipButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Update failed: {ex.Message}";
            UpdateNowButton.IsEnabled = true;
            LaterButton.IsEnabled = true;
            SkipButton.IsEnabled = true;
        }
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        _coordinator.Settings.SkippedUpdateVersion = _manifest.VersionName;
        _coordinator.SaveSettings(_coordinator.Settings);
        Close();
    }

    private void OnLaterClick(object sender, RoutedEventArgs e) => Close();
}
