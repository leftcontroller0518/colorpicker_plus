using HarmonyLib;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Test94.Controls;
using Test94.Settings;
using Test94.Utils;
using YukkuriMovieMaker.Controls;

namespace Test94;

[HarmonyPatch(typeof(ColorPicker), "OnApplyTemplate")]
internal class ColorPickerPatch
{
    private const string InjectedTag = "ColorWheelTabBar";
    private const double TabBarHeight = 22.0;
    private const double AssistantBarFullHeight = 40.0;
    private const double AssistantBarCompactHeight = 24.0;

    private static readonly ConditionalWeakTable<ColorPicker, WheelState> States = new();
    private static readonly List<WeakReference<WheelState>> LiveStates = new();
    private static bool settingsHooked;

    private static readonly MethodInfo? SliderValueChangedMethod =
        typeof(ColorPicker).GetMethod("Slider_ValueChanged", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo? MainHSliderField =
        typeof(ColorPicker).GetField("mainHSlider", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo? PopupField =
        typeof(ColorPicker).GetField("popup", BindingFlags.Instance | BindingFlags.NonPublic);

    private sealed class WheelState
    {
        public Grid? InnerGrid;
        public double OriginalGridHeight = double.NaN;
        public FrameworkElement? BackgroundOwner;

        public TriangleColorWheel? TriangleWheel;
        public Border? TriangleContainer;

        public HsvColorWheel? SquareWheel;
        public Border? SquareContainer;

        public OkhsvColorWheel? OkhsvWheel;
        public Border? OkhsvContainer;

        public ColorMixerPanel? MixerPanel;
        public Border? MixerContainer;

        public CustomPalettePanel? PalettePanel;
        public Border? PaletteContainer;

        public ColorAssistantBar? AssistantBar;
        public Border[] Tabs = Array.Empty<Border>();
        public int ActiveTab;
    }

    private static void Postfix(ColorPicker __instance)
    {
        try
        {
            HookSettings();
            InjectWheelUi(__instance);
        }
        catch
        {
        }
    }

    private static void HookSettings()
    {
        if (settingsHooked)
            return;

        settingsHooked = true;
        ColorPickerPlusSettings.Default.PropertyChanged += OnSettingsPropertyChanged;
    }

    private static void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        var app = Application.Current;
        if (app == null)
            return;

        void ApplyAll()
        {
            var settings = ColorPickerPlusSettings.Default;
            for (var i = LiveStates.Count - 1; i >= 0; i--)
            {
                if (!LiveStates[i].TryGetTarget(out var state))
                {
                    LiveStates.RemoveAt(i);
                    continue;
                }

                ApplySettings(state, settings);
            }
        }

        if (app.Dispatcher.CheckAccess())
            ApplyAll();
        else
            app.Dispatcher.BeginInvoke((Action)ApplyAll);
    }

    private static void InjectWheelUi(ColorPicker picker)
    {
        if (PopupField?.GetValue(picker) is not Popup popup || popup.Child is not Grid shadowGrid)
            return;

        var innerGrid = FindInnerGrid(shadowGrid);
        if (innerGrid == null || IsAlreadyInjected(innerGrid))
            return;

        var backgroundOwner = FindThemedBackgroundOwner(shadowGrid, innerGrid);
        double originalHeight = innerGrid.Height;

        // Top row for tab bar
        innerGrid.RowDefinitions.Insert(0, new RowDefinition { Height = GridLength.Auto });

        foreach (UIElement child in innerGrid.Children)
            Grid.SetRow(child, Grid.GetRow(child) + 1);

        // Bottom row for assistant bar
        int bottomRowIndex = innerGrid.RowDefinitions.Count;
        innerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        void NotifyValueChanged()
        {
            try
            {
                if ((bool)picker.GetValue(ColorPicker.IsValueChangingProperty))
                    return;

                var mainHSlider = MainHSliderField?.GetValue(picker);
                if (mainHSlider != null && SliderValueChangedMethod != null)
                    SliderValueChangedMethod.Invoke(picker, new object[] { mainHSlider, EventArgs.Empty });
            }
            catch
            {
            }
        }

        Color GetCurrentColor() =>
            ColorMath.HsvToColor(
                ColorMath.HByteToDeg(picker.H),
                ColorMath.ByteToUnit(picker.S),
                ColorMath.ByteToUnit(picker.V));

        void ApplyRgbColor(Color color)
        {
            var (h, s, v) = ColorMath.ColorToHsvBytes(color);
            picker.H = h;
            picker.S = s;
            picker.V = v;
            NotifyValueChanged();
        }

        var triangleWheel = CreateTriangleWheel(picker, NotifyValueChanged);
        var squareWheel = CreateSquareWheel(picker, NotifyValueChanged);
        var okhsvWheel = CreateOkhsvWheel(picker, NotifyValueChanged);
        var mixerPanel = new ColorMixerPanel(GetCurrentColor, ApplyRgbColor, picker);
        var palettePanel = new CustomPalettePanel(GetCurrentColor, ApplyRgbColor, picker);

        var triangleContainer = CreateWheelContainer(triangleWheel, backgroundOwner);
        var squareContainer = CreateWheelContainer(squareWheel, backgroundOwner);
        var okhsvContainer = CreateWheelContainer(okhsvWheel, backgroundOwner);
        var mixerContainer = CreateWheelContainer(mixerPanel, backgroundOwner);
        var paletteContainer = CreateWheelContainer(palettePanel, backgroundOwner);

        innerGrid.Children.Add(triangleContainer);
        innerGrid.Children.Add(squareContainer);
        innerGrid.Children.Add(okhsvContainer);
        innerGrid.Children.Add(mixerContainer);
        innerGrid.Children.Add(paletteContainer);

        // Assistant Bar
        var assistantBar = new ColorAssistantBar(ApplyRgbColor, picker);
        BindWheel(assistantBar, ColorAssistantBar.HProperty, nameof(ColorPicker.H), picker, BindingMode.OneWay);
        BindWheel(assistantBar, ColorAssistantBar.SProperty, nameof(ColorPicker.S), picker, BindingMode.OneWay);
        BindWheel(assistantBar, ColorAssistantBar.VProperty, nameof(ColorPicker.V), picker, BindingMode.OneWay);

        Grid.SetRow(assistantBar, bottomRowIndex);
        Grid.SetColumn(assistantBar, 0);
        Grid.SetColumnSpan(assistantBar, Math.Max(innerGrid.ColumnDefinitions.Count, 3));
        innerGrid.Children.Add(assistantBar);

        popup.Opened += (_, _) => assistantBar.CaptureBeforeColor();

        var state = States.GetOrCreateValue(picker);
        state.InnerGrid = innerGrid;
        state.OriginalGridHeight = originalHeight;
        state.BackgroundOwner = backgroundOwner;
        state.TriangleWheel = triangleWheel;
        state.TriangleContainer = triangleContainer;
        state.SquareWheel = squareWheel;
        state.SquareContainer = squareContainer;
        state.OkhsvWheel = okhsvWheel;
        state.OkhsvContainer = okhsvContainer;
        state.MixerPanel = mixerPanel;
        state.MixerContainer = mixerContainer;
        state.PalettePanel = palettePanel;
        state.PaletteContainer = paletteContainer;
        state.AssistantBar = assistantBar;

        var tab0 = CreateTabButton("標準", true, backgroundOwner, picker);
        var tab1 = CreateTabButton("三角", false, backgroundOwner, picker);
        var tab2 = CreateTabButton("四角", false, backgroundOwner, picker);
        var tab3 = CreateTabButton("OKHSV", false, backgroundOwner, picker);
        var tab4 = CreateTabButton("混色", false, backgroundOwner, picker);
        var tab5 = CreateTabButton("パレット", false, backgroundOwner, picker);
        state.Tabs = new[] { tab0, tab1, tab2, tab3, tab4, tab5 };

        for (int i = 0; i < state.Tabs.Length; i++)
        {
            int index = i;
            state.Tabs[i].MouseLeftButtonDown += (_, e) =>
            {
                SwitchTab(state, index, saveToSettings: true);
                e.Handled = true;
            };
        }

        var tabBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Height = TabBarHeight,
            Tag = InjectedTag
        };
        foreach (var t in state.Tabs)
            tabBar.Children.Add(t);

        Grid.SetRow(tabBar, 0);
        Grid.SetColumn(tabBar, 0);
        Grid.SetColumnSpan(tabBar, Math.Max(innerGrid.ColumnDefinitions.Count, 3));
        innerGrid.Children.Add(tabBar);

        LiveStates.Add(new WeakReference<WheelState>(state));

        var settings = ColorPickerPlusSettings.Default;
        ApplySettings(state, settings);

        int initialTab = settings.RememberLastTab ? settings.LastActiveTab : 0;
        if (!IsTabVisible(initialTab, settings))
            initialTab = 0;
        SwitchTab(state, initialTab, saveToSettings: false);
    }

    private static bool IsTabVisible(int index, ColorPickerPlusSettings s) => index switch
    {
        0 => true,
        1 => s.ShowTriangleTab,
        2 => s.ShowSquareTab,
        3 => s.ShowOkhsvTab,
        4 => s.ShowMixerTab,
        5 => s.ShowPaletteTab,
        _ => false
    };

    private static void SwitchTab(WheelState state, int index, bool saveToSettings)
    {
        state.ActiveTab = index;
        SetTabActive(state.Tabs, index, state.BackgroundOwner);

        if (state.TriangleContainer != null)
            state.TriangleContainer.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (state.SquareContainer != null)
            state.SquareContainer.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (state.OkhsvContainer != null)
            state.OkhsvContainer.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (state.MixerContainer != null)
            state.MixerContainer.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;
        if (state.PaletteContainer != null)
            state.PaletteContainer.Visibility = index == 5 ? Visibility.Visible : Visibility.Collapsed;

        switch (index)
        {
            case 1: state.TriangleWheel?.EnsureInitialized(); break;
            case 2: state.SquareWheel?.EnsureInitialized(); break;
            case 3: state.OkhsvWheel?.EnsureInitialized(); break;
            case 4: state.MixerPanel?.LoadFromSettings(ColorPickerPlusSettings.Default); break;
            case 5: state.PalettePanel?.RefreshGroups(); break;
        }

        if (saveToSettings && ColorPickerPlusSettings.Default.RememberLastTab)
            ColorPickerPlusSettings.Default.LastActiveTab = index;
    }

    private static Grid? FindInnerGrid(Grid shadowGrid)
    {
        foreach (UIElement child in shadowGrid.Children)
        {
            if (child is Grid grid && grid.ColumnDefinitions.Count >= 3)
                return grid;
        }
        return null;
    }

    private static bool IsAlreadyInjected(Grid innerGrid)
    {
        foreach (UIElement child in innerGrid.Children)
        {
            if (child is FrameworkElement { Tag: string tag } && tag == InjectedTag)
                return true;
        }
        return false;
    }

    private static TriangleColorWheel CreateTriangleWheel(ColorPicker picker, Action notifyValueChanged)
    {
        var wheel = new TriangleColorWheel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        BindWheel(wheel, TriangleColorWheel.HProperty, nameof(ColorPicker.H), picker);
        BindWheel(wheel, TriangleColorWheel.SProperty, nameof(ColorPicker.S), picker);
        BindWheel(wheel, TriangleColorWheel.VProperty, nameof(ColorPicker.V), picker);
        wheel.OnColorChanged = (_, _, _) => notifyValueChanged();

        wheel.OnTrackingRotationChanged += v => ColorPickerPlusSettings.Default.TriangleTrackingRotationEnabled = v;
        wheel.OnFixedAngleEnabledChanged += v => ColorPickerPlusSettings.Default.TriangleFixedAngleEnabled = v;
        wheel.OnFixedAngleChanged += v => ColorPickerPlusSettings.Default.TriangleFixedAngle = v;
        wheel.OnHueOffsetChanged += v => ColorPickerPlusSettings.Default.HueOffset = v;
        wheel.OnHarmonyModeChanged += v => ColorPickerPlusSettings.Default.HarmonyMode = v;

        return wheel;
    }

    private static HsvColorWheel CreateSquareWheel(ColorPicker picker, Action notifyValueChanged)
    {
        var wheel = new HsvColorWheel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        BindWheel(wheel, HsvColorWheel.HProperty, nameof(ColorPicker.H), picker);
        BindWheel(wheel, HsvColorWheel.SProperty, nameof(ColorPicker.S), picker);
        BindWheel(wheel, HsvColorWheel.VProperty, nameof(ColorPicker.V), picker);
        wheel.OnColorChanged = (_, _, _) => notifyValueChanged();
        wheel.SetMode(WheelMode.Square);

        wheel.OnTrackingRotationChanged += v => ColorPickerPlusSettings.Default.SquareTrackingRotationEnabled = v;
        wheel.OnFixedAngleEnabledChanged += v => ColorPickerPlusSettings.Default.SquareFixedAngleEnabled = v;
        wheel.OnFixedAngleChanged += v => ColorPickerPlusSettings.Default.SquareFixedAngle = v;
        wheel.OnHueOffsetChanged += v => ColorPickerPlusSettings.Default.HueOffset = v;
        wheel.OnHarmonyModeChanged += v => ColorPickerPlusSettings.Default.HarmonyMode = v;

        return wheel;
    }

    private static OkhsvColorWheel CreateOkhsvWheel(ColorPicker picker, Action notifyValueChanged)
    {
        var wheel = new OkhsvColorWheel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        BindWheel(wheel, OkhsvColorWheel.HProperty, nameof(ColorPicker.H), picker);
        BindWheel(wheel, OkhsvColorWheel.SProperty, nameof(ColorPicker.S), picker);
        BindWheel(wheel, OkhsvColorWheel.VProperty, nameof(ColorPicker.V), picker);
        wheel.OnColorChanged = (_, _, _) => notifyValueChanged();

        wheel.OnHueOffsetChanged += v => ColorPickerPlusSettings.Default.HueOffset = v;
        wheel.OnHarmonyModeChanged += v => ColorPickerPlusSettings.Default.HarmonyMode = v;

        return wheel;
    }

    private static void BindWheel(
        FrameworkElement target,
        DependencyProperty property,
        string path,
        ColorPicker picker,
        BindingMode mode = BindingMode.TwoWay)
    {
        target.SetBinding(property, new Binding(path) { Source = picker, Mode = mode });
    }

    private static Border CreateWheelContainer(UIElement wheel, FrameworkElement? backgroundOwner)
    {
        var container = new Border
        {
            Child = wheel,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed
        };

        BindBackground(container, Border.BackgroundProperty, backgroundOwner);

        Grid.SetRow(container, 1);
        Grid.SetColumn(container, 0);
        Panel.SetZIndex(container, 10);
        return container;
    }

    private static FrameworkElement? FindThemedBackgroundOwner(Grid shadowGrid, Grid innerGrid)
    {
        if (HasOwnBackground(shadowGrid))
            return shadowGrid;

        foreach (UIElement child in shadowGrid.Children)
        {
            if (ReferenceEquals(child, innerGrid))
                continue;

            if (child is FrameworkElement candidate && HasOwnBackground(candidate))
                return candidate;
        }

        return null;
    }

    private static bool HasOwnBackground(DependencyObject element) => element switch
    {
        Panel panel => panel.Background != null,
        Control control => control.Background != null,
        Border border => border.Background != null,
        _ => false
    };

    private static void BindBackground(FrameworkElement target, DependencyProperty property, FrameworkElement? owner)
    {
        BindingOperations.ClearBinding(target, property);

        if (owner != null)
        {
            target.SetBinding(property, new Binding("Background") { Source = owner, Mode = BindingMode.OneWay });
            return;
        }

        target.SetValue(property, FallbackThemeBackgroundBrush());
    }

    private static void SetTransparentBackground(FrameworkElement target, DependencyProperty property)
    {
        BindingOperations.ClearBinding(target, property);
        target.SetValue(property, Brushes.Transparent);
    }

    private static void BindToPickerForeground(FrameworkElement target, DependencyProperty property, Control picker)
    {
        target.SetBinding(property, new Binding(nameof(Control.Foreground)) { Source = picker, Mode = BindingMode.OneWay });
    }

    private static Brush FallbackThemeBackgroundBrush()
    {
        var app = Application.Current;
        if (app != null)
        {
            try
            {
                if (app.TryFindResource("Color850") is Color themeColor)
                    return new SolidColorBrush(themeColor);

                if (app.TryFindResource(SystemColors.ControlBrushKey) is Brush controlBrush)
                    return controlBrush;
            }
            catch
            {
            }
        }

        return SystemColors.ControlBrush;
    }

    private static void ApplySettings(WheelState state, ColorPickerPlusSettings settings)
    {
        state.TriangleWheel?.ApplySettings(settings);
        state.SquareWheel?.ApplySettings(settings);
        state.OkhsvWheel?.ApplySettings(settings);
        state.AssistantBar?.ApplySettings(settings);

        // Update tab visibility
        if (state.Tabs.Length >= 6)
        {
            state.Tabs[1].Visibility = settings.ShowTriangleTab ? Visibility.Visible : Visibility.Collapsed;
            state.Tabs[2].Visibility = settings.ShowSquareTab ? Visibility.Visible : Visibility.Collapsed;
            state.Tabs[3].Visibility = settings.ShowOkhsvTab ? Visibility.Visible : Visibility.Collapsed;
            state.Tabs[4].Visibility = settings.ShowMixerTab ? Visibility.Visible : Visibility.Collapsed;
            state.Tabs[5].Visibility = settings.ShowPaletteTab ? Visibility.Visible : Visibility.Collapsed;

            if (!IsTabVisible(state.ActiveTab, settings))
                SwitchTab(state, 0, saveToSettings: false);
        }

        // Update grid height if YMM4 originally fixed it
        if (state.InnerGrid != null && !double.IsNaN(state.OriginalGridHeight))
        {
            double extra = TabBarHeight;
            if (settings.ShowAssistantBar)
                extra += settings.ShowVariationsBar ? AssistantBarFullHeight : AssistantBarCompactHeight;
            state.InnerGrid.Height = state.OriginalGridHeight + extra;
        }
    }

    private static Border CreateTabButton(string text, bool isActive, FrameworkElement? backgroundOwner, Control picker)
    {
        var textBlock = new TextBlock
        {
            Text = text,
            FontSize = 10.5,
            FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        BindToPickerForeground(textBlock, TextBlock.ForegroundProperty, picker);

        var button = new Border
        {
            BorderThickness = new Thickness(1, 1, 1, isActive ? 0 : 1),
            CornerRadius = new CornerRadius(3, 3, 0, 0),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 1, 0),
            Cursor = Cursors.Hand,
            Opacity = isActive ? 1.0 : 0.65,
            Child = textBlock
        };
        BindToPickerForeground(button, Border.BorderBrushProperty, picker);

        if (isActive)
            BindBackground(button, Border.BackgroundProperty, backgroundOwner);
        else
            SetTransparentBackground(button, Border.BackgroundProperty);

        return button;
    }

    private static void SetTabActive(Border[] tabs, int activeIndex, FrameworkElement? backgroundOwner)
    {
        for (var i = 0; i < tabs.Length; i++)
        {
            var tab = tabs[i];
            var active = i == activeIndex;

            tab.BorderThickness = new Thickness(1, 1, 1, active ? 0 : 1);
            tab.Opacity = active ? 1.0 : 0.65;

            if (active)
                BindBackground(tab, Border.BackgroundProperty, backgroundOwner);
            else
                SetTransparentBackground(tab, Border.BackgroundProperty);

            if (tab.Child is TextBlock textBlock)
                textBlock.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }
}
