using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Test94.Settings;
using Test94.Utils;

namespace Test94.Controls;

/// <summary>
/// OKHSV (perceptually uniform HSV) color wheel.
/// Changing hue preserves perceived lightness, ideal for harmonizing subtitle/character colors.
/// </summary>
public class OkhsvColorWheel : Grid
{
    private const int CanvasSize = 150;
    private const double CX = 75.0;
    private const double CY = 75.0;
    private const double OuterR = 72.0;
    private const double InnerR = 55.0;
    private const int SqSide = 74;
    private const double SqLeft = CX - SqSide / 2.0;
    private const double SqTop = CY - SqSide / 2.0;

    public static readonly DependencyProperty HProperty =
        DependencyProperty.Register(nameof(H), typeof(byte), typeof(OkhsvColorWheel),
            new FrameworkPropertyMetadata((byte)0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnExternalHsvChanged));

    public static readonly DependencyProperty SProperty =
        DependencyProperty.Register(nameof(S), typeof(byte), typeof(OkhsvColorWheel),
            new FrameworkPropertyMetadata((byte)255,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnExternalHsvChanged));

    public static readonly DependencyProperty VProperty =
        DependencyProperty.Register(nameof(V), typeof(byte), typeof(OkhsvColorWheel),
            new FrameworkPropertyMetadata((byte)255,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnExternalHsvChanged));

    public byte H
    {
        get => (byte)GetValue(HProperty);
        set => SetValue(HProperty, value);
    }

    public byte S
    {
        get => (byte)GetValue(SProperty);
        set => SetValue(SProperty, value);
    }

    public byte V
    {
        get => (byte)GetValue(VProperty);
        set => SetValue(VProperty, value);
    }

    public Action<byte, byte, byte>? OnColorChanged { get; set; }
    public event Action<double>? OnHueOffsetChanged;
    public event Action<HarmonyMode>? OnHarmonyModeChanged;

    public HarmonyMode HarmonyMode
    {
        get => _harmonyMode;
        set
        {
            if (_harmonyMode == value) return;
            _harmonyMode = value;
            OnHarmonyModeChanged?.Invoke(value);
            if (_initialized) UpdateHarmonyOverlay();
        }
    }

    private readonly Viewbox _viewbox;
    private readonly Canvas _canvas;
    private readonly Rectangle _hueRingRect;
    private readonly Rectangle _svSquare;
    private readonly Ellipse _hueIndicatorShadow;
    private readonly Ellipse _hueIndicator;
    private readonly Ellipse _svIndicatorShadow;
    private readonly Ellipse _svIndicator;
    private readonly HarmonyOverlay _harmonyOverlay = new();

    private double _okH;
    private double _okS = 1.0;
    private double _okV = 1.0;
    private double _hueOffset;
    private HarmonyMode _harmonyMode = HarmonyMode.None;
    private bool _isDragging;
    private bool _dragRing;
    private bool _dragSquare;
    private Point _lastDragPos;
    private Point _svDragStartPos;
    private bool _updating;
    private bool _initialized;

    private static WriteableBitmap? _cachedOkHueRing;

    public OkhsvColorWheel()
    {
        Width = CanvasSize;
        Height = CanvasSize;
        ClipToBounds = false;

        _canvas = new Canvas
        {
            Width = CanvasSize,
            Height = CanvasSize,
            Background = Brushes.Transparent
        };

        _viewbox = new Viewbox
        {
            Stretch = Stretch.Uniform,
            Child = _canvas
        };
        Children.Add(_viewbox);

        _hueRingRect = new Rectangle
        {
            Width = CanvasSize,
            Height = CanvasSize,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_hueRingRect);

        _svSquare = new Rectangle
        {
            Width = SqSide,
            Height = SqSide,
            Stroke = Brushes.Black,
            StrokeThickness = 1,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_svSquare, SqLeft);
        Canvas.SetTop(_svSquare, SqTop);
        _canvas.Children.Add(_svSquare);

        _hueIndicatorShadow = new Ellipse
        {
            Stroke = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)),
            StrokeThickness = 3,
            Fill = Brushes.Transparent,
            Width = 16,
            Height = 16,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_hueIndicatorShadow);

        _hueIndicator = new Ellipse
        {
            Stroke = Brushes.White,
            StrokeThickness = 2,
            Width = 14,
            Height = 14,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_hueIndicator);

        _svIndicatorShadow = new Ellipse
        {
            Width = 16,
            Height = 16,
            Stroke = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)),
            StrokeThickness = 3,
            Fill = Brushes.Transparent,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_svIndicatorShadow);

        _svIndicator = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = Brushes.White,
            StrokeThickness = 2,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_svIndicator);

        _canvas.MouseLeftButtonDown += OnMouseDown;
        _canvas.MouseMove += OnMouseMove;
        _canvas.MouseLeftButtonUp += OnMouseUp;
        _canvas.MouseWheel += OnMouseWheel;

        var ctxMenu = new ContextMenu();
        WheelContextMenuBuilder.PopulateHueOffsets(ctxMenu, offset => SetHueOffset(offset, notify: true));
        ctxMenu.Items.Add(new Separator());
        WheelContextMenuBuilder.PopulateHarmonySubmenu(ctxMenu, () => _harmonyMode, m => HarmonyMode = m);
        ContextMenu = ctxMenu;
    }

    public void SetHueOffset(double offset, bool notify = false)
    {
        if (Math.Abs(_hueOffset - offset) < 1e-6 && _initialized)
            return;

        _hueOffset = offset;
        _hueRingRect.RenderTransform = new RotateTransform(offset, CX, CY);
        if (notify)
            OnHueOffsetChanged?.Invoke(offset);
        RefreshVisuals();
    }

    public void ApplySettings(ColorPickerPlusSettings settings)
    {
        _hueOffset = settings.HueOffset;
        _harmonyMode = settings.HarmonyMode;
        Width = CanvasSize * settings.WheelScale;
        Height = CanvasSize * settings.WheelScale;
        _hueRingRect.RenderTransform = new RotateTransform(_hueOffset, CX, CY);
        RefreshVisuals();
    }

    public void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        SyncFromExternalHsv();
        _hueRingRect.RenderTransform = new RotateTransform(_hueOffset, CX, CY);
        RenderHueRing();
        RefreshVisuals();
    }

    private static void OnExternalHsvChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not OkhsvColorWheel w || w._updating || w._isDragging || !w._initialized)
            return;

        w._updating = true;
        try
        {
            w.SyncFromExternalHsv();
            w.RefreshVisuals();
        }
        finally
        {
            w._updating = false;
        }
    }

    private void SyncFromExternalHsv()
    {
        var rgb = ColorMath.HsvToColor(ColorMath.HByteToDeg(H), ColorMath.ByteToUnit(S), ColorMath.ByteToUnit(V));
        var (okH, okS, okV) = ColorMath.ColorToOkhsv(rgb);
        if (okS > 1e-4)
            _okH = okH;
        _okS = okS;
        _okV = okV;
    }

    private void RefreshVisuals()
    {
        if (!_initialized) return;
        RenderSquareGradient();
        UpdateHueIndicator();
        UpdateSvIndicator();
        UpdateHarmonyOverlay();
    }

    private void UpdateHarmonyOverlay()
    {
        _harmonyOverlay.Update(
            _canvas, CX, CY, (InnerR + OuterR) / 2.0,
            _okH, _hueOffset, _harmonyMode,
            h => ColorMath.OkhsvToColor(h, 0.9, 0.9));
    }

    private void RenderHueRing()
    {
        _cachedOkHueRing ??= GenerateOkHueRingBitmap();
        _hueRingRect.Fill = new ImageBrush(_cachedOkHueRing);
    }

    private static WriteableBitmap GenerateOkHueRingBitmap()
    {
        var bmp = new WriteableBitmap(CanvasSize, CanvasSize, 96, 96, PixelFormats.Bgra32, null);
        int stride = CanvasSize * 4;
        var px = new byte[CanvasSize * stride];
        for (int y = 0; y < CanvasSize; y++)
        {
            for (int x = 0; x < CanvasSize; x++)
            {
                double dx = x - CX, dy = y - CY;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                int i = (y * CanvasSize + x) * 4;
                if (dist >= InnerR - 0.5 && dist <= OuterR + 0.5)
                {
                    double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                    if (angle < 0) angle += 360.0;
                    var c = ColorMath.OkhsvToColor(angle, 0.92, 0.92);
                    double alphaInner = Math.Clamp((dist - (InnerR - 0.5)) * 2.0, 0, 1);
                    double alphaOuter = Math.Clamp(((OuterR + 0.5) - dist) * 2.0, 0, 1);
                    byte a = (byte)(alphaInner * alphaOuter * 255);
                    px[i + 0] = c.B;
                    px[i + 1] = c.G;
                    px[i + 2] = c.R;
                    px[i + 3] = a;
                }
            }
        }
        bmp.WritePixels(new Int32Rect(0, 0, CanvasSize, CanvasSize), px, stride, 0);
        return bmp;
    }

    private void RenderSquareGradient()
    {
        var bmp = new WriteableBitmap(SqSide, SqSide, 96, 96, PixelFormats.Bgra32, null);
        int stride = SqSide * 4;
        var px = new byte[SqSide * stride];
        for (int y = 0; y < SqSide; y++)
        {
            double v = 1.0 - (double)y / (SqSide - 1);
            for (int x = 0; x < SqSide; x++)
            {
                double s = (double)x / (SqSide - 1);
                var c = ColorMath.OkhsvToColor(_okH, s, v);
                int i = (y * SqSide + x) * 4;
                px[i + 0] = c.B;
                px[i + 1] = c.G;
                px[i + 2] = c.R;
                px[i + 3] = 255;
            }
        }
        bmp.WritePixels(new Int32Rect(0, 0, SqSide, SqSide), px, stride, 0);
        _svSquare.Fill = new ImageBrush(bmp);
    }

    private void UpdateHueIndicator()
    {
        double rad = (_okH + _hueOffset) * Math.PI / 180.0;
        var pos = new Point(CX + Math.Cos(rad) * ((InnerR + OuterR) / 2.0),
                            CY + Math.Sin(rad) * ((InnerR + OuterR) / 2.0));
        Canvas.SetLeft(_hueIndicatorShadow, pos.X - 8);
        Canvas.SetTop(_hueIndicatorShadow, pos.Y - 8);
        Canvas.SetLeft(_hueIndicator, pos.X - 7);
        Canvas.SetTop(_hueIndicator, pos.Y - 7);
        _hueIndicator.Fill = new SolidColorBrush(ColorMath.OkhsvToColor(_okH, 0.92, 0.92));
    }

    private void UpdateSvIndicator()
    {
        double px = SqLeft + _okS * SqSide;
        double py = SqTop + (1.0 - _okV) * SqSide;
        Canvas.SetLeft(_svIndicatorShadow, px - 8);
        Canvas.SetTop(_svIndicatorShadow, py - 8);
        Canvas.SetLeft(_svIndicator, px - 7);
        Canvas.SetTop(_svIndicator, py - 7);
        _svIndicator.Fill = new SolidColorBrush(ColorMath.OkhsvToColor(_okH, _okS, _okV));
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_initialized) return;
        var pos = e.GetPosition(_canvas);
        _lastDragPos = pos;

        if (_harmonyOverlay.TryHitTest(pos, out double harmonyHue))
        {
            _okH = ColorMath.NormalizeHue(harmonyHue);
            CommitOkhsv();
            e.Handled = true;
            return;
        }

        double dist = (pos - new Point(CX, CY)).Length;
        if (dist >= InnerR && dist <= OuterR + 4)
        {
            _isDragging = true;
            _dragRing = true;
            _dragSquare = false;
            _canvas.CaptureMouse();
            UpdateHueFromPoint(pos, true);
        }
        else if (pos.X >= SqLeft && pos.X <= SqLeft + SqSide &&
                 pos.Y >= SqTop && pos.Y <= SqTop + SqSide)
        {
            _isDragging = true;
            _dragSquare = true;
            _dragRing = false;
            _svDragStartPos = pos;
            _canvas.CaptureMouse();
            UpdateSvFromPoint(pos, true);
        }
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        var pos = e.GetPosition(_canvas);
        if (_dragRing) UpdateHueFromPoint(pos, false);
        else if (_dragSquare) UpdateSvFromPoint(pos, false);
        _lastDragPos = pos;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _dragRing = false;
        _dragSquare = false;
        _canvas.ReleaseMouseCapture();
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_initialized) return;
        var pos = e.GetPosition(_canvas);
        double dist = (pos - new Point(CX, CY)).Length;
        int dir = Math.Sign(e.Delta);
        double stepScale = WheelContextMenuBuilder.IsCtrlDown ? 0.25 : 1.0;

        if (dist >= InnerR - 2)
        {
            double deltaDeg = dir * (WheelContextMenuBuilder.IsShiftDown ? 15.0 : 4.0) * stepScale;
            _okH = ColorMath.NormalizeHue(_okH + deltaDeg);
        }
        else
        {
            double delta = dir * 0.04 * stepScale;
            if (WheelContextMenuBuilder.IsShiftDown)
                _okS = Math.Clamp(_okS + delta, 0, 1);
            else
                _okV = Math.Clamp(_okV + delta, 0, 1);
        }
        CommitOkhsv();
        e.Handled = true;
    }

    private void UpdateHueFromPoint(Point pos, bool isInitialClick)
    {
        double screenAngle = Math.Atan2(pos.Y - CY, pos.X - CX) * 180.0 / Math.PI;
        if (screenAngle < 0) screenAngle += 360.0;
        double targetHue = (screenAngle - _hueOffset + 720.0) % 360.0;

        if (!isInitialClick && WheelContextMenuBuilder.IsCtrlDown)
        {
            double prevAngle = Math.Atan2(_lastDragPos.Y - CY, _lastDragPos.X - CX) * 180.0 / Math.PI;
            double currAngle = Math.Atan2(pos.Y - CY, pos.X - CX) * 180.0 / Math.PI;
            double diff = currAngle - prevAngle;
            if (diff > 180) diff -= 360;
            if (diff < -180) diff += 360;
            targetHue = ColorMath.NormalizeHue(_okH + diff * 0.25);
        }
        else if (WheelContextMenuBuilder.IsShiftDown)
        {
            targetHue = ColorMath.NormalizeHue(Math.Round(targetHue / 15.0) * 15.0);
        }

        _okH = targetHue;
        CommitOkhsv();
    }

    private void UpdateSvFromPoint(Point pos, bool isInitialClick)
    {
        if (!isInitialClick && WheelContextMenuBuilder.IsCtrlDown)
        {
            double dSat = (pos.X - _lastDragPos.X) / SqSide * 0.25;
            double dVal = -(pos.Y - _lastDragPos.Y) / SqSide * 0.25;
            _okS = Math.Clamp(_okS + dSat, 0, 1);
            _okV = Math.Clamp(_okV + dVal, 0, 1);
            CommitOkhsv();
            return;
        }

        var eff = pos;
        if (!isInitialClick && WheelContextMenuBuilder.IsShiftDown)
        {
            if (Math.Abs(pos.X - _svDragStartPos.X) >= Math.Abs(pos.Y - _svDragStartPos.Y))
                eff.Y = _svDragStartPos.Y;
            else
                eff.X = _svDragStartPos.X;
        }

        _okS = Math.Clamp((eff.X - SqLeft) / SqSide, 0, 1);
        _okV = Math.Clamp(1.0 - (eff.Y - SqTop) / SqSide, 0, 1);
        CommitOkhsv();
    }

    private void CommitOkhsv()
    {
        var rgb = ColorMath.OkhsvToColor(_okH, _okS, _okV);
        var (hByte, sByte, vByte) = ColorMath.ColorToHsvBytes(rgb);

        _updating = true;
        try
        {
            H = hByte;
            S = sByte;
            V = vByte;
        }
        finally
        {
            _updating = false;
        }

        RefreshVisuals();
        OnColorChanged?.Invoke(H, S, V);
    }
}
