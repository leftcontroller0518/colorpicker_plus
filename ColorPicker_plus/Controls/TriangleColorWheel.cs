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

public class TriangleColorWheel : Grid
{
    private const int CanvasSize = 150;
    private const double CX = 75.0;
    private const double CY = 75.0;
    private const double TriR = 53.0;
    private const double RingInner = 55.0;
    private const double RingOuter = 72.0;
    private const double RightDragThreshold = 4.0;

    public static readonly DependencyProperty HProperty =
        DependencyProperty.Register(nameof(H), typeof(byte), typeof(TriangleColorWheel),
            new FrameworkPropertyMetadata((byte)0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHChanged));

    public static readonly DependencyProperty SProperty =
        DependencyProperty.Register(nameof(S), typeof(byte), typeof(TriangleColorWheel),
            new FrameworkPropertyMetadata((byte)255,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSvChanged));

    public static readonly DependencyProperty VProperty =
        DependencyProperty.Register(nameof(V), typeof(byte), typeof(TriangleColorWheel),
            new FrameworkPropertyMetadata((byte)255,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSvChanged));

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
    public bool IsDragging => _isDragging;

    public event Action<bool>? OnTrackingRotationChanged;
    public event Action<bool>? OnFixedAngleEnabledChanged;
    public event Action<double>? OnFixedAngleChanged;
    public event Action<double>? OnHueOffsetChanged;
    public event Action<HarmonyMode>? OnHarmonyModeChanged;

    public bool FixedAngleEnabled
    {
        get => _fixedAngleEnabled;
        set
        {
            if (_fixedAngleEnabled == value) return;
            _fixedAngleEnabled = value;
            if (_fixedAngleEnabled) _trackingRotationEnabled = false;
            OnFixedAngleEnabledChanged?.Invoke(value);
            RefreshVisuals();
        }
    }

    public double FixedAngle
    {
        get => _fixedAngle;
        set
        {
            _fixedAngle = value;
            OnFixedAngleChanged?.Invoke(value);
            if ((_fixedAngleEnabled || !_trackingRotationEnabled) && _initialized)
                RefreshVisuals();
        }
    }

    public bool TrackingRotationEnabled
    {
        get => _trackingRotationEnabled;
        set
        {
            if (_trackingRotationEnabled == value) return;
            _trackingRotationEnabled = value;
            if (_trackingRotationEnabled) _fixedAngleEnabled = false;
            OnTrackingRotationChanged?.Invoke(value);
            RefreshVisuals();
        }
    }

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
    private readonly Polygon _svTriangle;
    private readonly Ellipse _hueIndicatorShadow;
    private readonly Ellipse _hueIndicator;
    private readonly Ellipse _svIndicatorShadow;
    private readonly Ellipse _svIndicator;
    private readonly HarmonyOverlay _harmonyOverlay = new();

    private Point _a, _b, _c;
    private Point _baseA, _baseB, _baseC;
    private double _hue;
    private double _sat = 1.0;
    private double _val = 1.0;
    private bool _isDragging;
    private bool _isRightDragging;
    private bool _dragRing;
    private bool _dragTriangle;
    private Point _rightDownPos;
    private Point _lastDragPos;
    private Point _svDragStartPos;
    private bool _rightDragMoved;
    private bool _updating;
    private bool _initialized;
    private bool _fixedAngleEnabled;
    private double _fixedAngle;
    private bool _trackingRotationEnabled = true;
    private double _hueOffset;
    private HarmonyMode _harmonyMode = HarmonyMode.None;
    private static WriteableBitmap? _cachedHueRing;

    public TriangleColorWheel()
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

        _svTriangle = new Polygon
        {
            Stroke = Brushes.Black,
            StrokeThickness = 1,
            IsHitTestVisible = false
        };
        _canvas.Children.Add(_svTriangle);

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
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        _canvas.Children.Add(_svIndicatorShadow);

        _svIndicator = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = Brushes.White,
            StrokeThickness = 2,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        _canvas.Children.Add(_svIndicator);

        _canvas.MouseLeftButtonDown += OnMouseDown;
        _canvas.MouseMove += OnMouseMove;
        _canvas.MouseLeftButtonUp += OnMouseUp;
        _canvas.MouseRightButtonDown += OnRightMouseDown;
        _canvas.MouseRightButtonUp += OnRightMouseUp;
        _canvas.MouseWheel += OnMouseWheel;

        var ctxMenu = new ContextMenu();
        WheelContextMenuBuilder.PopulateHueOffsets(ctxMenu, offset => SetHueOffset(offset, notify: true));
        ctxMenu.Items.Add(new Separator());
        WheelContextMenuBuilder.PopulateHarmonySubmenu(ctxMenu, () => _harmonyMode, m => HarmonyMode = m);
        ctxMenu.Items.Add(new Separator());

        var trackingItem = new MenuItem { Header = "追尾回転", IsCheckable = true };
        trackingItem.Click += (_, _) => TrackingRotationEnabled = trackingItem.IsChecked;
        ctxMenu.Opened += (_, _) => trackingItem.IsChecked = TrackingRotationEnabled;
        ctxMenu.Items.Add(trackingItem);

        var fixedAngleItem = new MenuItem { Header = "角度固定", IsCheckable = true };
        fixedAngleItem.Click += (_, _) => FixedAngleEnabled = fixedAngleItem.IsChecked;
        ctxMenu.Opened += (_, _) => fixedAngleItem.IsChecked = FixedAngleEnabled;
        ctxMenu.Items.Add(fixedAngleItem);

        ContextMenu = ctxMenu;
        ContextMenuOpening += OnContextMenuOpening;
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

    public void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        InitBaseTriangle();
        _hue = H / 255.0 * 360.0;
        _sat = S / 255.0;
        _val = V / 255.0;
        _hueRingRect.RenderTransform = new RotateTransform(_hueOffset, CX, CY);
        RenderHueRing();
        RefreshVisuals();
    }

    public void ApplySettings(ColorPickerPlusSettings settings)
    {
        _trackingRotationEnabled = settings.TriangleTrackingRotationEnabled;
        _fixedAngleEnabled = settings.TriangleFixedAngleEnabled;
        _fixedAngle = settings.TriangleFixedAngle;
        _hueOffset = settings.HueOffset;
        _harmonyMode = settings.HarmonyMode;
        Width = CanvasSize * settings.WheelScale;
        Height = CanvasSize * settings.WheelScale;
        _hueRingRect.RenderTransform = new RotateTransform(_hueOffset, CX, CY);
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (!_initialized) return;
        UpdateTriangleGeometry();
        RenderTriangleGradient();
        UpdateHueIndicator();
        UpdateSvIndicator();
        UpdateHarmonyOverlay();
    }

    private void UpdateHarmonyOverlay()
    {
        _harmonyOverlay.Update(
            _canvas, CX, CY, (RingInner + RingOuter) / 2.0,
            _hue, _hueOffset, _harmonyMode,
            h => HsvToColor(h, 1.0, 1.0));
    }

    private static void OnHChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TriangleColorWheel w) return;
        w._hue = (byte)e.NewValue / 255.0 * 360.0;
        if (!w._updating && !w._isDragging && w._initialized)
        {
            w._updating = true;
            try { w.RefreshVisuals(); }
            finally { w._updating = false; }
        }
    }

    private static void OnSvChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TriangleColorWheel w) return;
        w._sat = w.S / 255.0;
        w._val = w.V / 255.0;
        if (!w._updating && !w._isDragging && w._initialized)
        {
            w._updating = true;
            try { w.UpdateSvIndicator(); }
            finally { w._updating = false; }
        }
    }

    private void InitBaseTriangle()
    {
        _baseB = new Point(CX + TriR, CY);
        _baseA = new Point(CX - TriR / 2.0, CY - TriR * Math.Sqrt(3) / 2.0);
        _baseC = new Point(CX - TriR / 2.0, CY + TriR * Math.Sqrt(3) / 2.0);
    }

    private void UpdateTriangleGeometry()
    {
        double angle = (!_trackingRotationEnabled || _fixedAngleEnabled) ? _fixedAngle : _hue;
        double rad = (angle + _hueOffset) * Math.PI / 180.0;
        var center = new Point(CX, CY);
        _a = RotatePoint(_baseA, center, rad);
        _b = RotatePoint(_baseB, center, rad);
        _c = RotatePoint(_baseC, center, rad);
        _svTriangle.Points = new PointCollection { _a, _b, _c };
    }

    private static Point RotatePoint(Point pt, Point center, double angle)
    {
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        var v = pt - center;
        return new Point(center.X + v.X * cos - v.Y * sin,
                         center.Y + v.X * sin + v.Y * cos);
    }

    private void RenderHueRing()
    {
        _cachedHueRing ??= GenerateHueRingBitmap();
        _hueRingRect.Fill = new ImageBrush(_cachedHueRing);
    }

    private static WriteableBitmap GenerateHueRingBitmap()
    {
        var bmp = new WriteableBitmap(CanvasSize, CanvasSize, 96, 96, PixelFormats.Bgra32, null);
        int stride = CanvasSize * 4;
        var px = new byte[CanvasSize * stride];
        for (var y = 0; y < CanvasSize; y++)
            for (var x = 0; x < CanvasSize; x++)
            {
                double dx = x - CX, dy = y - CY;
                var dist = Math.Sqrt(dx * dx + dy * dy);
                var i = (y * CanvasSize + x) * 4;
                if (dist >= RingInner - 0.5 && dist <= RingOuter + 0.5)
                {
                    var angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                    if (angle < 0) angle += 360.0;
                    var c = HsvToColor(angle, 1.0, 1.0);
                    var alphaInner = Math.Clamp((dist - (RingInner - 0.5)) * 2.0, 0, 1);
                    var alphaOuter = Math.Clamp((RingOuter + 0.5 - dist) * 2.0, 0, 1);
                    var a = (byte)(alphaInner * alphaOuter * 255);
                    px[i + 0] = c.B;
                    px[i + 1] = c.G;
                    px[i + 2] = c.R;
                    px[i + 3] = a;
                }
            }
        bmp.WritePixels(new Int32Rect(0, 0, CanvasSize, CanvasSize), px, stride, 0);
        return bmp;
    }

    private void RenderTriangleGradient()
    {
        var minX = Math.Min(_a.X, Math.Min(_b.X, _c.X));
        var minY = Math.Min(_a.Y, Math.Min(_b.Y, _c.Y));
        var maxX = Math.Max(_a.X, Math.Max(_b.X, _c.X));
        var maxY = Math.Max(_a.Y, Math.Max(_b.Y, _c.Y));
        var w = (int)Math.Ceiling(maxX - minX);
        var h = (int)Math.Ceiling(maxY - minY);
        if (w <= 0 || h <= 0) return;

        var bmp = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        var stride = w * 4;
        var px = new byte[h * stride];
        var pureHue = HsvToColor(_hue, 1.0, 1.0);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var p = new Point(minX + x, minY + y);
                Barycentric(p, _a, _b, _c, out var wA, out var wB, out var wC);
                var i = (y * w + x) * 4;
                if (wA >= 0 && wB >= 0 && wC >= 0)
                {
                    var r = (byte)Math.Clamp(wA * 255 + wB * pureHue.R, 0, 255);
                    var g = (byte)Math.Clamp(wA * 255 + wB * pureHue.G, 0, 255);
                    var b = (byte)Math.Clamp(wA * 255 + wB * pureHue.B, 0, 255);
                    px[i + 0] = b;
                    px[i + 1] = g;
                    px[i + 2] = r;
                    px[i + 3] = 255;
                }
            }
        bmp.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        _svTriangle.Fill = new ImageBrush(bmp)
        {
            Viewbox = new Rect(0, 0, w, h),
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(minX, minY, w, h),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill
        };
    }

    private void UpdateHueIndicator()
    {
        var rad = (_hue + _hueOffset) * Math.PI / 180.0;
        var dir = new Vector(Math.Cos(rad), Math.Sin(rad));
        var center = new Point(CX, CY);
        var pos = center + dir * ((RingInner + RingOuter) / 2.0);
        Canvas.SetLeft(_hueIndicatorShadow, pos.X - 8);
        Canvas.SetTop(_hueIndicatorShadow, pos.Y - 8);
        Canvas.SetLeft(_hueIndicator, pos.X - 7);
        Canvas.SetTop(_hueIndicator, pos.Y - 7);
        _hueIndicator.Fill = new SolidColorBrush(HsvToColor(_hue, 1.0, 1.0));
    }

    private void UpdateSvIndicator()
    {
        var wA = _val * (1.0 - _sat);
        var wB = _val * _sat;
        var wC = 1.0 - _val;
        var pos = new Point(
            wA * _a.X + wB * _b.X + wC * _c.X,
            wA * _a.Y + wB * _b.Y + wC * _c.Y);
        Canvas.SetLeft(_svIndicatorShadow, pos.X - 8);
        Canvas.SetTop(_svIndicatorShadow, pos.Y - 8);
        Canvas.SetLeft(_svIndicator, pos.X - 7);
        Canvas.SetTop(_svIndicator, pos.Y - 7);
        _svIndicator.Fill = new SolidColorBrush(HsvToColor(_hue, _sat, _val));
        _svIndicatorShadow.Visibility = Visibility.Visible;
        _svIndicator.Visibility = Visibility.Visible;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_initialized) return;
        var pos = e.GetPosition(_canvas);
        _lastDragPos = pos;

        // ハーモニーマーカーをクリックしたらその色相にジャンプ
        if (_harmonyOverlay.TryHitTest(pos, out double harmonyHue))
        {
            SetHueDegrees(harmonyHue);
            e.Handled = true;
            return;
        }

        var dist = (pos - new Point(CX, CY)).Length;
        if (dist >= RingInner && dist <= RingOuter + 4)
        {
            _isDragging = true;
            _dragRing = true;
            _dragTriangle = false;
            _canvas.CaptureMouse();
            UpdateHueFromPoint(pos, isInitialClick: true);
        }
        else if (PointInTriangle(pos, _a, _b, _c))
        {
            _isDragging = true;
            _dragTriangle = true;
            _dragRing = false;
            _svDragStartPos = pos;
            _canvas.CaptureMouse();
            UpdateSvFromPoint(pos, isInitialClick: true);
        }
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(_canvas);
        if (_isDragging)
        {
            if (_dragRing) UpdateHueFromPoint(pos, isInitialClick: false);
            else if (_dragTriangle) UpdateSvFromPoint(pos, isInitialClick: false);
            _lastDragPos = pos;
        }
        else if (_isRightDragging)
        {
            if (!_rightDragMoved && (pos - _rightDownPos).Length > RightDragThreshold)
                _rightDragMoved = true;
            if (_rightDragMoved)
                UpdateFixedAngleFromPoint(pos);
        }
        e.Handled = true;
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_initialized) return;
        var pos = e.GetPosition(_canvas);
        double dist = (pos - new Point(CX, CY)).Length;
        int dir = Math.Sign(e.Delta);
        double stepScale = WheelContextMenuBuilder.IsCtrlDown ? 0.25 : 1.0;

        if (dist >= RingInner - 2)
        {
            double deltaDeg = dir * (WheelContextMenuBuilder.IsShiftDown ? 15.0 : 4.0) * stepScale;
            SetHueDegrees(ColorMath.NormalizeHue(_hue + deltaDeg));
        }
        else
        {
            double delta = dir * 0.04 * stepScale;
            if (WheelContextMenuBuilder.IsShiftDown)
                SetSv(_sat + delta, _val);
            else
                SetSv(_sat, _val + delta);
        }
        e.Handled = true;
    }

    private void OnRightMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_initialized) return;
        _isRightDragging = true;
        _rightDragMoved = false;
        _rightDownPos = e.GetPosition(_canvas);
        _canvas.CaptureMouse();
        e.Handled = true;
    }

    private void OnRightMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isRightDragging = false;
        _canvas.ReleaseMouseCapture();
        if (_rightDragMoved)
            e.Handled = true;
    }

    private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (_rightDragMoved)
            e.Handled = true;
    }

    private void UpdateFixedAngleFromPoint(Point pos)
    {
        var angle = Math.Atan2(pos.Y - CY, pos.X - CX) * 180.0 / Math.PI;
        angle -= _hueOffset;
        if (WheelContextMenuBuilder.IsShiftDown)
            angle = Math.Round(angle / 15.0) * 15.0;
        FixedAngle = (angle + 720.0) % 360.0;
        FixedAngleEnabled = true;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _dragRing = false;
        _dragTriangle = false;
        _canvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void UpdateHueFromPoint(Point pos, bool isInitialClick)
    {
        var screenAngle = Math.Atan2(pos.Y - CY, pos.X - CX) * 180.0 / Math.PI;
        if (screenAngle < 0) screenAngle += 360.0;
        double targetHue = (screenAngle - _hueOffset + 720.0) % 360.0;

        if (!isInitialClick && WheelContextMenuBuilder.IsCtrlDown)
        {
            double prevAngle = Math.Atan2(_lastDragPos.Y - CY, _lastDragPos.X - CX) * 180.0 / Math.PI;
            double currAngle = Math.Atan2(pos.Y - CY, pos.X - CX) * 180.0 / Math.PI;
            double diff = currAngle - prevAngle;
            if (diff > 180) diff -= 360;
            if (diff < -180) diff += 360;
            targetHue = ColorMath.NormalizeHue(_hue + diff * 0.25);
        }
        else if (WheelContextMenuBuilder.IsShiftDown)
        {
            targetHue = ColorMath.NormalizeHue(Math.Round(targetHue / 15.0) * 15.0);
        }

        SetHueDegrees(targetHue);
    }

    private void SetHueDegrees(double hueDeg)
    {
        _hue = ColorMath.NormalizeHue(hueDeg);
        var newH = ColorMath.DegToHByte(_hue);
        if (H == newH)
        {
            UpdateHueIndicator();
            UpdateHarmonyOverlay();
            return;
        }
        _updating = true;
        try { H = newH; }
        finally { _updating = false; }
        RefreshVisuals();
        OnColorChanged?.Invoke(H, S, V);
    }

    private void UpdateSvFromPoint(Point pos, bool isInitialClick)
    {
        Point effectivePos = pos;
        if (!isInitialClick && WheelContextMenuBuilder.IsCtrlDown)
        {
            var currentPos = GetCurrentSvPoint();
            var delta = (pos - _lastDragPos) * 0.25;
            effectivePos = currentPos + delta;
        }
        else if (!isInitialClick && WheelContextMenuBuilder.IsShiftDown)
        {
            var delta = pos - _svDragStartPos;
            if (Math.Abs(delta.X) >= Math.Abs(delta.Y))
                effectivePos = new Point(pos.X, _svDragStartPos.Y);
            else
                effectivePos = new Point(_svDragStartPos.X, pos.Y);
        }

        effectivePos = ClampPointToTriangle(effectivePos, _a, _b, _c);
        Barycentric(effectivePos, _a, _b, _c, out var wA, out var wB, out _);
        var sum = wA + wB;
        double val = Math.Clamp(sum, 0, 1);
        double sat = val > 0 ? Math.Clamp(wB / sum, 0, 1) : 0;
        SetSv(sat, val);
    }

    private Point GetCurrentSvPoint()
    {
        var wA = _val * (1.0 - _sat);
        var wB = _val * _sat;
        var wC = 1.0 - _val;
        return new Point(
            wA * _a.X + wB * _b.X + wC * _c.X,
            wA * _a.Y + wB * _b.Y + wC * _c.Y);
    }

    private void SetSv(double sat, double val)
    {
        _sat = Math.Clamp(sat, 0, 1);
        _val = Math.Clamp(val, 0, 1);
        var newS = ColorMath.UnitToByte(_sat);
        var newV = ColorMath.UnitToByte(_val);
        _updating = true;
        try { S = newS; V = newV; }
        finally { _updating = false; }
        UpdateSvIndicator();
        OnColorChanged?.Invoke(H, S, V);
    }

    private static Point ClampPointToTriangle(Point p, Point a, Point b, Point c)
    {
        if (PointInTriangle(p, a, b, c))
            return p;
        var cpAb = ClosestPointOnLineSegment(a, b, p);
        var cpBc = ClosestPointOnLineSegment(b, c, p);
        var cpCa = ClosestPointOnLineSegment(c, a, p);
        var dAb = (p - cpAb).Length;
        var dBc = (p - cpBc).Length;
        var dCa = (p - cpCa).Length;
        var closest = cpAb;
        var dMin = dAb;
        if (dBc < dMin)
        {
            dMin = dBc;
            closest = cpBc;
        }
        if (dCa < dMin)
            closest = cpCa;
        return closest;
    }

    private static Point ClosestPointOnLineSegment(Point a, Point b, Point p)
    {
        var ab = b - a;
        var t = Vector.Multiply(p - a, ab) / ab.LengthSquared;
        t = Math.Clamp(t, 0, 1);
        return a + ab * t;
    }

    private static bool PointInTriangle(Point p, Point a, Point b, Point c)
    {
        Barycentric(p, a, b, c, out var wA, out var wB, out var wC);
        return wA >= 0 && wB >= 0 && wC >= 0;
    }

    private static void Barycentric(Point p, Point a, Point b, Point c,
        out double wA, out double wB, out double wC)
    {
        var det = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (Math.Abs(det) < 1e-9)
        {
            wA = wB = wC = 0;
            return;
        }
        wA = ((b.Y - c.Y) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Y)) / det;
        wB = ((c.Y - a.Y) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Y)) / det;
        wC = 1.0 - wA - wB;
    }

    internal static Color HsvToColor(double hue, double saturation, double value) =>
        ColorMath.HsvToColor(hue, saturation, value);
}
