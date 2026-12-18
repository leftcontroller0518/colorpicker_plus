using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Test94.Settings;
using Test94.Utils;

namespace Test94.Controls;

/// <summary>
/// Custom palette manager tab supporting named groups (e.g. per-character/series),
/// quick add/apply/rename/delete, and JSON import/export.
/// </summary>
public class CustomPalettePanel : Grid
{
    private readonly Func<Color> _getCurrentColor;
    private readonly Action<Color> _applyColor;
    private readonly Control _picker;

    private readonly ComboBox _groupCombo;
    private readonly WrapPanel _swatchPanel;
    private bool _rebuilding;

    public CustomPalettePanel(Func<Color> getCurrentColor, Action<Color> applyColor, Control picker)
    {
        _getCurrentColor = getCurrentColor;
        _applyColor = applyColor;
        _picker = picker;

        Width = 156;
        Height = 152;
        Margin = new Thickness(2);

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Top bar: group selector + add/remove group
        var topBar = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _groupCombo = new ComboBox
        {
            FontSize = 10,
            Height = 20,
            Padding = new Thickness(4, 1, 4, 1)
        };
        _groupCombo.SelectionChanged += (_, _) =>
        {
            if (!_rebuilding) RenderSwatches();
        };

        var addGroupBtn = CreateMiniButton("+", "新しいグループを作成", OnAddGroup);
        var delGroupBtn = CreateMiniButton("×", "選択中のグループを削除", OnDeleteGroup);

        Grid.SetColumn(_groupCombo, 0);
        Grid.SetColumn(addGroupBtn, 1);
        Grid.SetColumn(delGroupBtn, 2);
        topBar.Children.Add(_groupCombo);
        topBar.Children.Add(addGroupBtn);
        topBar.Children.Add(delGroupBtn);
        Grid.SetRow(topBar, 0);
        Children.Add(topBar);

        // Middle: scrollable swatches
        _swatchPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _swatchPanel
        };
        Grid.SetRow(scroll, 1);
        Children.Add(scroll);

        // Bottom bar: add current color, import, export
        var bottomBar = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var addColorBtn = CreateMiniButton("+現在色", "現在選択中の色をこのグループに追加", OnAddCurrentColor);
        addColorBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
        var importBtn = CreateMiniButton("読込", "JSONファイルからパレットをインポート", OnImportJson);
        var exportBtn = CreateMiniButton("保存", "パレットをJSONファイルにエクスポート", OnExportJson);

        Grid.SetColumn(addColorBtn, 0);
        Grid.SetColumn(importBtn, 1);
        Grid.SetColumn(exportBtn, 2);
        bottomBar.Children.Add(addColorBtn);
        bottomBar.Children.Add(importBtn);
        bottomBar.Children.Add(exportBtn);
        Grid.SetRow(bottomBar, 2);
        Children.Add(bottomBar);

        ColorPickerPlusSettings.Default.PalettesUpdated += RefreshGroups;
        Unloaded += (_, _) => ColorPickerPlusSettings.Default.PalettesUpdated -= RefreshGroups;

        RefreshGroups();
    }

    private Button CreateMiniButton(string text, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontSize = 10,
            Height = 20,
            Padding = new Thickness(4, 0, 4, 0),
            Margin = new Thickness(2, 0, 0, 0),
            ToolTip = tooltip,
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public void RefreshGroups()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke((Action)RefreshGroups);
            return;
        }

        _rebuilding = true;
        try
        {
            var settings = ColorPickerPlusSettings.Default;
            if (settings.PaletteGroups == null || settings.PaletteGroups.Count == 0)
                settings.PaletteGroups = PaletteSerializer.CreateDefaultGroups();

            int prevIndex = _groupCombo.SelectedIndex;
            _groupCombo.Items.Clear();
            foreach (var g in settings.PaletteGroups)
                _groupCombo.Items.Add(g.Name);

            _groupCombo.SelectedIndex = Math.Clamp(prevIndex < 0 ? 0 : prevIndex, 0, settings.PaletteGroups.Count - 1);
        }
        finally
        {
            _rebuilding = false;
        }

        RenderSwatches();
    }

    private PaletteGroup? SelectedGroup
    {
        get
        {
            var groups = ColorPickerPlusSettings.Default.PaletteGroups;
            int idx = _groupCombo.SelectedIndex;
            if (groups == null || idx < 0 || idx >= groups.Count)
                return null;
            return groups[idx];
        }
    }

    private void RenderSwatches()
    {
        _swatchPanel.Children.Clear();
        var group = SelectedGroup;
        if (group == null) return;

        for (int i = 0; i < group.Colors.Count; i++)
        {
            var item = group.Colors[i];
            if (!ColorMath.TryParseHex(item.Hex, out var color))
                continue;

            int capturedIndex = i;
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)),
                Background = new SolidColorBrush(color),
                Cursor = Cursors.Hand,
                ToolTip = string.IsNullOrWhiteSpace(item.Name)
                    ? $"{item.Hex}\n左クリック: 適用 / 右クリック: 編集"
                    : $"{item.Name} ({item.Hex})\n左クリック: 適用 / 右クリック: 編集"
            };

            swatch.MouseLeftButtonDown += (_, e) =>
            {
                _applyColor(color);
                e.Handled = true;
            };

            var ctx = new ContextMenu();
            var renameItem = new MenuItem { Header = "名前を変更..." };
            renameItem.Click += (_, _) =>
            {
                var name = PromptText("色の名前", "色の名前を入力:", item.Name);
                if (name != null)
                {
                    item.Name = name.Trim();
                    ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
                }
            };
            var replaceItem = new MenuItem { Header = "現在の色で上書き" };
            replaceItem.Click += (_, _) =>
            {
                item.Hex = ColorMath.ToHex(_getCurrentColor());
                ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
            };
            var deleteItem = new MenuItem { Header = "削除" };
            deleteItem.Click += (_, _) =>
            {
                if (capturedIndex >= 0 && capturedIndex < group.Colors.Count)
                {
                    group.Colors.RemoveAt(capturedIndex);
                    ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
                }
            };
            ctx.Items.Add(renameItem);
            ctx.Items.Add(replaceItem);
            ctx.Items.Add(new Separator());
            ctx.Items.Add(deleteItem);
            swatch.ContextMenu = ctx;

            _swatchPanel.Children.Add(swatch);
        }

        if (group.Colors.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = "「+現在色」で色を追加",
                FontSize = 10,
                Opacity = 0.6,
                Margin = new Thickness(4, 16, 4, 4)
            };
            emptyText.SetBinding(TextBlock.ForegroundProperty,
                new Binding(nameof(Control.Foreground)) { Source = _picker, Mode = BindingMode.OneWay });
            _swatchPanel.Children.Add(emptyText);
        }
    }

    private void OnAddCurrentColor()
    {
        var group = SelectedGroup;
        if (group == null) return;

        var hex = ColorMath.ToHex(_getCurrentColor());
        group.Colors.Add(new PaletteColorItem { Name = hex, Hex = hex });
        ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
    }

    private void OnAddGroup()
    {
        var name = PromptText("新しいグループ", "グループ名（例: 霊夢 / サムネ用）:", "");
        if (string.IsNullOrWhiteSpace(name)) return;

        var groups = ColorPickerPlusSettings.Default.PaletteGroups;
        groups.Add(new PaletteGroup { Name = name.Trim() });
        ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
        _groupCombo.SelectedIndex = groups.Count - 1;
    }

    private void OnDeleteGroup()
    {
        var groups = ColorPickerPlusSettings.Default.PaletteGroups;
        if (groups.Count <= 1) return;
        int idx = _groupCombo.SelectedIndex;
        if (idx < 0 || idx >= groups.Count) return;

        groups.RemoveAt(idx);
        ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
    }

    private void OnExportJson()
    {
        var dlg = new SaveFileDialog
        {
            Title = "カスタムパレットをエクスポート",
            Filter = "JSON ファイル (*.json)|*.json",
            FileName = "ColorPickerPlus_Palettes.json"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var json = PaletteSerializer.Serialize(ColorPickerPlusSettings.Default.PaletteGroups);
                File.WriteAllText(dlg.FileName, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"エクスポートに失敗しました: {ex.Message}", "ColorPicker+", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OnImportJson()
    {
        var dlg = new OpenFileDialog
        {
            Title = "カスタムパレットをインポート",
            Filter = "JSON ファイル (*.json)|*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var json = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                var imported = PaletteSerializer.Deserialize(json);
                if (imported == null || imported.Count == 0)
                {
                    MessageBox.Show("有効なパレットデータが見つかりませんでした。", "ColorPicker+", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var groups = ColorPickerPlusSettings.Default.PaletteGroups;
                groups.AddRange(imported);
                ColorPickerPlusSettings.Default.NotifyPalettesUpdated();
                _groupCombo.SelectedIndex = groups.Count - 1;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"インポートに失敗しました: {ex.Message}", "ColorPicker+", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static string? PromptText(string title, string message, string initialText)
    {
        string? result = null;
        var win = new Window
        {
            Title = title,
            Width = 280,
            Height = 135,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.ToolWindow
        };

        var sp = new StackPanel { Margin = new Thickness(10) };
        sp.Children.Add(new TextBlock { Text = message, Margin = new Thickness(0, 0, 0, 6) });
        var tb = new TextBox { Text = initialText };
        sp.Children.Add(tb);

        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        var okBtn = new Button { Content = "OK", Width = 64, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
        var cancelBtn = new Button { Content = "キャンセル", Width = 72, IsCancel = true };

        okBtn.Click += (_, _) => { result = tb.Text; win.Close(); };
        cancelBtn.Click += (_, _) => win.Close();

        btnPanel.Children.Add(okBtn);
        btnPanel.Children.Add(cancelBtn);
        sp.Children.Add(btnPanel);

        win.Content = sp;
        win.Loaded += (_, _) => { tb.Focus(); tb.SelectAll(); };
        win.ShowDialog();
        return result;
    }
}
