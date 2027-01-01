using System.Windows;
using LEHA.Guard.Core;

namespace LEHA.Guard.App.Views;

public partial class AboutDialog : Window
{
    public AboutDialog()
    {
        InitializeComponent();
        VersionLine.Text = $"Version {AppVersion.VersionName} (Build {AppVersion.VersionCode}) • {AppVersion.ReleaseDateDisplay}";
        CopyrightLine.Text = $"{AppVersion.Copyright} • {AppVersion.LicenseName}";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
