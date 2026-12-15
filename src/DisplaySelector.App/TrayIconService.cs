using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DisplaySelector.App;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Icon _icon;
    private readonly Stream? _iconStream;
    private bool _disposed;

    public TrayIconService(Action open, Action refresh, Action settings, Action exit)
    {
        (_icon, _iconStream) = LoadIcon();

        _menu = new ContextMenuStrip();
        _menu.Items.Add("Open", null, (_, _) => open());
        _menu.Items.Add("Refresh", null, (_, _) => refresh());
        _menu.Items.Add("Settings", null, (_, _) => settings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => exit());

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "Display Selector",
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                open();
            }
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
        _iconStream?.Dispose();
    }

    private static (Icon Icon, Stream? Stream) LoadIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            if (resource?.Stream is { } stream)
            {
                return (new Icon(stream, SystemInformation.SmallIconSize), stream);
            }
        }
        catch (IOException)
        {
            // Fall back to the stock icon below.
        }
        catch (ArgumentException)
        {
            // Same as above.
        }

        return (SystemIcons.Application, null);
    }
}
