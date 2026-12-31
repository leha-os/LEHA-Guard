using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;

    public event Action? ShowMainWindowRequested;
    public event Action? EnableProtectionRequested;
    public event Action? AwakeModeRequested;
    public event Action? DisplayOffRequested;
    public event Action? OpenHistoryRequested;
    public event Action? OpenSettingsRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "LEHA Guard • Idle",
            Visible = true
        };

        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                _notifyIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
            }
        }
        catch
        {
            _notifyIcon.Icon = System.Drawing.SystemIcons.Shield;
        }

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Enable Protection", null, (_, _) => EnableProtectionRequested?.Invoke());
        menu.Items.Add("Awake Mode", null, (_, _) => AwakeModeRequested?.Invoke());
        menu.Items.Add("Display Off", null, (_, _) => DisplayOffRequested?.Invoke());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("History", null, (_, _) => OpenHistoryRequested?.Invoke());
        menu.Items.Add("Settings", null, (_, _) => OpenSettingsRequested?.Invoke());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                ShowMainWindowRequested?.Invoke();
            }
        };
    }

    public void UpdateState(ProtectionState state)
    {
        string label = state switch
        {
            ProtectionState.Protected => "LEHA Guard • Protected",
            ProtectionState.GracePeriod => "LEHA Guard • Arming",
            ProtectionState.AwakeOnly => "LEHA Guard • Awake",
            ProtectionState.DisplayOff => "LEHA Guard • Display Off",
            _ => "LEHA Guard • Idle"
        };
        _notifyIcon.Text = label;
    }

    public void ShowBalloon(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(3500);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
