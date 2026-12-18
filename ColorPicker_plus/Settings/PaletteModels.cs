using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Test94.Settings;

public class PaletteColorItem
{
    public string Name { get; set; } = string.Empty;
    public string Hex { get; set; } = "#FFFFFF";
}

public class PaletteGroup
{
    public string Name { get; set; } = "デフォルト";
    public List<PaletteColorItem> Colors { get; set; } = new();
}

public static class PaletteSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true
    };

    public static string Serialize(List<PaletteGroup> groups) =>
        JsonSerializer.Serialize(groups, Options);

    public static List<PaletteGroup>? Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<PaletteGroup>>(json, Options);
        }
        catch
        {
            return null;
        }
    }

    public static List<PaletteGroup> CreateDefaultGroups() => new()
    {
        new PaletteGroup
        {
            Name = "字幕・縁取り",
            Colors = new List<PaletteColorItem>
            {
                new() { Name = "白", Hex = "#FFFFFF" },
                new() { Name = "黒", Hex = "#111111" },
                new() { Name = "霊夢レッド", Hex = "#E53935" },
                new() { Name = "魔理沙イエロー", Hex = "#FDD835" },
                new() { Name = "スカイブルー", Hex = "#29B6F6" },
                new() { Name = "ミントグリーン", Hex = "#66BB6A" },
                new() { Name = "パープル", Hex = "#AB47BC" },
                new() { Name = "オレンジ", Hex = "#FFA726" },
                new() { Name = "ピンク", Hex = "#F06292" },
                new() { Name = "ネイビー", Hex = "#1E3A5F" }
            }
        },
        new PaletteGroup
        {
            Name = "パステル",
            Colors = new List<PaletteColorItem>
            {
                new() { Name = "さくら", Hex = "#FFD1DC" },
                new() { Name = "クリーム", Hex = "#FFF3B0" },
                new() { Name = "そら", Hex = "#BDE0FE" },
                new() { Name = "ミント", Hex = "#C7F9CC" },
                new() { Name = "ラベンダー", Hex = "#E0C3FC" },
                new() { Name = "ピーチ", Hex = "#FFCAD4" }
            }
        }
    };
}
