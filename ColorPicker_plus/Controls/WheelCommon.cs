using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Test94.Utils;

namespace Test94.Controls;

internal sealed class HarmonyOverlay
{
    private readonly List<Line> _lines = new();
    private readonly List<Ellipse> _shadows = new();
    private readonly List<Ellipse> _dots = new();
    private readonly List<(Point Pos, double HueDeg)> _targets = new();

    public void Update(
        Canvas canvas,
        double cx,
        double cy,
        double ringMidR,
        double baseHueDeg,
        double hueOffsetDeg,
        HarmonyMode mode,
        Func<double, Color> hueToColor)
    {
        Clear(canvas);
        if (mode == HarmonyMode.None)
            return;

        var offsets = ColorMath.GetHarmonyOffsets(mode);
        if (offsets.Length == 0)
            return;

        double baseRad = (baseHueDeg + hueOffsetDeg) * Math.PI / 180.0;
        var basePos = new Point(cx + Math.Cos(baseRad) * ringMidR, cy + Math.Sin(baseRad) * ringMidR);

        foreach (var offset in offsets)
        {
            double targetHue = ColorMath.NormalizeHue(baseHueDeg + offset);
            double rad = (targetHue + hueOffsetDeg) * Math.PI / 180.0;
            var pos = new Point(cx + Math.Cos(rad) * ringMidR, cy + Math.Sin(rad) * ringMidR);

            var line = new Line
            {
                X1 = basePos.X,
                Y1 = basePos.Y,
                X2 = pos.X,
                Y2 = pos.Y,
                Stroke = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 2, 2 },
                IsHitTestVisible = false
            };
            canvas.Children.Add(line);
            _lines.Add(line);

            var shadow = new Ellipse
            {
                Width = 12,
                Height = 12,
                Stroke = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                StrokeThickness = 2,
                Fill = Brushes.Transparent,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(shadow, pos.X - 6);
            Canvas.SetTop(shadow, pos.Y - 6);
            canvas.Children.Add(shadow);
            _shadows.Add(shadow);

            var dot = new Ellipse
            {
                Width = 10,
                Height = 10,
                Stroke = Brushes.White,
                StrokeThickness = 1.5,
                Fill = new SolidColorBrush(hueToColor(targetHue)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(dot, pos.X - 5);
            Canvas.SetTop(dot, pos.Y - 5);
            canvas.Children.Add(dot);
            _dots.Add(dot);

            _targets.Add((pos, targetHue));
        }
    }

    public bool TryHitTest(Point p, out double targetHueDeg)
    {
        foreach (var (pos, hue) in _targets)
        {
            if ((p - pos).Length <= 9.0)
            {
                targetHueDeg = hue;
                return true;
            }
        }
        targetHueDeg = 0;
        return false;
    }

    public void Clear(Canvas canvas)
    {
        foreach (var l in _lines) canvas.Children.Remove(l);
        foreach (var s in _shadows) canvas.Children.Remove(s);
        foreach (var d in _dots) canvas.Children.Remove(d);
        _lines.Clear();
        _shadows.Clear();
        _dots.Clear();
        _targets.Clear();
    }
}

internal static class WheelContextMenuBuilder
{
    public static void PopulateHueOffsets(ContextMenu menu, Action<double> onSelectOffset)
    {
        AddPreset(menu, "赤=右（ibisPaint / MediBang）", 0, onSelectOffset);
        AddPreset(menu, "赤=上（PaintShop Pro）", -90, onSelectOffset);
        AddPreset(menu, "赤=左（Krita）", 180, onSelectOffset);
        AddPreset(menu, "CLIP STUDIO PAINT（5π/6）", -150, onSelectOffset);
    }

    public static void PopulateHarmonySubmenu(
        ContextMenu menu,
        Func<HarmonyMode> getCurrentMode,
        Action<HarmonyMode> onSelectMode)
    {
        var harmonyRoot = new MenuItem { Header = "配色ガイド（ハーモニー）" };
        var items = new List<(HarmonyMode Mode, MenuItem Item)>();

        foreach (HarmonyMode mode in Enum.GetValues(typeof(HarmonyMode)))
        {
            var item = new MenuItem
            {
                Header = ColorMath.GetHarmonyDisplayName(mode),
                IsCheckable = true
            };
            var captured = mode;
            item.Click += (_, _) => onSelectMode(captured);
            harmonyRoot.Items.Add(item);
            items.Add((captured, item));
        }

        menu.Opened += (_, _) =>
        {
            var cur = getCurrentMode();
            foreach (var (mode, item) in items)
                item.IsChecked = mode == cur;
        };

        menu.Items.Add(harmonyRoot);
    }

    private static void AddPreset(ContextMenu menu, string header, double offset, Action<double> onSelect)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => onSelect(offset);
        menu.Items.Add(item);
    }

    public static bool IsShiftDown => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
    public static bool IsCtrlDown => (Keyboard.Modifiers & ModifierKeys.Control) != 0;
}
