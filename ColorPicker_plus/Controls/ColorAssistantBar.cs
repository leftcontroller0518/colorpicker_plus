using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Test94.Settings;
using Test94.Utils;

namespace Test94.Controls;

/// <summary>
/// Compact bottom assistant strip for ColorPicker+:
/// - Before / After comparison swatches (click Before to revert)
/// - One-click HEX copy & clipboard paste
/// - WCAG contrast ratio indicator against selectable reference color
/// - Lightness / saturation / complement quick variation strip
/// </summary>
public class ColorAssistantBar : StackPanel
{
    public static readonly DependencyProperty HProperty =
        DependencyProperty.Register(nameof(H), typeof(byte), typeof(ColorAssistantBar),
            new FrameworkPropertyMetadata((byte)0, OnHsvChanged));

    public static readonly DependencyProperty SProperty =
        DependencyProperty.Register(nameof(S), typeof(byte), typeof(ColorAssistantBar),
            new FrameworkPropertyMetadata((byte)255, OnHsvChanged));

    public static readonly DependencyProperty VProperty =
        DependencyProperty.Register(nameof(V), typeof(byte), typeof(ColorAssistantBar),
            new FrameworkPropertyMetadata((byte)255, OnHsvChanged));

    public byte H { get => (byte)GetValue(HProperty); set => SetValue(HProperty, value); }
    public byte S { get => (byte)GetValue(SProperty); set => SetValue(SProperty, value); }
    public byte V { get => (byte)GetValue(VProperty); set => SetValue(VProperty, value); }

    private readonly Action<Color> _applyColor;
    private readonly Border _beforeSwatch;
    private readonly Border _afterSwatch;
    private readonly TextBlock _hexText;
    private readonly StackPanel _contrastPanel;
    private readonly Border _contrastRefSwatch;
    private readonly TextBlock _contrastText;
    private readonly Grid _variationsGrid;

    private Color _beforeColor = Colors.White;
    private Color _contrastRefColor = Colors.White;
    private bool _hasCapturedBefore;

    public ColorAssistantBar(Action<Color> applyColor, Control picker)
    {
        _applyColor = applyColor;

        Orientation = Orientation.Vertical;
        Margin = new Thickness(4, 3, 4, 3);

        // --- Row 1: Before/After + HEX Copy/Paste + Contrast ---
        var row1 = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Before/After
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // HEX + copy/paste
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // spacer
        row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Contrast

        // Before / After
        var baPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _beforeSwatch = new Border
        {
            Width = 18,
            Height = 16,
            CornerRadius = new CornerRadius(2, 0, 0, 2),
            BorderThickness = new Thickness(1, 1, 0, 1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 128, 128, 128)),
            Cursor = Cursors.Hand,
            ToolTip = "変更前の色（クリックで元に戻す）"
        };
        _beforeSwatch.MouseLeftButtonDown += (_, e) =>
        {
            if (_hasCapturedBefore)
                _applyColor(_beforeColor);
            e.Handled = true;
        };

        _afterSwatch = new Border
        {
            Width = 18,
            Height = 16,
            CornerRadius = new CornerRadius(0, 2, 2, 0),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 128, 128, 128)),
            ToolTip = "現在の色"
        };
        baPanel.Children.Add(_beforeSwatch);
        baPanel.Children.Add(_afterSwatch);
        Grid.SetColumn(baPanel, 0);
        row1.Children.Add(baPanel);

        // HEX Copy / Paste
        var hexPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };

        _hexText = new TextBlock
        {
            Text = "#FFFFFF",
            FontSize = 10,
            FontFamily = new FontFamily("Consolas"),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = "クリックでHEXコードをコピー"
        };
        BindForeground(_hexText, TextBlock.ForegroundProperty, picker);
        _hexText.MouseLeftButtonDown += (_, e) =>
        {
            CopyHex();
            e.Handled = true;
        };

        var copyBtn = CreateMiniChip("C", "HEXコードをクリップボードにコピー", picker, CopyHex);
        var pasteBtn = CreateMiniChip("V", "クリップボードのHEX / RGBコードを適用", picker, PasteHex);

        hexPanel.Children.Add(_hexText);
        hexPanel.Children.Add(copyBtn);
        hexPanel.Children.Add(pasteBtn);
        Grid.SetColumn(hexPanel, 1);
        row1.Children.Add(hexPanel);

        // Contrast indicator
        _contrastPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };

        _contrastRefSwatch = new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(180, 128, 128, 128)),
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand,
            ToolTip = "コントラスト比較色\n左クリック: 白/黒を切替\n右クリック: 現在の色を比較色にセット"
        };
        _contrastRefSwatch.MouseLeftButtonDown += (_, e) =>
        {
            var next = _contrastRefColor == Colors.White ? Colors.Black : Colors.White;
            SetContrastReference(next, save: true);
            e.Handled = true;
        };
        _contrastRefSwatch.MouseRightButtonDown += (_, e) =>
        {
            SetContrastReference(GetCurrentColor(), save: true);
            e.Handled = true;
        };

        _contrastText = new TextBlock
        {
            Text = "1.0:1",
            FontSize = 10,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "WCAG コントラスト比（AA: 4.5以上 / AAA: 7.0以上）"
        };
        BindForeground(_contrastText, TextBlock.ForegroundProperty, picker);

        _contrastPanel.Children.Add(_contrastRefSwatch);
        _contrastPanel.Children.Add(_contrastText);
        Grid.SetColumn(_contrastPanel, 3);
        row1.Children.Add(_contrastPanel);

        Children.Add(row1);

        // --- Row 2: Lightness / Saturation Variations Strip ---
        _variationsGrid = new Grid { Height = 14 };
        for (int i = 0; i < 7; i++)
            _variationsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Children.Add(_variationsGrid);

        ApplySettings(ColorPickerPlusSettings.Default);
        RefreshAll();
    }

    public void CaptureBeforeColor()
    {
        _beforeColor = GetCurrentColor();
        _hasCapturedBefore = true;
        _beforeSwatch.Background = new SolidColorBrush(_beforeColor);
        _beforeSwatch.ToolTip = $"変更前: {ColorMath.ToHex(_beforeColor)}（クリックで元に戻す）";
    }

    public void ApplySettings(ColorPickerPlusSettings settings)
    {
        Visibility = settings.ShowAssistantBar ? Visibility.Visible : Visibility.Collapsed;
        _variationsGrid.Visibility = settings.ShowVariationsBar ? Visibility.Visible : Visibility.Collapsed;
        _contrastPanel.Visibility = settings.ShowContrastInfo ? Visibility.Visible : Visibility.Collapsed;

        if (ColorMath.TryParseHex(settings.ContrastReferenceHex, out var refColor))
            SetContrastReference(refColor, save: false);
    }

    private void SetContrastReference(Color c, bool save)
    {
        _contrastRefColor = c;
        _contrastRefSwatch.Background = new SolidColorBrush(c);
        if (save)
            ColorPickerPlusSettings.Default.ContrastReferenceHex = ColorMath.ToHex(c);
        UpdateContrast(GetCurrentColor());
    }

    private static void OnHsvChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorAssistantBar bar)
            bar.RefreshAll();
    }

    private Color GetCurrentColor() =>
        ColorMath.HsvToColor(ColorMath.HByteToDeg(H), ColorMath.ByteToUnit(S), ColorMath.ByteToUnit(V));

    private void RefreshAll()
    {
        var current = GetCurrentColor();
        if (!_hasCapturedBefore)
        {
            _beforeColor = current;
            _beforeSwatch.Background = new SolidColorBrush(current);
        }

        _afterSwatch.Background = new SolidColorBrush(current);
        _hexText.Text = ColorMath.ToHex(current);
        UpdateContrast(current);
        UpdateVariations();
    }

    private void UpdateContrast(Color current)
    {
        double ratio = ColorMath.ContrastRatio(current, _contrastRefColor);
        string rating = ColorMath.GetWcagRating(ratio);
        _contrastText.Text = $"{ratio:F1}:1 {rating}";
    }

    private void UpdateVariations()
    {
        _variationsGrid.Children.Clear();
        var variations = ColorMath.GenerateVariations(
            ColorMath.HByteToDeg(H),
            ColorMath.ByteToUnit(S),
            ColorMath.ByteToUnit(V));

        for (int i = 0; i < variations.Count && i < 7; i++)
        {
            var (label, color) = variations[i];
            var cell = new Border
            {
                Background = new SolidColorBrush(color),
                BorderThickness = new Thickness(0.5),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(2),
                Cursor = Cursors.Hand,
                ToolTip = $"{label} ({ColorMath.ToHex(color)})"
            };
            var captured = color;
            cell.MouseLeftButtonDown += (_, e) =>
            {
                _applyColor(captured);
                e.Handled = true;
            };
            Grid.SetColumn(cell, i);
            _variationsGrid.Children.Add(cell);
        }
    }

    private void CopyHex()
    {
        try
        {
            Clipboard.SetText(ColorMath.ToHex(GetCurrentColor()));
        }
        catch
        {
        }
    }

    private void PasteHex()
    {
        try
        {
            if (Clipboard.ContainsText() && ColorMath.TryParseHex(Clipboard.GetText(), out var color))
            {
                _applyColor(color);
            }
        }
        catch
        {
        }
    }

    private static Border CreateMiniChip(string text, string tooltip, Control picker, Action onClick)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 9,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        BindForeground(tb, TextBlock.ForegroundProperty, picker);

        var border = new Border
        {
            Width = 15,
            Height = 15,
            Margin = new Thickness(3, 0, 0, 0),
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Opacity = 0.85,
            Child = tb
        };
        BindForeground(border, Border.BorderBrushProperty, picker);
        border.MouseLeftButtonDown += (_, e) =>
        {
            onClick();
            e.Handled = true;
        };
        return border;
    }

    private static void BindForeground(FrameworkElement target, DependencyProperty property, Control picker)
    {
        target.SetBinding(property, new Binding(nameof(Control.Foreground)) { Source = picker, Mode = BindingMode.OneWay });
    }
}
