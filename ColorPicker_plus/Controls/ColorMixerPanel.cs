using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Test94.Settings;
using Test94.Utils;

namespace Test94.Controls;

/// <summary>
/// CLIP STUDIO PAINT-style 4-corner color interpolation mixer.
/// Click any corner swatch to assign the current color to that corner;
/// drag/click the central gradient field to pick blended intermediate colors.
/// </summary>
public class ColorMixerPanel : Grid
{
    private const int FieldSize = 112;

    private readonly Func<Color> _getCurrentColor;
    private readonly Action<Color> _applyColor;

    private readonly Border _tlBtn;
    private readonly Border _trBtn;
    private readonly Border _blBtn;
    private readonly Border _brBtn;
    private readonly Image _fieldImage;
    private readonly CheckBox _steppedCheck;

    private Color _tl = Color.FromRgb(255, 59, 48);
    private Color _tr = Color.FromRgb(255, 204, 0);
    private Color _bl = Color.FromRgb(0, 122, 255);
    private Color _br = Color.FromRgb(52, 199, 89);
    private bool _stepped;
    private bool _isDragging;

    public ColorMixerPanel(Func<Color> getCurrentColor, Action<Color> applyColor, Control picker)
    {
        _getCurrentColor = getCurrentColor;
        _applyColor = applyColor;

        Width = 152;
        Height = 152;
        Margin = new Thickness(2);

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Top row: TL corner, title/step toggle, TR corner
        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _tlBtn = CreateCornerButton("左上", () => SetCorner(0), () => _applyColor(_tl));
        _trBtn = CreateCornerButton("右上", () => SetCorner(1), () => _applyColor(_tr));

        _steppedCheck = new CheckBox
        {
            Content = "タイル",
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "ONで6x6の段階スウォッチ表示、OFFで滑らかグラデーション"
        };
        _steppedCheck.SetBinding(Control.ForegroundProperty,
            new Binding(nameof(Control.Foreground)) { Source = picker, Mode = BindingMode.OneWay });
        _steppedCheck.Checked += (_, _) => { _stepped = true; RenderField(); };
        _steppedCheck.Unchecked += (_, _) => { _stepped = false; RenderField(); };

        Grid.SetColumn(_tlBtn, 0);
        Grid.SetColumn(_steppedCheck, 1);
        Grid.SetColumn(_trBtn, 2);
        topRow.Children.Add(_tlBtn);
        topRow.Children.Add(_steppedCheck);
        topRow.Children.Add(_trBtn);
        Grid.SetRow(topRow, 0);
        Children.Add(topRow);

        // Middle: interpolation field
        _fieldImage = new Image
        {
            Width = FieldSize,
            Height = FieldSize,
            Stretch = Stretch.Fill,
            Cursor = Cursors.Cross
        };
        RenderOptions.SetBitmapScalingMode(_fieldImage, BitmapScalingMode.NearestNeighbor);
        _fieldImage.MouseLeftButtonDown += OnFieldMouseDown;
        _fieldImage.MouseMove += OnFieldMouseMove;
        _fieldImage.MouseLeftButtonUp += OnFieldMouseUp;

        var fieldBorder = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 128, 128, 128)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _fieldImage
        };
        Grid.SetRow(fieldBorder, 1);
        Children.Add(fieldBorder);

        // Bottom row: BL corner, hint, BR corner
        var bottomRow = new Grid();
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _blBtn = CreateCornerButton("左下", () => SetCorner(2), () => _applyColor(_bl));
        _brBtn = CreateCornerButton("右下", () => SetCorner(3), () => _applyColor(_br));

        var hint = new TextBlock
        {
            Text = "角クリック:現在色",
            FontSize = 9,
            Opacity = 0.7,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        hint.SetBinding(TextBlock.ForegroundProperty,
            new Binding(nameof(Control.Foreground)) { Source = picker, Mode = BindingMode.OneWay });

        Grid.SetColumn(_blBtn, 0);
        Grid.SetColumn(hint, 1);
        Grid.SetColumn(_brBtn, 2);
        bottomRow.Children.Add(_blBtn);
        bottomRow.Children.Add(hint);
        bottomRow.Children.Add(_brBtn);
        Grid.SetRow(bottomRow, 2);
        Children.Add(bottomRow);

        LoadFromSettings(ColorPickerPlusSettings.Default);
    }

    public void LoadFromSettings(ColorPickerPlusSettings settings)
    {
        if (ColorMath.TryParseHex(settings.MixerTopLeftHex, out var tl)) _tl = tl;
        if (ColorMath.TryParseHex(settings.MixerTopRightHex, out var tr)) _tr = tr;
        if (ColorMath.TryParseHex(settings.MixerBottomLeftHex, out var bl)) _bl = bl;
        if (ColorMath.TryParseHex(settings.MixerBottomRightHex, out var br)) _br = br;

        UpdateCornerBrushes();
        RenderField();
    }

    private Border CreateCornerButton(string label, Action onLeftClick, Action onRightClick)
    {
        var border = new Border
        {
            Width = 18,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.White,
            Cursor = Cursors.Hand,
            ToolTip = $"{label}\n左クリック: 現在の色をここにセット\n右クリック: この色を適用"
        };
        border.MouseLeftButtonDown += (_, e) =>
        {
            onLeftClick();
            e.Handled = true;
        };
        border.MouseRightButtonDown += (_, e) =>
        {
            onRightClick();
            e.Handled = true;
        };
        return border;
    }

    private void SetCorner(int index)
    {
        var c = _getCurrentColor();
        var hex = ColorMath.ToHex(c);
        var s = ColorPickerPlusSettings.Default;
        switch (index)
        {
            case 0: _tl = c; s.MixerTopLeftHex = hex; break;
            case 1: _tr = c; s.MixerTopRightHex = hex; break;
            case 2: _bl = c; s.MixerBottomLeftHex = hex; break;
            case 3: _br = c; s.MixerBottomRightHex = hex; break;
        }
        UpdateCornerBrushes();
        RenderField();
    }

    private void UpdateCornerBrushes()
    {
        _tlBtn.Background = new SolidColorBrush(_tl);
        _trBtn.Background = new SolidColorBrush(_tr);
        _blBtn.Background = new SolidColorBrush(_bl);
        _brBtn.Background = new SolidColorBrush(_br);
    }

    private void RenderField()
    {
        int size = _stepped ? 6 : FieldSize;
        var bmp = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        int stride = size * 4;
        var px = new byte[size * stride];

        for (int y = 0; y < size; y++)
        {
            double ty = size > 1 ? (double)y / (size - 1) : 0;
            for (int x = 0; x < size; x++)
            {
                double tx = size > 1 ? (double)x / (size - 1) : 0;
                var c = Interpolate(tx, ty);
                int i = (y * size + x) * 4;
                px[i + 0] = c.B;
                px[i + 1] = c.G;
                px[i + 2] = c.R;
                px[i + 3] = 255;
            }
        }

        bmp.WritePixels(new Int32Rect(0, 0, size, size), px, stride, 0);
        _fieldImage.Source = bmp;
    }

    private Color Interpolate(double tx, double ty)
    {
        tx = Math.Clamp(tx, 0, 1);
        ty = Math.Clamp(ty, 0, 1);

        double rTop = _tl.R * (1 - tx) + _tr.R * tx;
        double gTop = _tl.G * (1 - tx) + _tr.G * tx;
        double bTop = _tl.B * (1 - tx) + _tr.B * tx;

        double rBot = _bl.R * (1 - tx) + _br.R * tx;
        double gBot = _bl.G * (1 - tx) + _br.G * tx;
        double bBot = _bl.B * (1 - tx) + _br.B * tx;

        return Color.FromArgb(
            255,
            (byte)Math.Clamp(Math.Round(rTop * (1 - ty) + rBot * ty), 0, 255),
            (byte)Math.Clamp(Math.Round(gTop * (1 - ty) + gBot * ty), 0, 255),
            (byte)Math.Clamp(Math.Round(bTop * (1 - ty) + bBot * ty), 0, 255));
    }

    private void OnFieldMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _fieldImage.CaptureMouse();
        PickAt(e.GetPosition(_fieldImage));
        e.Handled = true;
    }

    private void OnFieldMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        PickAt(e.GetPosition(_fieldImage));
    }

    private void OnFieldMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _fieldImage.ReleaseMouseCapture();
    }

    private void PickAt(Point p)
    {
        double tx = Math.Clamp(p.X / Math.Max(_fieldImage.ActualWidth, 1), 0, 1);
        double ty = Math.Clamp(p.Y / Math.Max(_fieldImage.ActualHeight, 1), 0, 1);
        if (_stepped)
        {
            tx = Math.Floor(tx * 5.999) / 5.0;
            ty = Math.Floor(ty * 5.999) / 5.0;
        }
        _applyColor(Interpolate(tx, ty));
    }
}
