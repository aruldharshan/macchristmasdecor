using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    private bool _windowScanInProgress;
    private double _windowScaleX = 1;
    private double _windowScaleY = 1;
    private double _groundY;
    private double _lightTop;
    private DrawingGroup? _lightWiringArtwork;
    private Point[] _lightBulbPositions = [];
    private double _lightCacheWidth = double.NaN;
    private double _lightCacheTop = double.NaN;

    private static readonly Brush SnowBrush = FrozenBrush(210, 255, 255, 255);
    private static readonly Brush GreenWireBrush = FrozenBrush(230, 26, 64, 38);
    private static readonly Pen LightWirePen = FrozenPen(GreenWireBrush, 2);
    private static readonly Brush GoldBrush = FrozenBrush(255, 255, 204, 102);
    private static readonly Brush RedBrush = FrozenBrush(255, 204, 40, 55);
    private static readonly Brush TreeGreenBrush = FrozenBrush(245, 13, 97, 51);
    private static readonly Brush TreeGreenLightBrush = FrozenBrush(245, 13, 110, 56);
    private static readonly Pen TreeStrandPen = FrozenPen(FrozenBrush(130, 255, 204, 102), 0.6);
    private static readonly StreamGeometry TreeStarGeometry = CreateTreeStarGeometry();
    private static readonly DrawingGroup TreeStructureArtwork = CreateTreeStructureArtwork();
    private static readonly Brush TrunkBrush = FrozenBrush(255, 120, 78, 42);
    private static readonly Brush SantaRedBrush = FrozenBrush(255, 87, 19, 33);
    private static readonly Brush SantaDarkRedBrush = FrozenBrush(255, 36, 11, 20);
    private static readonly Brush CreamBrush = FrozenBrush(255, 227, 222, 201);
    private static readonly Brush CharcoalBrush = FrozenBrush(255, 31, 36, 41);
    private static readonly Brush FaceBrush = FrozenBrush(255, 173, 138, 109);
    private static readonly Brush SantaGoldBrush = FrozenBrush(255, 201, 168, 110);
    private static readonly Brush SantaOutlineBrush = FrozenBrush(140, 201, 168, 110);
    private static readonly Brush[] LightBrushes =
    [
        FrozenBrush(255, 250, 57, 57), FrozenBrush(255, 255, 213, 62),
        FrozenBrush(255, 60, 207, 99), FrozenBrush(255, 65, 209, 224),
        FrozenBrush(255, 176, 113, 237)
    ];
    private static readonly BitmapSource[] LightBulbSprites = LightBrushes.Select(CreateLightBulbSprite).ToArray();
    private static readonly BitmapSource RedGlowSprite = CreateGlowSprite(RedBrush, 9);
    private static readonly BitmapSource GoldGlowSprite = CreateGlowSprite(GoldBrush, 9);
    private static readonly Pen SantaReinsPen = FrozenPen(SantaGoldBrush, 0.9);
    private static readonly StreamGeometry SantaReinsGeometry = CreatePath(new Point(103, 82), false, false,
        context => context.BezierTo(new Point(414, 93), new Point(215, 45), new Point(320, 66), true, false));
    private static readonly Pen SantaFlourishPen = FrozenPen(SantaGoldBrush, 0.9);
    private static readonly StreamGeometry SantaFlourishGeometry = CreatePath(new Point(17, 29), false, false,
        context => context.BezierTo(new Point(91, 29), new Point(52, 14), new Point(63, 43), true, false));
    private static readonly Pen SantaAccentPen = FrozenPen(SantaGoldBrush, 2);
    private static readonly StreamGeometry SantaLeftAccentGeometry = CreatePath(new Point(9, 20), false, false,
        context => context.LineTo(new Point(5, 6), true, false));
    private static readonly StreamGeometry SantaRightAccentGeometry = CreatePath(new Point(99, 24), false, false,
        context => context.LineTo(new Point(104, 6), true, false));
    private static readonly Pen SantaRunnerPen = FrozenPen(SantaGoldBrush, 2);
    private static readonly StreamGeometry SantaRunnerGeometry = CreatePath(new Point(-30, 10), false, false,
        context =>
        {
            context.BezierTo(new Point(120, 7), new Point(-8, -1), new Point(95, 1), true, false);
            context.BezierTo(new Point(142, 27), new Point(140, 12), new Point(151, 25), true, false);
        });
    private static readonly DrawingGroup ReindeerArtwork = CreateReindeerArtwork();
    private static readonly DrawingGroup[] ReindeerPoses = CreateReindeerPoses();
    private static readonly DrawingGroup SantaArtwork = CreateSantaArtwork();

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
            _flakes.AddRange(Enumerable.Range(0, 100).Select(_ =>
            {
                var radius = Between(1.2, 3.2);
                return new Flake
                {
                    X = Between(0, width),
                    Y = Between(0, height),
                    Radius = radius,
                    Speed = 14 + radius * 10 + Between(0, 8),
                    Phase = Between(0, Math.PI * 2)
                };
            }));
        }
        _groundY = Math.Max(0, _screen.Bounds.Bottom - _screen.WorkingArea.Bottom) / _windowScaleY + 10;
        _lightTop = height - (_screen.WorkingArea.Top - _screen.Bounds.Top) / _windowScaleY - 8;
        _elapsed += delta;
        foreach (var flake in _flakes)
        {
            flake.Y -= flake.Speed * delta;
            flake.X += (Math.Sin(_elapsed * 0.55 + flake.Phase) * 10
                + Math.Sin(_elapsed * 0.18 + flake.Phase * 0.35) * 4) * delta;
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

        if (_elapsed - _windowCheck > 1.0 && !_windowScanInProgress)
        {
            _windowCheck = _elapsed;
            _windowScanInProgress = true;
            _ = UpdateWindowEdgesAsync(width, height, ActualHeight, _windowScaleX, _windowScaleY);
        }
        InvalidateVisual();
    }

    private async Task UpdateWindowEdgesAsync(double width, double height, double actualHeight,
        double scaleX, double scaleY)
    {
        try
        {
            _windowEdges = await Task.Run(() =>
                FindWindowEdges(width, height, actualHeight, scaleX, scaleY));
            InvalidateVisual();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.WriteLine(exception);
        }
        finally
        {
            _windowScanInProgress = false;
            _windowCheck = _elapsed;
        }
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
        dc.DrawDrawing(TreeStructureArtwork);
        for (var tier = 0; tier < 3; tier++)
        {
            var y = 22 + tier * 18;
            var halfWidth = 20 - tier * 6;
            for (var bulb = 0; bulb < 5 - tier; bulb++)
            {
                var t = bulb / (double)(4 - tier);
                var point = new Point(-halfWidth + t * 2 * halfWidth, y - 12 * t * (1 - t));
                var brightness = 0.5 + 0.5 * (0.5 + 0.5 *
                    Math.Sin(_elapsed * 1.8 - x / 100 - tier * 0.7 - bulb * 0.6));
                DrawTreeGlow(dc, point, bulb % 3 == 0 ? RedBrush : GoldBrush, brightness);
            }
        }

        DrawTreeGlow(dc, new Point(0, 76), GoldBrush, 0.8 + 0.2 * Math.Sin(_elapsed * 1.4 + x / 100));
        dc.DrawGeometry(GoldBrush, null, TreeStarGeometry);
        dc.Pop();
    }

    private static DrawingGroup CreateTreeStructureArtwork()
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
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
                var strand = CreatePath(new Point(-halfWidth, y), false, false, context =>
                    context.BezierTo(new Point(halfWidth, y),
                        new Point(-halfWidth / 3, y - 4), new Point(halfWidth / 3, y - 4), true, false));
                dc.DrawGeometry(null, TreeStrandPen, strand);
            }
        }

        drawing.Freeze();
        return drawing;
    }

    private static StreamGeometry CreateTreeStarGeometry()
    {
        var starPoints = Enumerable.Range(0, 10).Select(i =>
        {
            var angle = Math.PI / 2 + i * Math.PI / 5;
            var radius = i % 2 == 0 ? 5 : 2.2;
            return new Point(Math.Cos(angle) * radius, 76 + Math.Sin(angle) * radius);
        }).ToArray();
        return Polygon(starPoints);
    }

    private void DrawLights(DrawingContext dc, double width)
    {
        var top = Math.Min(ActualHeight - 12, _lightTop);
        EnsureLightWiring(width, top);
        dc.DrawDrawing(_lightWiringArtwork!);

        for (var index = 0; index < _lightBulbPositions.Length; index++)
        {
            var point = _lightBulbPositions[index];
            var brightness = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(_elapsed * 2 - index * 0.55));
            dc.PushOpacity(brightness);
            dc.DrawImage(LightBulbSprites[index % LightBulbSprites.Length],
                new Rect(point.X - 18, point.Y - 18, 36, 36));
            dc.Pop();
        }
    }

    private void EnsureLightWiring(double width, double top)
    {
        if (_lightWiringArtwork is not null && _lightCacheWidth == width && _lightCacheTop == top)
            return;

        var loopCount = Math.Max(1, (int)Math.Round(width / 280));
        var loopWidth = width / loopCount;
        const double drop = 58;
        double CableY(double x)
        {
            var t = (x / loopWidth) % 1;
            return top - 4 * drop * t * (1 - t);
        }

        var artwork = new DrawingGroup();
        var bulbPositions = new List<Point>();
        using (var dc = artwork.Open())
        {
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
            dc.DrawGeometry(null, LightWirePen, cable);

            for (var x = 14d; x < width; x += 28)
            {
                var anchorY = CableY(x);
                var y = anchorY - 11;
                dc.DrawLine(LightWirePen, new Point(x, y + 4), new Point(x, anchorY));
                dc.DrawRoundedRectangle(GreenWireBrush, null, new Rect(x - 3, y + 2, 6, 5), 1, 1);
                bulbPositions.Add(new Point(x, y));
            }
        }

        artwork.Freeze();
        _lightWiringArtwork = artwork;
        _lightBulbPositions = bulbPositions.ToArray();
        _lightCacheWidth = width;
        _lightCacheTop = top;
    }

    private void DrawSantaFlyby(DrawingContext dc, double width, double height)
    {
        var phase = _elapsed % 75 - 5;
        if (phase < 0 || phase >= 21)
            return;

        var desktop = Forms.Screen.AllScreens.Select(screen => screen.Bounds)
            .Aggregate(PixelRectangle.Union);
        var x = (desktop.Left - 650 + (desktop.Width + 1300) * phase / 21 - _screen.Bounds.Left) / _windowScaleX;
        if (x < -420 || x > width + 280)
            return;

        var globalY = desktop.Top + 320 + 8 * Math.Sin(phase * 1.5);
        var y = height - (globalY - _screen.Bounds.Top) / _windowScaleY;
        dc.PushTransform(new MatrixTransform(new Matrix(0.8, 0, 0, 0.8, x, y)));

        for (var i = 0; i < 28; i++)
        {
            var sparkleY = 12 + 9 * Math.Sin(i * 2.4 + phase * 0.8);
            var opacity = (1 - i / 28d) * (0.25 + 0.2 * Math.Sin(phase * 2 + i));
            dc.PushOpacity(opacity);
            dc.DrawEllipse(CreamBrush, null, new Point(-28 - i * 9, sparkleY), i % 5 == 0 ? 2 : 1, i % 5 == 0 ? 2 : 1);
            dc.Pop();
        }

        dc.DrawGeometry(null, SantaReinsPen, SantaReinsGeometry);
        var poseIndex = (int)(phase * 4.5 / (2 * Math.PI) * ReindeerPoses.Length) % ReindeerPoses.Length;
        for (var i = 0; i < 2; i++)
        {
            var dx = 199 + i * 122;
            var dy = 18 + i * 13 + 2 * Math.Sin(phase * 4 + i);
            dc.PushTransform(new TranslateTransform(dx, dy));
            dc.DrawDrawing(ReindeerPoses[poseIndex]);
            dc.Pop();
        }

        dc.DrawDrawing(SantaArtwork);
        dc.DrawGeometry(null, SantaFlourishPen, SantaFlourishGeometry);
        dc.DrawGeometry(null, SantaAccentPen, SantaLeftAccentGeometry);
        dc.DrawGeometry(null, SantaAccentPen, SantaRightAccentGeometry);
        dc.DrawGeometry(null, SantaRunnerPen, SantaRunnerGeometry);
        dc.Pop();
    }

    private static StreamGeometry CreatePath(Point start, bool filled, bool closed,
        Action<StreamGeometryContext> addSegments)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, filled, closed);
            addSegments(context);
        }
        geometry.Freeze();
        return geometry;
    }

    private static void DrawFilledPath(DrawingContext dc, StreamGeometry geometry, Brush fill)
    {
        dc.DrawGeometry(fill, new Pen(SantaOutlineBrush, 0.7), geometry);
    }

    private static void DrawStroke(DrawingContext dc, Point[] points, Brush brush, double width)
    {
        var geometry = CreatePath(points[0], false, false, context =>
        {
            foreach (var point in points.Skip(1))
                context.LineTo(point, true, false);
        });
        dc.DrawGeometry(null, RoundedPen(brush, width), geometry);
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

    private static DrawingGroup CreateReindeerArtwork()
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            var deer = CreatePath(new Point(0, 53), true, true, context =>
            {
                context.BezierTo(new Point(52, 62), new Point(-6, 73), new Point(35, 65), true, false);
                context.BezierTo(new Point(72, 91), new Point(65, 68), new Point(61, 88), true, false);
                context.LineTo(new Point(65, 105), true, false);
                context.LineTo(new Point(80, 96), true, false);
                context.LineTo(new Point(96, 88), true, false);
                context.LineTo(new Point(99, 83), true, false);
                context.LineTo(new Point(83, 81), true, false);
                context.BezierTo(new Point(59, 45), new Point(75, 77), new Point(78, 52), true, false);
                context.BezierTo(new Point(0, 53), new Point(35, 42), new Point(13, 37), true, false);
            });
            DrawFilledPath(dc, deer, CharcoalBrush);
            DrawStroke(dc, [new Point(1, 57), new Point(-11, 65)], CharcoalBrush, 3);
            for (var side = 0; side < 2; side++)
            {
                var antlerX = 72 + side * 7;
                DrawStroke(dc, [new Point(antlerX, 94), new Point(antlerX - 8, 112), new Point(antlerX - 5, 132)], SantaGoldBrush, 1.4);
                DrawStroke(dc, [new Point(antlerX - 8, 110), new Point(antlerX - 22, 118), new Point(antlerX - 27, 130)], SantaGoldBrush, 1.1);
                DrawStroke(dc, [new Point(antlerX - 7, 120), new Point(antlerX + 3, 129)], SantaGoldBrush, 1.1);
            }
            DrawStroke(dc, [new Point(63, 67), new Point(77, 74)], SantaGoldBrush, 1.5);
            dc.DrawEllipse(CreamBrush, null, new Point(83.75, 89.75), 0.75, 0.75);
        }
        drawing.Freeze();
        return drawing;
    }

    private static DrawingGroup[] CreateReindeerPoses()
    {
        const int poseCount = 48;
        return Enumerable.Range(0, poseCount).Select(poseIndex =>
        {
            var gaitPhase = poseIndex * 2 * Math.PI / poseCount;
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                for (var leg = 0; leg < 4; leg++)
                {
                    var lx = 9 + leg % 2 * 45;
                    var stride = 11 * Math.Sin(gaitPhase + leg * 1.8);
                    var limb = CreatePath(new Point(lx, 49), false, false, context =>
                    {
                        context.BezierTo(new Point(lx + stride - 7, 23),
                            new Point(lx + stride, 39), new Point(lx + stride - 10, 30), true, false);
                        context.LineTo(new Point(lx + stride + (leg % 2 == 0 ? -23 : 21), 13), true, false);
                    });
                    dc.DrawGeometry(null, RoundedPen(leg < 2 ? SantaOutlineBrush : CharcoalBrush, leg < 2 ? 2 : 3), limb);
                }
                dc.DrawDrawing(ReindeerArtwork);
            }
            drawing.Freeze();
            return drawing;
        }).ToArray();
    }

    private static DrawingGroup CreateSantaArtwork()
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawEllipse(CharcoalBrush, null, new Point(12.5, 60), 27.5, 33);
            var coat = CreatePath(new Point(18, 37), true, true, context =>
            {
                context.BezierTo(new Point(45, 108), new Point(29, 67), new Point(24, 99), true, false);
                context.BezierTo(new Point(70, 96), new Point(52, 118), new Point(67, 110), true, false);
                context.LineTo(new Point(85, 84), true, false);
                context.LineTo(new Point(104, 81), true, false);
                context.LineTo(new Point(104, 75), true, false);
                context.LineTo(new Point(79, 76), true, false);
                context.LineTo(new Point(65, 86), true, false);
                context.BezierTo(new Point(93, 37), new Point(66, 56), new Point(88, 57), true, false);
            });
            DrawFilledPath(dc, coat, SantaRedBrush);
            DrawStroke(dc, [new Point(46, 99), new Point(41, 75), new Point(36, 46)], SantaOutlineBrush, 1);
            DrawStroke(dc, [new Point(100, 78), new Point(108, 78)], CharcoalBrush, 5);

            var profile = CreatePath(new Point(44, 126), true, true, context =>
            {
                context.BezierTo(new Point(65, 132), new Point(48, 145), new Point(65, 145), true, false);
                context.LineTo(new Point(65, 124), true, false);
                context.LineTo(new Point(73, 119), true, false);
                context.LineTo(new Point(66, 116), true, false);
                context.LineTo(new Point(64, 108), true, false);
                context.LineTo(new Point(45, 106), true, false);
            });
            DrawFilledPath(dc, profile, FaceBrush);
            var beard = CreatePath(new Point(45, 124), true, true, context =>
            {
                context.BezierTo(new Point(70, 113), new Point(47, 113), new Point(57, 114), true, false);
                context.BezierTo(new Point(33, 86), new Point(68, 97), new Point(44, 88), true, false);
                context.BezierTo(new Point(45, 124), new Point(40, 99), new Point(35, 114), true, false);
            });
            DrawFilledPath(dc, beard, CreamBrush);
            DrawStroke(dc, [new Point(62, 126), new Point(65, 126)], CharcoalBrush, 1);

            var hat = CreatePath(new Point(39, 136), true, true, context =>
            {
                context.BezierTo(new Point(14, 150), new Point(40, 163), new Point(20, 163), true, false);
                context.BezierTo(new Point(68, 138), new Point(41, 175), new Point(66, 162), true, false);
            });
            DrawFilledPath(dc, hat, SantaRedBrush);
            DrawStroke(dc, [new Point(39, 136), new Point(67, 138)], CreamBrush, 4);
            dc.DrawEllipse(CreamBrush, null, new Point(13, 150), 3, 3);

            var sleigh = CreatePath(new Point(-31, 58), true, true, context =>
            {
                context.BezierTo(new Point(93, 19), new Point(-12, 13), new Point(40, 8), true, false);
                context.BezierTo(new Point(133, 62), new Point(126, 22), new Point(140, 44), true, false);
                context.BezierTo(new Point(98, 40), new Point(112, 46), new Point(116, 34), true, false);
                context.LineTo(new Point(5, 40), true, false);
                context.LineTo(new Point(-17, 63), true, false);
            });
            DrawFilledPath(dc, sleigh, SantaDarkRedBrush);
        }
        drawing.Freeze();
        return drawing;
    }

    private List<Rect> FindWindowEdges(double width, double height, double actualHeight,
        double scaleX, double scaleY)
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
            if (rect.Width <= 250 || rect.Height <= 150 || !rect.IntersectsWith(screenBounds))
                return true;

            var topY = (rect.Top - screenBounds.Top) / scaleY;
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
                    var x = (segment.Left - screenBounds.Left) / scaleX;
                    var y = Math.Min(height - 8, actualHeight - topY);
                    edges.Add(new Rect(x, y, (segment.Right - segment.Left) / scaleX, 0));
                }
            }
            occluders.Add(rect);
            return true;
        });
        EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return edges;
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

    private static void DrawTreeGlow(DrawingContext dc, Point point, Brush color, double brightness)
    {
        var sprite = ReferenceEquals(color, RedBrush) ? RedGlowSprite : GoldGlowSprite;
        dc.PushOpacity(brightness);
        dc.DrawImage(sprite, new Rect(point.X - 10, point.Y - 10, 20, 20));
        dc.Pop();
    }

    private static BitmapSource CreateLightBulbSprite(Brush color)
    {
        const int size = 36;
        var center = new Point(size / 2, size / 2);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushOpacity(0.1);
            dc.DrawEllipse(color, null, center, 15, 15);
            dc.Pop();
            dc.DrawEllipse(color, null, center, 4, 6);
            dc.PushOpacity(0.65);
            dc.DrawEllipse(Brushes.White, null, new Point(center.X - 1, center.Y + 2), 1, 1.5);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource CreateGlowSprite(Brush color, double radius)
    {
        var size = (int)Math.Ceiling(radius * 2 + 2);
        var center = new Point(size / 2, size / 2);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushOpacity(0.1);
            dc.DrawEllipse(color, null, center, radius, radius);
            dc.Pop();
            dc.DrawEllipse(color, null, center, 1.5, 1.5);
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void DrawSegment(DrawingContext dc, Point start, Point end, Brush brush, double width)
    {
        dc.DrawLine(new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            start, end);
    }

    private static Pen RoundedPen(Brush brush, double width) => new(brush, width)
    {
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round
    };

    private static Pen FrozenPen(Brush brush, double width)
    {
        var pen = RoundedPen(brush, width);
        pen.Freeze();
        return pen;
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
