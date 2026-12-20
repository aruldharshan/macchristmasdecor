using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using PixelRectangle = System.Drawing.Rectangle;

namespace ChristmasSnow.Windows;

internal sealed class OverlayManager : IDisposable
{
    private readonly List<SnowOverlayWindow> _windows = [];
    private bool _paused;

    public void Rebuild()
    {
        foreach (var window in _windows)
            window.Close();
        _windows.Clear();
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var window = new SnowOverlayWindow(screen);
            _windows.Add(window);
            if (!_paused)
                window.Show();
        }
    }

    public void SetPaused(bool paused)
    {
        _paused = paused;
        foreach (var window in _windows)
        {
            if (paused)
                window.Hide();
            else
                window.Show();
        }
    }

    public void Tick(double delta)
    {
        foreach (var window in _windows)
            window.Animate(delta);
    }

    public void Dispose()
    {
        foreach (var window in _windows)
            window.Close();
        _windows.Clear();
    }
}

internal sealed class SnowOverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x00000020;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExLayered = 0x00080000;
    private const long WsExNoActivate = 0x08000000;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private static readonly IntPtr HwndTopmost = new(-1);
    private readonly Forms.Screen _screen;
    private readonly SnowOverlayView _view;

    public SnowOverlayWindow(Forms.Screen screen)
    {
        _screen = screen;
        _view = new SnowOverlayView(screen);
        Content = _view;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        IsHitTestVisible = false;
        Width = screen.Bounds.Width;
        Height = screen.Bounds.Height;
        Left = screen.Bounds.Left;
        Top = screen.Bounds.Top;
        SourceInitialized += (_, _) => ConfigureWindow();
    }

    public void Animate(double delta) => _view.Tick(delta);

    private void ConfigureWindow()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
        SetWindowLongPtr(handle, GwlExStyle,
            new IntPtr(style | WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate));
        var bounds = _screen.Bounds;
        var scale = Math.Max(GetDpiForWindow(handle) / 96d, 0.1);
        Width = bounds.Width / scale;
        Height = bounds.Height / scale;
        SetWindowPos(handle, HwndTopmost, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
            SwpNoActivate | SwpShowWindow);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int width, int height, uint flags);
}

internal sealed class SnowOverlayView : FrameworkElement
{
    private sealed class Flake
    {
        public double X;
        public double Y;
        public double Radius;
        public double Speed;
        public double Phase;
    }

    private readonly Forms.Screen _screen;
    private readonly Random _random = new();
    private readonly List<Flake> _flakes = [];
    private readonly double[] _snowDepth = Enumerable.Repeat(3d, 100).ToArray();
    private readonly double[] _treePositions =
    [
        Between(0.04, 0.10), Between(0.16, 0.23), Between(0.39, 0.51),
        Between(0.70, 0.78), Between(0.86, 0.95)
    ];
    private List<Rect> _windowEdges = [];
    private double _elapsed;
    private double _windowCheck;
    private double _windowScaleX = 1;
    private double _windowScaleY = 1;
    private double _groundY;
    private double _lightTop;

    private static readonly Brush SnowBrush = FrozenBrush(210, 255, 255, 255);
    private static readonly Brush GreenWireBrush = FrozenBrush(230, 26, 64, 38);
    private static readonly Brush GoldBrush = FrozenBrush(255, 255, 204, 102);
    private static readonly Brush RedBrush = FrozenBrush(255, 204, 40, 55);
    private static readonly Brush TreeGreenBrush = FrozenBrush(245, 13, 97, 51);
    private static readonly Brush TreeGreenLightBrush = FrozenBrush(245, 13, 110, 56);
    private static readonly Brush TrunkBrush = FrozenBrush(255, 120, 78, 42);
    private static readonly Brush SantaRedBrush = FrozenBrush(255, 153, 33, 54);
    private static readonly Brush SantaDarkRedBrush = FrozenBrush(255, 83, 22, 38);
    private static readonly Brush CreamBrush = FrozenBrush(255, 227, 222, 201);
    private static readonly Brush CharcoalBrush = FrozenBrush(255, 31, 36, 41);
    private static readonly Brush FaceBrush = FrozenBrush(255, 173, 138, 109);
    private static readonly Brush[] LightBrushes =
    [
        FrozenBrush(255, 250, 57, 57), FrozenBrush(255, 255, 213, 62),
        FrozenBrush(255, 60, 207, 99), FrozenBrush(255, 65, 209, 224),
        FrozenBrush(255, 176, 113, 237)
    ];

    public SnowOverlayView(Forms.Screen screen)
    {
        _screen = screen;
        IsHitTestVisible = false;
    }

    public void Tick(double delta)
    {
        _windowScaleX = Math.Max(VisualTreeHelper.GetDpi(this).DpiScaleX, 0.1);
        _windowScaleY = Math.Max(VisualTreeHelper.GetDpi(this).DpiScaleY, 0.1);
        var width = Math.Max(ActualWidth, 1);
        var height = Math.Max(ActualHeight, 1);
        if (_flakes.Count == 0)
        {
            _flakes.AddRange(Enumerable.Range(0, 160).Select(_ => new Flake
            {
                X = Between(0, width),
                Y = Between(0, height),
                Radius = Between(1.2, 3.2),
                Speed = Between(18, 55),
                Phase = Between(0, Math.PI * 2)
            }));
        }
        _groundY = Math.Max(0, _screen.Bounds.Bottom - _screen.WorkingArea.Bottom) / _windowScaleY + 10;
        _lightTop = height - (_screen.WorkingArea.Top - _screen.Bounds.Top) / _windowScaleY - 8;
        delta = Math.Clamp(delta, 0, 0.1);
        _elapsed += delta;
        foreach (var flake in _flakes)
        {
            flake.Y -= flake.Speed * delta;
            flake.X += Math.Sin(_elapsed + flake.Phase) * delta * 9;
            var bin = SnowBin(flake.X, width);
            if (flake.Y <= _groundY + _snowDepth[bin])
            {
                for (var offset = -2; offset <= 2; offset++)
                {
                    var neighbor = bin + offset;
                    if (neighbor >= 0 && neighbor < _snowDepth.Length)
                        _snowDepth[neighbor] = Math.Min(75,
                            _snowDepth[neighbor] + Math.Max(0, 3 - Math.Abs(offset)));
                }
                flake.Y = height + 5;
                flake.X = Between(0, width);
            }
            if (flake.X < -5) flake.X = width + 5;
            if (flake.X > width + 5) flake.X = -5;
        }

        var cleanerX = CleanerPosition(width).X;
        for (var i = 0; i < _snowDepth.Length; i++)
        {
            var x = (double)i / (_snowDepth.Length - 1) * width;
            if (Math.Abs(x - cleanerX) < 35)
                _snowDepth[i] = Math.Max(3, _snowDepth[i] - delta * 24);
        }

        if (_elapsed - _windowCheck > 0.5)
        {
            _windowEdges = FindWindowEdges(width, height);
            _windowCheck = _elapsed;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = Math.Max(ActualWidth, 1);
        var height = Math.Max(ActualHeight, 1);
        dc.PushTransform(new ScaleTransform(1, -1, 0, height / 2));

        foreach (var flake in _flakes)
            dc.DrawEllipse(SnowBrush, null, new Point(flake.X, flake.Y), flake.Radius, flake.Radius);
        DrawGround(dc, width);
        for (var i = 0; i < _treePositions.Length; i++)
            DrawTree(dc, _treePositions[i] * width, 0.85 + i % 3 * 0.1, width);
        foreach (var edge in _windowEdges)
            DrawWindowSnow(dc, edge);
        DrawLights(dc, width);
        DrawSantaFlyby(dc, width, height);
        var cleaner = CleanerPosition(width);
        DrawCleaner(dc, cleaner.X, _groundY + _snowDepth[SnowBin(cleaner.X, width)], cleaner.Direction);
        dc.Pop();
    }

    private void DrawGround(DrawingContext dc, double width)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(0, _groundY), true, true);
            context.LineTo(new Point(0, _groundY + _snowDepth[0]), true, false);
            for (var i = 0; i < _snowDepth.Length; i++)
            {
                var x = i / (double)(_snowDepth.Length - 1) * width;
                context.LineTo(new Point(x, _groundY + _snowDepth[i]), true, false);
            }
            context.LineTo(new Point(width, _groundY), true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(FrozenBrush(178, 255, 255, 255), null, geometry);
    }

    private void DrawTree(DrawingContext dc, double x, double scale, double width)
    {
        var baseY = _groundY + _snowDepth[SnowBin(x, width)];
        dc.PushTransform(new MatrixTransform(new Matrix(scale, 0, 0, scale, x, baseY)));
        dc.DrawRectangle(TrunkBrush, null, new Rect(-4, 0, 8, 17));
        for (var tier = 0; tier < 3; tier++)
        {
            var y = 10 + tier * 17;
            var halfWidth = 30 - tier * 6;
            dc.DrawGeometry(tier == 0 ? TreeGreenBrush : TreeGreenLightBrush, null,
                Polygon(new Point(-halfWidth, y), new Point(halfWidth, y), new Point(0, y + 32)));
        }

        for (var tier = 0; tier < 3; tier++)
        {
            var y = 22 + tier * 18;
            var halfWidth = 20 - tier * 6;
            var strand = new StreamGeometry();
            using (var context = strand.Open())
            {
                context.BeginFigure(new Point(-halfWidth, y), false, false);
                context.BezierTo(new Point(halfWidth, y),
                    new Point(-halfWidth / 3, y - 4), new Point(halfWidth / 3, y - 4), true, false);
            }
            strand.Freeze();
            dc.DrawGeometry(null, new Pen(FrozenBrush(130, 255, 204, 102), 0.6), strand);
            for (var bulb = 0; bulb < 5 - tier; bulb++)
            {
                var t = bulb / (double)(4 - tier);
                var point = new Point(-halfWidth + t * 2 * halfWidth, y - 12 * t * (1 - t));
                var brightness = 0.5 + 0.5 * (0.5 + 0.5 *
                    Math.Sin(_elapsed * 1.8 - x / 100 - tier * 0.7 - bulb * 0.6));
                DrawGlow(dc, point, bulb % 3 == 0 ? RedBrush : GoldBrush, brightness, 9, 6, 4);
            }
        }

        DrawGlow(dc, new Point(0, 76), GoldBrush, 0.8 + 0.2 * Math.Sin(_elapsed * 1.4 + x / 100), 9, 6, 4);
        var starPoints = Enumerable.Range(0, 10).Select(i =>
        {
            var angle = Math.PI / 2 + i * Math.PI / 5;
            var radius = i % 2 == 0 ? 5 : 2.2;
            return new Point(Math.Cos(angle) * radius, 76 + Math.Sin(angle) * radius);
        }).ToArray();
        dc.DrawGeometry(GoldBrush, null, Polygon(starPoints));
        dc.Pop();
    }

    private void DrawLights(DrawingContext dc, double width)
    {
        var top = Math.Min(ActualHeight - 12, _lightTop);
        var loopCount = Math.Max(1, (int)Math.Round(width / 280));
        var loopWidth = width / loopCount;
        const double drop = 58;
        double CableY(double x)
        {
            var t = (x / loopWidth) % 1;
            return top - 4 * drop * t * (1 - t);
        }

        var cable = new StreamGeometry();
        using (var context = cable.Open())
        {
            context.BeginFigure(new Point(0, top), false, false);
            for (var loop = 0; loop < loopCount; loop++)
            {
                var start = loop * loopWidth;
                context.BezierTo(new Point(start + loopWidth, top),
                    new Point(start + loopWidth / 3, top - 4 * drop / 3),
                    new Point(start + 2 * loopWidth / 3, top - 4 * drop / 3), true, false);
            }
        }
        cable.Freeze();
        dc.DrawGeometry(null, new Pen(GreenWireBrush, 2), cable);

        var index = 0;
        for (var x = 14d; x < width; x += 28, index++)
        {
            var anchorY = CableY(x);
            var y = anchorY - 11;
            var brightness = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(_elapsed * 2 - index * 0.55));
            var color = LightBrushes[index % LightBrushes.Length];
            dc.DrawLine(new Pen(GreenWireBrush, 2), new Point(x, y + 4), new Point(x, anchorY));
            dc.DrawRoundedRectangle(GreenWireBrush, null, new Rect(x - 3, y + 2, 6, 5), 1, 1);
            DrawGlow(dc, new Point(x, y), color, brightness, 15, 10, 7);
            dc.PushOpacity(brightness);
            dc.DrawEllipse(color, null, new Point(x, y), 4, 6);
            dc.Pop();
            dc.PushOpacity(0.65 * brightness);
            dc.DrawEllipse(Brushes.White, null, new Point(x - 1, y + 2), 1, 1.5);
            dc.Pop();
        }
    }

    private void DrawSantaFlyby(DrawingContext dc, double width, double height)
    {
        var phase = _elapsed % 75 - 5;
        if (phase < 0 || phase >= 24)
            return;

        var desktop = Forms.Screen.AllScreens.Select(screen => screen.Bounds)
            .Aggregate(PixelRectangle.Union);
        var x = (desktop.Left - 650 + (desktop.Width + 1300) * phase / 24 - _screen.Bounds.Left) / _windowScaleX;
        var globalY = desktop.Top + 205 + 8 * Math.Sin(phase * 1.5);
        var y = height - (globalY - _screen.Bounds.Top) / _windowScaleY;
        dc.PushTransform(new MatrixTransform(new Matrix(0.8, 0, 0, 0.8, x, y)));

        for (var i = 0; i < 20; i++)
        {
            var sparkleY = 12 + 9 * Math.Sin(i * 2.4 + phase * 0.8);
            var opacity = (1 - i / 20d) * (0.25 + 0.2 * Math.Sin(phase * 2 + i));
            dc.PushOpacity(Math.Max(0.05, opacity));
            dc.DrawEllipse(CreamBrush, null, new Point(-28 - i * 9, sparkleY), i % 5 == 0 ? 2 : 1, i % 5 == 0 ? 2 : 1);
            dc.Pop();
        }

        var reins = new StreamGeometry();
        using (var context = reins.Open())
        {
            context.BeginFigure(new Point(103, 82), false, false);
            context.BezierTo(new Point(414, 93), new Point(215, 45), new Point(320, 66), true, false);
        }
        reins.Freeze();
        dc.DrawGeometry(null, new Pen(GoldBrush, 1), reins);
        for (var i = 0; i < 2; i++)
        {
            var dx = 199 + i * 122;
            var dy = 18 + i * 13 + 2 * Math.Sin(phase * 4 + i);
            dc.PushTransform(new TranslateTransform(dx, dy));
            dc.DrawEllipse(CharcoalBrush, null, new Point(42, 55), 30, 12);
            dc.DrawGeometry(CharcoalBrush, null,
                Polygon(new Point(58, 60), new Point(72, 90), new Point(65, 104),
                    new Point(80, 95), new Point(96, 87), new Point(99, 82),
                    new Point(83, 80), new Point(58, 45)));
            for (var leg = 0; leg < 4; leg++)
            {
                var lx = 9 + leg % 2 * 45;
                var stride = 11 * Math.Sin(phase * 4.5 + leg * 1.8);
                DrawSegment(dc, new Point(lx, 49), new Point(lx + stride - 7, 23), CharcoalBrush, 3);
                DrawSegment(dc, new Point(lx + stride - 7, 23),
                    new Point(lx + stride + (leg % 2 == 0 ? -23 : 21), 13), CharcoalBrush, 3);
            }
            DrawSegment(dc, new Point(77, 95), new Point(69, 132), GoldBrush, 1.2);
            DrawSegment(dc, new Point(69, 118), new Point(47, 130), GoldBrush, 1.1);
            dc.Pop();
        }

        dc.DrawEllipse(CharcoalBrush, null, new Point(12, 59), 29, 34);
        dc.DrawGeometry(SantaRedBrush, null, Polygon(new Point(18, 37), new Point(45, 108),
            new Point(70, 96), new Point(85, 84), new Point(104, 81), new Point(104, 75),
            new Point(79, 76), new Point(65, 86), new Point(93, 37)));
        dc.DrawEllipse(FaceBrush, null, new Point(55, 119), 13, 13);
        dc.DrawGeometry(CreamBrush, null, Polygon(new Point(45, 124), new Point(70, 113),
            new Point(63, 96), new Point(44, 88), new Point(33, 100)));
        dc.DrawGeometry(SantaRedBrush, null, Polygon(new Point(39, 136), new Point(14, 150),
            new Point(68, 138), new Point(63, 127)));
        dc.DrawLine(new Pen(CreamBrush, 4), new Point(39, 136), new Point(67, 138));
        dc.DrawEllipse(CreamBrush, null, new Point(13, 150), 3, 3);

        var sleigh = new StreamGeometry();
        using (var context = sleigh.Open())
        {
            context.BeginFigure(new Point(-31, 58), true, true);
            context.BezierTo(new Point(93, 19), new Point(-12, 13), new Point(40, 8), true, false);
            context.BezierTo(new Point(133, 62), new Point(126, 22), new Point(140, 44), true, false);
            context.BezierTo(new Point(98, 40), new Point(112, 46), new Point(116, 34), true, false);
            context.LineTo(new Point(5, 40), true, false);
            context.LineTo(new Point(-17, 63), true, false);
        }
        sleigh.Freeze();
        dc.DrawGeometry(SantaDarkRedBrush, new Pen(GoldBrush, 1.5), sleigh);
        DrawSegment(dc, new Point(-30, 10), new Point(120, 7), GoldBrush, 2);
        dc.Pop();
    }

    private void DrawCleaner(DrawingContext dc, double x, double y, double direction)
    {
        dc.DrawRoundedRectangle(RedBrush, null, new Rect(x - 6, y + 7, 12, 13), 4, 4);
        dc.DrawEllipse(FaceBrush, null, new Point(x, y + 24), 5, 5);
        dc.DrawGeometry(SantaRedBrush, null,
            Polygon(new Point(x - 6, y + 26), new Point(x + 5, y + 26), new Point(x - 2, y + 35)));
        dc.DrawEllipse(Brushes.White, null, new Point(x - 2, y + 35), 2, 2);
        DrawSegment(dc, new Point(x - 3, y + 8), new Point(x - 4, y + 1), CharcoalBrush, 2);
        DrawSegment(dc, new Point(x + 3, y + 8), new Point(x + 5, y + 1), CharcoalBrush, 2);
        DrawSegment(dc, new Point(x + direction * 4, y + 16),
            new Point(x + direction * 17, y + 1), CharcoalBrush, 2);
        dc.DrawRoundedRectangle(TrunkBrush, null,
            new Rect(x + direction * 17 - 4, y, 8, 3), 1, 1);
    }

    private void DrawWindowSnow(DrawingContext dc, Rect edge)
    {
        var left = edge.Left + 18;
        var right = edge.Right - 18;
        if (right <= left)
            return;
        var snow = new StreamGeometry();
        using (var context = snow.Open())
        {
            context.BeginFigure(new Point(left, edge.Bottom), true, true);
            context.LineTo(new Point(left, edge.Bottom - 4), true, false);
            for (var x = left; x <= right; x += 5)
                context.LineTo(new Point(x, edge.Bottom - 4 - 2 * Math.Sin(x / 19)), true, false);
            context.LineTo(new Point(right, edge.Bottom), true, false);
        }
        snow.Freeze();
        dc.DrawGeometry(FrozenBrush(230, 255, 255, 255), null, snow);
    }

    private List<Rect> FindWindowEdges(double width, double height)
    {
        var edges = new List<Rect>();
        var occluders = new List<PixelRectangle>();
        var screenBounds = _screen.Bounds;
        var callback = new EnumWindowsCallback((handle, _) =>
        {
            GetWindowThreadProcessId(handle, out var processId);
            var style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
            if (!IsWindowVisible(handle) || IsIconic(handle) ||
                processId == (uint)Environment.ProcessId || (style & WsExToolWindow) != 0 ||
                !GetWindowRect(handle, out var nativeRect))
                return true;

            var rect = PixelRectangle.FromLTRB(nativeRect.Left, nativeRect.Top, nativeRect.Right, nativeRect.Bottom);
            if (rect.Width <= 250 || rect.Height <= 150 ||
                !rect.IntersectsWith(screenBounds))
                return true;

            var topY = (rect.Top - screenBounds.Top) / _windowScaleY;
            var left = Math.Max(rect.Left, screenBounds.Left);
            var right = Math.Min(rect.Right, screenBounds.Right);
            if (topY > 24 && topY <= height)
            {
                var segments = new List<(int Left, int Right)> { (left, right) };
                foreach (var cover in occluders)
                {
                    if (cover.Top > rect.Top || cover.Bottom <= rect.Top)
                        continue;
                    var visibleSegments = new List<(int Left, int Right)>();
                    foreach (var segment in segments)
                    {
                        if (cover.Right <= segment.Left || cover.Left >= segment.Right)
                        {
                            visibleSegments.Add(segment);
                            continue;
                        }
                        if (cover.Left > segment.Left)
                            visibleSegments.Add((segment.Left, Math.Min(cover.Left, segment.Right)));
                        if (cover.Right < segment.Right)
                            visibleSegments.Add((Math.Max(cover.Right, segment.Left), segment.Right));
                    }
                    segments = visibleSegments;
                }

                foreach (var segment in segments.Where(segment => segment.Right - segment.Left > 45))
                {
                    var x = (segment.Left - screenBounds.Left) / _windowScaleX;
                    var y = Math.Min(height - 8, ActualHeight - topY);
                    edges.Add(new Rect(x, y, (segment.Right - segment.Left) / _windowScaleX, 0));
                }
            }
            occluders.Add(rect);
            return true;
        });
        EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return edges;
    }

    private (double X, double Direction) CleanerPosition(double width)
    {
        const double left = 35;
        var right = Math.Max(left, width - 35);
        var journey = _elapsed / Math.Max((right - left) / 45, 1) % 2;
        var fraction = journey <= 1 ? journey : 2 - journey;
        return (left + fraction * (right - left), journey <= 1 ? 1 : -1);
    }

    private static int SnowBin(double x, double width)
    {
        var fraction = Math.Clamp(x / Math.Max(width, 1), 0, 1);
        return Math.Min((int)(fraction * 100), 99);
    }

    private static void DrawGlow(DrawingContext dc, Point point, Brush color, double brightness, params double[] radii)
    {
        foreach (var radius in radii)
        {
            dc.PushOpacity(0.08 * brightness);
            dc.DrawEllipse(color, null, point, radius, radius);
            dc.Pop();
        }
        dc.PushOpacity(brightness);
        dc.DrawEllipse(color, null, point, 1.5, 1.5);
        dc.Pop();
    }

    private static void DrawSegment(DrawingContext dc, Point start, Point end, Brush brush, double width)
    {
        dc.DrawLine(new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            start, end);
    }

    private static StreamGeometry Polygon(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], true, true);
            foreach (var point in points.Skip(1))
                context.LineTo(point, true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private static Brush FrozenBrush(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(MediaColor.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static double Between(double min, double max) => min + Random.Shared.NextDouble() * (max - min);

    private delegate bool EnumWindowsCallback(IntPtr handle, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080;

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
