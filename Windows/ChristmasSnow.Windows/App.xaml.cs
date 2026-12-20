using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Application = System.Windows.Application;
using CompositionTarget = System.Windows.Media.CompositionTarget;
using Forms = System.Windows.Forms;
using RenderingEventArgs = System.Windows.Media.RenderingEventArgs;

namespace ChristmasSnow.Windows;

public partial class App : Application
{
    private OverlayManager? _overlays;
    private Forms.NotifyIcon? _trayIcon;
    private Icon? _icon;
    private Forms.ToolStripMenuItem? _pauseItem;
    private TimeSpan? _lastRenderingTime;
    private bool _paused;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _overlays = new OverlayManager();
        _overlays.Rebuild();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(new Forms.ToolStripMenuItem("Christmas Snow") { Enabled = false });
        menu.Items.Add(new Forms.ToolStripSeparator());
        _pauseItem = new Forms.ToolStripMenuItem("Pause Snow");
        _pauseItem.Click += (_, _) => TogglePause();
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new Forms.ToolStripMenuItem("Quit Christmas Snow", null, (_, _) => Shutdown()));

        _icon = CreateTrayIcon();
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "Christmas Snow",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => TogglePause();

        _lastRenderingTime = null;
        CompositionTarget.Rendering += Animate;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
        CompositionTarget.Rendering -= Animate;
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _icon?.Dispose();
        _overlays?.Dispose();
        base.OnExit(e);
    }

    private void DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() => _overlays?.Rebuild()));
    }

    private void TogglePause()
    {
        _paused = !_paused;
        if (_pauseItem is not null)
            _pauseItem.Text = _paused ? "Resume Snow" : "Pause Snow";
        _overlays?.SetPaused(_paused);
        _lastRenderingTime = null;
    }

    private void Animate(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs renderingArgs)
            return;
        var now = renderingArgs.RenderingTime;
        if (_lastRenderingTime is not { } lastRenderingTime)
        {
            _lastRenderingTime = now;
            return;
        }

        var elapsed = now - lastRenderingTime;
        _lastRenderingTime = now;
        if (!_paused)
            _overlays?.Tick(elapsed.TotalSeconds);
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var pen = new Pen(Color.White, 2.5f))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            graphics.DrawLine(pen, 16, 3, 16, 29);
            graphics.DrawLine(pen, 4.7f, 9.5f, 27.3f, 22.5f);
            graphics.DrawLine(pen, 4.7f, 22.5f, 27.3f, 9.5f);
            foreach (var angle in new[] { 0, 60, 120 })
            {
                var radians = angle * Math.PI / 180;
                var x = (float)Math.Cos(radians);
                var y = (float)Math.Sin(radians);
                foreach (var direction in new[] { -1, 1 })
                {
                    var endX = 16f + direction * 7 * x;
                    var endY = 16f + direction * 7 * y;
                    graphics.DrawLine(pen, endX, endY,
                        endX - direction * 4 * (x - y), endY - direction * 4 * (x + y));
                }
            }
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var borrowedIcon = Icon.FromHandle(handle);
            return (Icon)borrowedIcon.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
