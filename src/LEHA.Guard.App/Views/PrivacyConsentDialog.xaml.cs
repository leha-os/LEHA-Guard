using System.Windows;
using LEHA.Guard.App.Services;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Views;

public partial class PrivacyConsentDialog : Window
{
    public PrivacyConsentDialog()
    {
        InitializeComponent();
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        PrivacyTitleText.Text = Loc.T("PrivacyTitle");
        PrivacyHeadlineText.Text = Loc.T("PrivacyHeadline");
        Body1Text.Text = Loc.T("PrivacyBody1");
        Body2Text.Text = Loc.T("PrivacyBody2");
        CheckText.Text = Loc.T("PrivacyCheck");
        DeclineButton.Content = Loc.T("PrivacyExit");
        AcceptButton.Content = Loc.T("PrivacyConfirm");
    }

    private void OnToggleLanguage(object sender, RoutedEventArgs e)
    {
        Loc.SetLanguage(Loc.Current == AppLanguage.English ? AppLanguage.Vietnamese : AppLanguage.English);
        ApplyLocalization();
    }

    private void OnConsentChanged(object sender, RoutedEventArgs e)
    {
        AcceptButton.IsEnabled = ConsentCheck.IsChecked == true;
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnDeclineClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
