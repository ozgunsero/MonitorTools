using System.Windows;
using Forms = System.Windows.Forms;

namespace MonitorTools.Services;

/// <summary>Bildirim alanı simgesi (WinForms NotifyIcon). Tıklama → hızlı panel, çift tıklama → ana pencere.</summary>
public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public TrayService()
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/MonitorTools;component/Assets/app.ico"))?.Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = stream is null ? System.Drawing.SystemIcons.Application : new System.Drawing.Icon(stream),
            Text = "Monitor Tools",
            Visible = true,
        };

        _icon.MouseUp += (_, e) =>
        {
            if (e.Button is Forms.MouseButtons.Left or Forms.MouseButtons.Right)
                FlyoutRequested?.Invoke();
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                OpenRequested?.Invoke();
        };
    }

    public event Action? FlyoutRequested;
    public event Action? OpenRequested;

    /// <summary>Kısa bilgi balonu (ör. "Tepside çalışmaya devam ediyor").</summary>
    public void Notify(string title, string text) =>
        _icon.ShowBalloonTip(3000, title, text, Forms.ToolTipIcon.None);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
