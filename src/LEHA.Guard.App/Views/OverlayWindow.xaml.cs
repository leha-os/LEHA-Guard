using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using LEHA.Guard.App.Services;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Views;

public partial class OverlayWindow : Window
{
    private readonly ProtectionCoordinator _coordinator;
    private readonly DispatcherTimer _clockTimer;

    public bool AllowClose { get; set; }

    public OverlayWindow(ProtectionCoordinator coordinator, AppSettings settings, bool isPrimary)
    {
        InitializeComponent();
        _coordinator = coordinator;

        PinPanel.Visibility = isPrimary ? Visibility.Visible : Visibility.Collapsed;
        HelloButton.Visibility = settings.EnableWindowsHello ? Visibility.Visible : Visibility.Collapsed;

        ApplyOverlayTheme(settings);
        UpdateClock();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
    }

    public void FocusPinInput()
    {
        PinBox.Focus();
        Keyboard.Focus(PinBox);
    }

    public void UpdateGraceStatus(string statusText)
    {
        StatusText.Text = statusText;
    }

    private void ApplyOverlayTheme(AppSettings settings)
    {
        switch (settings.OverlayTheme)
        {
            case OverlayTheme.MinimalClock:
                Background = new SolidColorBrush(Color.FromRgb(0x05, 0x06, 0x08));
                break;
            case OverlayTheme.GlassDark:
                Background = new SolidColorBrush(Color.FromRgb(0x11, 0x15, 0x1C));
                GlassTint.Visibility = Visibility.Visible;
                break;
            case OverlayTheme.CustomImage when !string.IsNullOrWhiteSpace(settings.CustomOverlayImagePath) && File.Exists(settings.CustomOverlayImagePath):
                try
                {
                    CustomBgImage.Source = new BitmapImage(new Uri(settings.CustomOverlayImagePath));
                    CustomBgImage.Visibility = Visibility.Visible;
                    GlassTint.Visibility = Visibility.Visible;
                }
                catch
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x09, 0x0B, 0x0E));
                }
                break;
            default:
                Background = new SolidColorBrush(Color.FromRgb(0x09, 0x0B, 0x0E));
                break;
        }
    }

    private void UpdateClock()
    {
        DateTime now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("dddd, MMMM dd, yyyy");
    }

    private void OnPinChanged(object sender, RoutedEventArgs e)
    {
        DotsPanel.Children.Clear();
        int len = PinBox.Password.Length;
        for (int i = 0; i < len; i++)
        {
            DotsPanel.Children.Add(new Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = new SolidColorBrush(Color.FromRgb(0xD4, 0xB8, 0x86)),
                Margin = new Thickness(4, 0, 4, 0)
            });
        }
    }

    private void OnPinBoxKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AttemptPinUnlock();
            e.Handled = true;
        }
    }

    private void OnOverlayKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.System && e.SystemKey == Key.F4)
        {
            e.Handled = true;
        }
    }

    private void OnUnlockClick(object sender, RoutedEventArgs e) => AttemptPinUnlock();

    private void OnWindowsHelloClick(object sender, RoutedEventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (!_coordinator.TryUnlockWithWindowsHello(hwnd))
        {
            FeedbackText.Text = "Windows Hello verification canceled.";
        }
    }

    private void AttemptPinUnlock()
    {
        string pin = PinBox.Password;
        if (string.IsNullOrWhiteSpace(pin)) return;

        if (!_coordinator.TryUnlockWithPin(pin))
        {
            PinBox.Clear();
            FeedbackText.Text = "Incorrect PIN. Event recorded.";
            PlayShakeFeedback();
        }
    }

    private void PlayShakeFeedback()
    {
        var anim = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(320) };
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(-12, KeyTime.FromPercent(0.2)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(12, KeyTime.FromPercent(0.45)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(-8, KeyTime.FromPercent(0.7)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1.0)));
        ShakeTransform.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    private void OnOverlayClosing(object? sender, CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            return;
        }
        _clockTimer.Stop();
    }
}
