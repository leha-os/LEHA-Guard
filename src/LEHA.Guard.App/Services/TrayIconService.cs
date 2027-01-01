using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _headerItem;
    private readonly ToolStripMenuItem _enableItem;
    private readonly ToolStripMenuItem _awakeItem;
    private readonly ToolStripMenuItem _darkItem;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _historyItem;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _exitItem;
    private ProtectionState _lastState = ProtectionState.Idle;

    public event Action? ShowMainWindowRequested;
    public event Action? EnableProtectionRequested;
    public event Action? AwakeModeRequested;
    public event Action? DisplayOffRequested;
    public event Action? OpenHistoryRequested;
    public event Action? OpenSettingsRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = "LEHA Guard • Standby",
            Visible = true
        };

        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                _notifyIcon.Icon = Icon.ExtractAssociatedIcon(exePath);
            }
        }
        catch
        {
            _notifyIcon.Icon = SystemIcons.Shield;
        }

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = false,
            DropShadowEnabled = true,
            BackColor = System.Drawing.Color.FromArgb(0x15, 0x18, 0x1E),
            ForeColor = System.Drawing.Color.FromArgb(0xF2, 0xEF, 0xE9),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            Padding = new Padding(4, 6, 4, 6),
            Renderer = new LuxuryTrayRenderer()
        };

        _headerItem = new ToolStripMenuItem("LEHA GUARD • STANDBY")
        {
            Enabled = false,
            Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
            ForeColor = System.Drawing.Color.FromArgb(0xD4, 0xB8, 0x86),
            Padding = new Padding(10, 6, 14, 6)
        };

        _enableItem = CreateItem(Loc.T("TrayEnable"), isAccent: true, () => EnableProtectionRequested?.Invoke());
        _awakeItem = CreateItem(Loc.T("TrayAwake"), isAccent: false, () => AwakeModeRequested?.Invoke());
        _darkItem = CreateItem(Loc.T("TrayDark"), isAccent: false, () => DisplayOffRequested?.Invoke());
        _openItem = CreateItem(Loc.T("TrayOpen"), isAccent: false, () => ShowMainWindowRequested?.Invoke());
        _historyItem = CreateItem(Loc.T("TrayHistory"), isAccent: false, () => OpenHistoryRequested?.Invoke());
        _settingsItem = CreateItem(Loc.T("TraySettings"), isAccent: false, () => OpenSettingsRequested?.Invoke());
        _exitItem = CreateItem(Loc.T("TrayExit"), isAccent: false, () => ExitRequested?.Invoke());
        _exitItem.ForeColor = System.Drawing.Color.FromArgb(0xC9, 0x6B, 0x6B);

        _menu.Items.Add(_headerItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_enableItem);
        _menu.Items.Add(_awakeItem);
        _menu.Items.Add(_darkItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_openItem);
        _menu.Items.Add(_historyItem);
        _menu.Items.Add(_settingsItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_exitItem);

        _notifyIcon.ContextMenuStrip = _menu;
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowMainWindowRequested?.Invoke();
            }
        };

        Loc.LanguageChanged += _ => RefreshLocalization();
        RefreshLocalization();
    }

    private static ToolStripMenuItem CreateItem(string text, bool isAccent, Action onClick)
    {
        var item = new ToolStripMenuItem(text)
        {
            Padding = new Padding(10, 7, 18, 7),
            ForeColor = isAccent
                ? System.Drawing.Color.FromArgb(0xD4, 0xB8, 0x86)
                : System.Drawing.Color.FromArgb(0xF2, 0xEF, 0xE9),
            Font = isAccent
                ? new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold)
                : new Font("Segoe UI", 9.5f, FontStyle.Regular)
        };
        item.Click += (_, _) => onClick();
        return item;
    }

    public void RefreshLocalization()
    {
        _enableItem.Text = Loc.T("TrayEnable");
        _awakeItem.Text = Loc.T("TrayAwake");
        _darkItem.Text = Loc.T("TrayDark");
        _openItem.Text = Loc.T("TrayOpen");
        _historyItem.Text = Loc.T("TrayHistory");
        _settingsItem.Text = Loc.T("TraySettings");
        _exitItem.Text = Loc.T("TrayExit");
        UpdateState(_lastState);
    }

    public void UpdateState(ProtectionState state)
    {
        _lastState = state;
        string stateText = state switch
        {
            ProtectionState.Protected => Loc.T("StateProtected"),
            ProtectionState.GracePeriod => Loc.T("StateArming"),
            ProtectionState.AwakeOnly => Loc.T("StateAwake"),
            ProtectionState.DisplayOff => Loc.T("StateDisplayOff"),
            _ => Loc.T("HeroStandby")
        };
        _headerItem.Text = $"LEHA GUARD • {stateText}";
        string tip = $"LEHA Guard • {stateText}";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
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
        _menu.Dispose();
    }

    private sealed class LuxuryTrayRenderer : ToolStripProfessionalRenderer
    {
        private static readonly System.Drawing.Color BgSurface = System.Drawing.Color.FromArgb(0x15, 0x18, 0x1E);
        private static readonly System.Drawing.Color BgHover = System.Drawing.Color.FromArgb(0x21, 0x26, 0x31);
        private static readonly System.Drawing.Color BorderHairline = System.Drawing.Color.FromArgb(0x2A, 0x30, 0x3C);
        private static readonly System.Drawing.Color AccentGold = System.Drawing.Color.FromArgb(0xD4, 0xB8, 0x86);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var bg = new SolidBrush(BgSurface);
            e.Graphics.FillRectangle(bg, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            using var pen = new Pen(BorderHairline, 1f);
            e.Graphics.DrawRectangle(pen, rect);
            using var goldPen = new Pen(AccentGold, 2f);
            e.Graphics.DrawLine(goldPen, 0, 0, e.AffectedBounds.Width, 0);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled) return;
            var rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            if (e.Item.Selected)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var hoverBrush = new SolidBrush(BgHover);
                e.Graphics.FillRectangle(hoverBrush, rect);
                using var barBrush = new SolidBrush(AccentGold);
                e.Graphics.FillRectangle(barBrush, new Rectangle(4, 3, 3, e.Item.Height - 6));
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(BorderHairline, 1f);
            e.Graphics.DrawLine(pen, 12, y, e.Item.Width - 12, y);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = AccentGold;
            }
            base.OnRenderItemText(e);
        }
    }
}
