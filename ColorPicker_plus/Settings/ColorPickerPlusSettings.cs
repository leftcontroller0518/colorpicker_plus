using System;
using System.Collections.Generic;
using Test94.Utils;
using YukkuriMovieMaker.Plugin;

namespace Test94.Settings;

public class ColorPickerPlusSettings : SettingsBase<ColorPickerPlusSettings>
{
    private bool _triangleTrackingRotationEnabled = true;
    private bool _squareTrackingRotationEnabled = true;
    private bool _triangleFixedAngleEnabled;
    private bool _squareFixedAngleEnabled;
    private double _triangleFixedAngle;
    private double _squareFixedAngle;

    // v2.0.0: 永続化・UI設定
    private bool _rememberLastTab = true;
    private int _lastActiveTab;
    private double _hueOffset;
    private HarmonyMode _harmonyMode = HarmonyMode.None;
    private double _wheelScale = 1.0;

    // v2.0.0: タブ表示切替
    private bool _showTriangleTab = true;
    private bool _showSquareTab = true;
    private bool _showOkhsvTab = true;
    private bool _showMixerTab = true;
    private bool _showPaletteTab = true;

    // v2.0.0: アシスタントバー
    private bool _showAssistantBar = true;
    private bool _showVariationsBar = true;
    private bool _showContrastInfo = true;
    private string _contrastReferenceHex = "#FFFFFF";

    // v2.0.0: 中間色ミキサーの4隅
    private string _mixerTopLeftHex = "#FF3B30";
    private string _mixerTopRightHex = "#FFCC00";
    private string _mixerBottomLeftHex = "#007AFF";
    private string _mixerBottomRightHex = "#34C759";

    // v2.0.0: カスタムパレット
    private List<PaletteGroup> _paletteGroups = new();

    public override SettingsCategory Category => SettingsCategory.None;

    public override string Name => "ColorPicker+";

    public override bool HasSettingView => true;

    public override object? SettingView => new ColorPickerPlusSettingsView { DataContext = this };

    public bool TriangleTrackingRotationEnabled
    {
        get => _triangleTrackingRotationEnabled;
        set
        {
            if (Set(ref _triangleTrackingRotationEnabled, value) && value)
            {
                TriangleFixedAngleEnabled = false;
            }
        }
    }

    public bool SquareTrackingRotationEnabled
    {
        get => _squareTrackingRotationEnabled;
        set
        {
            if (Set(ref _squareTrackingRotationEnabled, value) && value)
            {
                SquareFixedAngleEnabled = false;
            }
        }
    }

    public bool TriangleFixedAngleEnabled
    {
        get => _triangleFixedAngleEnabled;
        set
        {
            if (Set(ref _triangleFixedAngleEnabled, value) && value)
            {
                TriangleTrackingRotationEnabled = false;
            }
        }
    }

    public bool SquareFixedAngleEnabled
    {
        get => _squareFixedAngleEnabled;
        set
        {
            if (Set(ref _squareFixedAngleEnabled, value) && value)
            {
                SquareTrackingRotationEnabled = false;
            }
        }
    }

    public double TriangleFixedAngle
    {
        get => _triangleFixedAngle;
        set => Set(ref _triangleFixedAngle, NormalizeAngle(value));
    }

    public double SquareFixedAngle
    {
        get => _squareFixedAngle;
        set => Set(ref _squareFixedAngle, NormalizeAngle(value));
    }

    public bool RememberLastTab
    {
        get => _rememberLastTab;
        set => Set(ref _rememberLastTab, value);
    }

    public int LastActiveTab
    {
        get => _lastActiveTab;
        set => Set(ref _lastActiveTab, Math.Clamp(value, 0, 5));
    }

    public double HueOffset
    {
        get => _hueOffset;
        set => Set(ref _hueOffset, value);
    }

    public HarmonyMode HarmonyMode
    {
        get => _harmonyMode;
        set => Set(ref _harmonyMode, value);
    }

    public double WheelScale
    {
        get => _wheelScale;
        set => Set(ref _wheelScale, Math.Clamp(value, 0.85, 1.35));
    }

    public bool ShowTriangleTab
    {
        get => _showTriangleTab;
        set => Set(ref _showTriangleTab, value);
    }

    public bool ShowSquareTab
    {
        get => _showSquareTab;
        set => Set(ref _showSquareTab, value);
    }

    public bool ShowOkhsvTab
    {
        get => _showOkhsvTab;
        set => Set(ref _showOkhsvTab, value);
    }

    public bool ShowMixerTab
    {
        get => _showMixerTab;
        set => Set(ref _showMixerTab, value);
    }

    public bool ShowPaletteTab
    {
        get => _showPaletteTab;
        set => Set(ref _showPaletteTab, value);
    }

    public bool ShowAssistantBar
    {
        get => _showAssistantBar;
        set => Set(ref _showAssistantBar, value);
    }

    public bool ShowVariationsBar
    {
        get => _showVariationsBar;
        set => Set(ref _showVariationsBar, value);
    }

    public bool ShowContrastInfo
    {
        get => _showContrastInfo;
        set => Set(ref _showContrastInfo, value);
    }

    public string ContrastReferenceHex
    {
        get => _contrastReferenceHex;
        set => Set(ref _contrastReferenceHex, string.IsNullOrWhiteSpace(value) ? "#FFFFFF" : value);
    }

    public string MixerTopLeftHex
    {
        get => _mixerTopLeftHex;
        set => Set(ref _mixerTopLeftHex, string.IsNullOrWhiteSpace(value) ? "#FF3B30" : value);
    }

    public string MixerTopRightHex
    {
        get => _mixerTopRightHex;
        set => Set(ref _mixerTopRightHex, string.IsNullOrWhiteSpace(value) ? "#FFCC00" : value);
    }

    public string MixerBottomLeftHex
    {
        get => _mixerBottomLeftHex;
        set => Set(ref _mixerBottomLeftHex, string.IsNullOrWhiteSpace(value) ? "#007AFF" : value);
    }

    public string MixerBottomRightHex
    {
        get => _mixerBottomRightHex;
        set => Set(ref _mixerBottomRightHex, string.IsNullOrWhiteSpace(value) ? "#34C759" : value);
    }

    public List<PaletteGroup> PaletteGroups
    {
        get => _paletteGroups;
        set => Set(ref _paletteGroups, value ?? new List<PaletteGroup>());
    }

    public event Action? PalettesUpdated;

    public void NotifyPalettesUpdated()
    {
        OnPropertyChanged(nameof(PaletteGroups));
        PalettesUpdated?.Invoke();
    }

    public override void Initialize()
    {
        if (_paletteGroups == null || _paletteGroups.Count == 0)
        {
            _paletteGroups = PaletteSerializer.CreateDefaultGroups();
        }
    }

    private static double NormalizeAngle(double angle)
    {
        angle %= 360.0;
        if (angle < 0)
            angle += 360.0;
        return angle;
    }
}
