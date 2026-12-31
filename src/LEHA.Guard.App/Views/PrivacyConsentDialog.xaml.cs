using System.Windows;

namespace LEHA.Guard.App.Views;

public partial class PrivacyConsentDialog : Window
{
    public PrivacyConsentDialog()
    {
        InitializeComponent();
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
