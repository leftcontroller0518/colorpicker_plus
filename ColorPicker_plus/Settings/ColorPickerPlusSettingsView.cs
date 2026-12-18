using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Test94.Utils;

namespace Test94.Settings;

public class ColorPickerPlusSettingsView : UserControl
{
    public ColorPickerPlusSettingsView()
    {
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Margin = new Thickness(4),
                Children =
                {
                    CreateGeneralSection(),
                    CreateTabsSection(),
                    CreateAssistantSection(),
                    CreateWheelSection(
                        "三角形ホイール",
                        nameof(ColorPickerPlusSettings.TriangleTrackingRotationEnabled),
                        nameof(ColorPickerPlusSettings.TriangleFixedAngleEnabled)),
                    CreateWheelSection(
                        "四角形ホイール",
                        nameof(ColorPickerPlusSettings.SquareTrackingRotationEnabled),
                        nameof(ColorPickerPlusSettings.SquareFixedAngleEnabled)),
                    CreateShortcutHelpSection()
                }
            }
        };
    }

    private static Expander CreateGeneralSection()
    {
        var harmonyItems = new List<KeyValuePair<HarmonyMode, string>>();
        foreach (HarmonyMode mode in Enum.GetValues(typeof(HarmonyMode)))
            harmonyItems.Add(new KeyValuePair<HarmonyMode, string>(mode, ColorMath.GetHarmonyDisplayName(mode)));

        var hueOffsetItems = new List<KeyValuePair<double, string>>
        {
            new(0.0, "赤=右（ibisPaint / MediBang）"),
            new(-90.0, "赤=上（PaintShop Pro）"),
            new(180.0, "赤=左（Krita）"),
            new(-150.0, "CLIP STUDIO PAINT（5π/6）")
        };

        return new Expander
        {
            Header = "全般・永続化",
            IsExpanded = true,
            Margin = new Thickness(0, 0, 0, 6),
            Content = new StackPanel
            {
                Children =
                {
                    CreateCheckRow("最後に開いたタブを記憶（再起動後も復元）", nameof(ColorPickerPlusSettings.RememberLastTab)),
                    CreateComboRow("配色ガイド（ハーモニー）", nameof(ColorPickerPlusSettings.HarmonyMode), harmonyItems),
                    CreateComboRow("色相リングの配置プリセット", nameof(ColorPickerPlusSettings.HueOffset), hueOffsetItems),
                    CreateSliderRow("ホイール表示倍率", nameof(ColorPickerPlusSettings.WheelScale), 0.85, 1.35, 0.05)
                }
            }
        };
    }

    private static Expander CreateTabsSection()
    {
        return new Expander
        {
            Header = "表示するタブ",
            IsExpanded = true,
            Margin = new Thickness(0, 0, 0, 6),
            Content = new StackPanel
            {
                Children =
                {
                    CreateCheckRow("三角形ホイール", nameof(ColorPickerPlusSettings.ShowTriangleTab)),
                    CreateCheckRow("四角形ホイール", nameof(ColorPickerPlusSettings.ShowSquareTab)),
                    CreateCheckRow("OKHSV（知覚均等）ホイール", nameof(ColorPickerPlusSettings.ShowOkhsvTab)),
                    CreateCheckRow("混色（中間色ミキサー）", nameof(ColorPickerPlusSettings.ShowMixerTab)),
                    CreateCheckRow("カスタムパレット", nameof(ColorPickerPlusSettings.ShowPaletteTab))
                }
            }
        };
    }

    private static Expander CreateAssistantSection()
    {
        return new Expander
        {
            Header = "下部アシスタントバー",
            IsExpanded = true,
            Margin = new Thickness(0, 0, 0, 6),
            Content = new StackPanel
            {
                Children =
                {
                    CreateCheckRow("アシスタントバーを表示（Before/After・HEXコピー/貼付）", nameof(ColorPickerPlusSettings.ShowAssistantBar)),
                    CreateCheckRow("明暗・彩度バリエーション帯を表示", nameof(ColorPickerPlusSettings.ShowVariationsBar)),
                    CreateCheckRow("コントラスト比（WCAG）を表示", nameof(ColorPickerPlusSettings.ShowContrastInfo))
                }
            }
        };
    }

    private static Expander CreateWheelSection(
        string header,
        string trackingProperty,
        string fixedEnabledProperty)
    {
        return new Expander
        {
            Header = header,
            IsExpanded = false,
            Margin = new Thickness(0, 0, 0, 6),
            Content = new StackPanel
            {
                Children =
                {
                    CreateCheckRow("追尾回転", trackingProperty),
                    CreateCheckRow("任意の角度で固定", fixedEnabledProperty),
                    new TextBlock
                    {
                        Text = "※ホイール上を右クリックドラッグで固定角度を操作できます",
                        FontSize = 10,
                        Margin = new Thickness(12, 0, 0, 6),
                        Opacity = 0.65
                    }
                }
            }
        };
    }

    private static Expander CreateShortcutHelpSection()
    {
        return new Expander
        {
            Header = "ショートカット操作ガイド",
            IsExpanded = false,
            Margin = new Thickness(0, 0, 0, 6),
            Content = new TextBlock
            {
                Text =
                    "・Shift + ドラッグ：色相を15°刻みにスナップ / SVを水平・垂直ロック\n" +
                    "・Ctrl + ドラッグ：微調整モード（1/4感度）\n" +
                    "・マウスホイール：リング上で色相回転 / 内側で明度調整（Shift併用で彩度）\n" +
                    "・配色ガイドのマーカーをクリック：その配色へジャンプ\n" +
                    "・下部バー左の変更前スウォッチをクリック：開いた時の色に戻す",
                FontSize = 11,
                Margin = new Thickness(10, 4, 10, 8),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.85
            }
        };
    }

    private static Grid CreateCheckRow(string label, string property)
    {
        var grid = CreateRowGrid();
        grid.Children.Add(new Label { Content = label });

        var checkBox = new CheckBox
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        checkBox.SetBinding(CheckBox.IsCheckedProperty, new Binding(property)
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        Grid.SetColumn(checkBox, 1);
        grid.Children.Add(checkBox);

        return grid;
    }

    private static Grid CreateComboRow<T>(string label, string property, IEnumerable<KeyValuePair<T, string>> items)
    {
        var grid = CreateRowGrid();
        grid.Children.Add(new Label { Content = label });

        var combo = new ComboBox
        {
            ItemsSource = items,
            DisplayMemberPath = "Value",
            SelectedValuePath = "Key",
            Width = 190,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        combo.SetBinding(ComboBox.SelectedValueProperty, new Binding(property)
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        Grid.SetColumn(combo, 1);
        grid.Children.Add(combo);

        return grid;
    }

    private static Grid CreateSliderRow(string label, string property, double min, double max, double tick)
    {
        var grid = CreateRowGrid();
        grid.Children.Add(new Label { Content = label });

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            TickFrequency = tick,
            IsSnapToTickEnabled = true,
            Width = 140,
            VerticalAlignment = VerticalAlignment.Center
        };
        slider.SetBinding(Slider.ValueProperty, new Binding(property)
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });

        var valueText = new TextBlock
        {
            Width = 42,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };
        valueText.SetBinding(TextBlock.TextProperty, new Binding(property)
        {
            StringFormat = "P0"
        });

        panel.Children.Add(slider);
        panel.Children.Add(valueText);
        Grid.SetColumn(panel, 1);
        grid.Children.Add(panel);

        return grid;
    }

    private static Grid CreateRowGrid()
    {
        return new Grid
        {
            Margin = new Thickness(0, 3, 0, 3),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };
    }
}
