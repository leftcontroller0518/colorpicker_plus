using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace Test94.Utils;

public enum HarmonyMode
{
    None = 0,
    Complementary = 1,
    Analogous = 2,
    Triadic = 3,
    SplitComplementary = 4,
    Tetradic = 5
}

public static class ColorMath
{
    public static double NormalizeHue(double hue)
    {
        hue %= 360.0;
        if (hue < 0) hue += 360.0;
        return hue;
    }

    public static double HByteToDeg(byte h) => h / 255.0 * 360.0;

    public static byte DegToHByte(double deg) => (byte)Math.Clamp(Math.Round(NormalizeHue(deg) / 360.0 * 255.0), 0, 255);

    public static byte UnitToByte(double v) => (byte)Math.Clamp(Math.Round(v * 255.0), 0, 255);

    public static double ByteToUnit(byte b) => b / 255.0;

    public static Color HsvToColor(double hue, double saturation, double value, byte alpha = 255)
    {
        hue = NormalizeHue(hue);
        saturation = Math.Clamp(saturation, 0.0, 1.0);
        value = Math.Clamp(value, 0.0, 1.0);

        int hi = (int)Math.Floor(hue / 60.0) % 6;
        double f = hue / 60.0 - Math.Floor(hue / 60.0);
        byte v = (byte)Math.Clamp(Math.Round(value * 255.0), 0, 255);
        byte p = (byte)Math.Clamp(Math.Round(value * (1.0 - saturation) * 255.0), 0, 255);
        byte q = (byte)Math.Clamp(Math.Round(value * (1.0 - f * saturation) * 255.0), 0, 255);
        byte t = (byte)Math.Clamp(Math.Round(value * (1.0 - (1.0 - f) * saturation) * 255.0), 0, 255);

        return hi switch
        {
            0 => Color.FromArgb(alpha, v, t, p),
            1 => Color.FromArgb(alpha, q, v, p),
            2 => Color.FromArgb(alpha, p, v, t),
            3 => Color.FromArgb(alpha, p, q, v),
            4 => Color.FromArgb(alpha, t, p, v),
            5 => Color.FromArgb(alpha, v, p, q),
            _ => Color.FromArgb(alpha, 255, 255, 255)
        };
    }

    public static (double H, double S, double V) ColorToHsv(Color c)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        double h = 0.0;
        if (delta > 1e-9)
        {
            if (Math.Abs(max - r) < 1e-9)
                h = 60.0 * (((g - b) / delta) % 6.0);
            else if (Math.Abs(max - g) < 1e-9)
                h = 60.0 * ((b - r) / delta + 2.0);
            else
                h = 60.0 * ((r - g) / delta + 4.0);
        }

        h = NormalizeHue(h);
        double s = max > 1e-9 ? delta / max : 0.0;
        return (h, s, max);
    }

    public static (byte H, byte S, byte V) ColorToHsvBytes(Color c)
    {
        var (h, s, v) = ColorToHsv(c);
        return (DegToHByte(h), UnitToByte(s), UnitToByte(v));
    }

    public static double[] GetHarmonyOffsets(HarmonyMode mode) => mode switch
    {
        HarmonyMode.Complementary => new[] { 180.0 },
        HarmonyMode.Analogous => new[] { -30.0, 30.0 },
        HarmonyMode.Triadic => new[] { 120.0, 240.0 },
        HarmonyMode.SplitComplementary => new[] { 150.0, 210.0 },
        HarmonyMode.Tetradic => new[] { 90.0, 180.0, 270.0 },
        _ => Array.Empty<double>()
    };

    public static string GetHarmonyDisplayName(HarmonyMode mode) => mode switch
    {
        HarmonyMode.None => "なし",
        HarmonyMode.Complementary => "補色 (2色)",
        HarmonyMode.Analogous => "類似色 (3色)",
        HarmonyMode.Triadic => "トライアド (3色)",
        HarmonyMode.SplitComplementary => "スプリット補色 (3色)",
        HarmonyMode.Tetradic => "テトラード (4色)",
        _ => "なし"
    };

    public static double RelativeLuminance(Color c)
    {
        static double ToLinear(byte ch)
        {
            double s = ch / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * ToLinear(c.R) + 0.7152 * ToLinear(c.G) + 0.0722 * ToLinear(c.B);
    }

    public static double ContrastRatio(Color a, Color b)
    {
        double la = RelativeLuminance(a);
        double lb = RelativeLuminance(b);
        double lighter = Math.Max(la, lb);
        double darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static string GetWcagRating(double ratio)
    {
        if (ratio >= 7.0) return "AAA";
        if (ratio >= 4.5) return "AA";
        if (ratio >= 3.0) return "AA大";
        return "低";
    }

    public static List<(string Label, Color Color)> GenerateVariations(double h, double s, double v)
    {
        return new List<(string, Color)>
        {
            ("暗め -30%", HsvToColor(h, Math.Clamp(s + 0.08, 0, 1), Math.Clamp(v - 0.30, 0.05, 1))),
            ("少し暗め", HsvToColor(h, Math.Clamp(s + 0.04, 0, 1), Math.Clamp(v - 0.15, 0.08, 1))),
            ("くすみ", HsvToColor(h, Math.Clamp(s - 0.28, 0, 1), Math.Clamp(v, 0.15, 1))),
            ("鮮やか", HsvToColor(h, Math.Clamp(s + 0.25, 0, 1), Math.Clamp(v + 0.08, 0.2, 1))),
            ("少し明るめ", HsvToColor(h, Math.Clamp(s - 0.12, 0, 1), Math.Clamp(v + 0.15, 0, 1))),
            ("明るめ +30%", HsvToColor(h, Math.Clamp(s - 0.25, 0, 1), Math.Clamp(v + 0.30, 0, 1))),
            ("補色", HsvToColor(h + 180.0, Math.Max(s, 0.35), Math.Max(v, 0.35)))
        };
    }

    public static string ToHex(Color c, bool includeAlpha = false)
    {
        return includeAlpha
            ? $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}"
            : $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    public static bool TryParseHex(string? text, out Color color)
    {
        color = Colors.White;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var s = text.Trim();

        // rgb(r, g, b) format
        var rgbMatch = Regex.Match(s, @"^rgba?\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})", RegexOptions.IgnoreCase);
        if (rgbMatch.Success)
        {
            if (byte.TryParse(rgbMatch.Groups[1].Value, out var r) &&
                byte.TryParse(rgbMatch.Groups[2].Value, out var g) &&
                byte.TryParse(rgbMatch.Groups[3].Value, out var b))
            {
                color = Color.FromArgb(255, r, g, b);
                return true;
            }
        }

        if (s.StartsWith("#"))
            s = s[1..];

        if (s.Length == 3)
        {
            s = $"{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}";
        }

        if (s.Length == 6 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r6) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g6) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b6))
        {
            color = Color.FromArgb(255, r6, g6, b6);
            return true;
        }

        if (s.Length == 8 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a8) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r8) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g8) &&
            byte.TryParse(s[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b8))
        {
            color = Color.FromArgb(a8, r8, g8, b8);
            return true;
        }

        return false;
    }

    // =========================================================================
    // OKHSV / OKLab (Björn Ottosson) - Perceptually uniform color conversions
    // =========================================================================

    private static double SrgbToLinear(double x) =>
        x >= 0.04045 ? Math.Pow((x + 0.055) / 1.055, 2.4) : x / 12.92;

    private static double LinearToSrgb(double x)
    {
        x = Math.Clamp(x, 0.0, 1.0);
        return x >= 0.0031308 ? 1.055 * Math.Pow(x, 1.0 / 2.4) - 0.055 : 12.92 * x;
    }

    private static (double L, double a, double b) LinearSrgbToOklab(double r, double g, double b)
    {
        double l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b;
        double m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b;
        double s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b;

        double l_ = Math.Cbrt(l);
        double m_ = Math.Cbrt(m);
        double s_ = Math.Cbrt(s);

        return (
            0.2104542553 * l_ + 0.7936177850 * m_ - 0.0040720468 * s_,
            1.9779984951 * l_ - 2.4285922050 * m_ + 0.4505937099 * s_,
            0.0259040371 * l_ + 0.7827717662 * m_ - 0.8086757660 * s_
        );
    }

    private static (double R, double G, double B) OklabToLinearSrgb(double L, double a, double b)
    {
        double l_ = L + 0.3963377774 * a + 0.2158037573 * b;
        double m_ = L - 0.1055613458 * a - 0.0638541728 * b;
        double s_ = L - 0.0894841775 * a - 1.2914855480 * b;

        double l = l_ * l_ * l_;
        double m = m_ * m_ * m_;
        double s = s_ * s_ * s_;

        return (
            +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
            -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
            -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s
        );
    }

    private static double ComputeMaxSaturation(double a, double b)
    {
        double k0, k1, k2, k3, k4, wl, wm, ws;
        if (-1.88170328 * a - 0.80936493 * b > 1.0)
        {
            k0 = +1.19086277; k1 = +1.76576728; k2 = +0.59662641; k3 = +0.75515197; k4 = +0.56771245;
            wl = +4.0767416621; wm = -3.3077115913; ws = +0.2309699292;
        }
        else if (1.81444104 * a - 1.19445276 * b > 1.0)
        {
            k0 = +0.73956515; k1 = -0.45954404; k2 = +0.08285427; k3 = +0.12541070; k4 = +0.14503204;
            wl = -1.2684380046; wm = +2.6097574011; ws = -0.3413193965;
        }
        else
        {
            k0 = +1.35733652; k1 = -0.00915799; k2 = -1.15130210; k3 = -0.50559606; k4 = +0.00692167;
            wl = -0.0041960863; wm = -0.7034186147; ws = +1.7076147010;
        }

        double S = k0 + k1 * a + k2 * b + k3 * a * a + k4 * a * b;
        double kL = +0.3963377774 * a + 0.2158037573 * b;
        double kM = -0.1055613458 * a - 0.0638541728 * b;
        double kS = -0.0894841775 * a - 1.2914855480 * b;

        double l_ = 1.0 + S * kL;
        double m_ = 1.0 + S * kM;
        double s_ = 1.0 + S * kS;

        double l = l_ * l_ * l_;
        double m = m_ * m_ * m_;
        double s = s_ * s_ * s_;

        double lds = 3.0 * kL * l_ * l_;
        double mds = 3.0 * kM * m_ * m_;
        double sds = 3.0 * kS * s_ * s_;

        double lds2 = 6.0 * kL * kL * l_;
        double mds2 = 6.0 * kM * kM * m_;
        double sds2 = 6.0 * kS * kS * s_;

        double f = wl * l + wm * m + ws * s;
        double f1 = wl * lds + wm * mds + ws * sds;
        double f2 = wl * lds2 + wm * mds2 + ws * sds2;

        S = S - f * f1 / (f1 * f1 - 0.5 * f * f2);
        return S;
    }

    private static (double L, double C) FindCusp(double a, double b)
    {
        double sCusp = ComputeMaxSaturation(a, b);
        var (r, g, bl) = OklabToLinearSrgb(1.0, sCusp * a, sCusp * b);
        double maxRgb = Math.Max(Math.Max(r, g), bl);
        double lCusp = Math.Cbrt(1.0 / Math.Max(maxRgb, 1e-9));
        double cCusp = lCusp * sCusp;
        return (lCusp, cCusp);
    }

    private static (double S, double T) ToST((double L, double C) cusp)
    {
        double L = cusp.L;
        double C = cusp.C;
        return (C / Math.Max(L, 1e-9), C / Math.Max(1.0 - L, 1e-9));
    }

    private static double Toe(double x)
    {
        const double k1 = 0.206;
        const double k2 = 0.03;
        const double k3 = (1.0 + k1) / (1.0 + k2);
        return 0.5 * (k3 * x - k1 + Math.Sqrt((k3 * x - k1) * (k3 * x - k1) + 4.0 * k2 * k3 * x));
    }

    private static double ToeInv(double x)
    {
        const double k1 = 0.206;
        const double k2 = 0.03;
        const double k3 = (1.0 + k1) / (1.0 + k2);
        return (x * x + k1 * x) / (k3 * (x + k2));
    }

    public static Color OkhsvToColor(double hDeg, double s, double v)
    {
        double h = NormalizeHue(hDeg) / 360.0;
        s = Math.Clamp(s, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);

        double a_ = Math.Cos(2.0 * Math.PI * h);
        double b_ = Math.Sin(2.0 * Math.PI * h);

        var cusp = FindCusp(a_, b_);
        var (S_max, T_max) = ToST(cusp);
        const double S_0 = 0.5;
        double k = 1.0 - S_0 / Math.Max(S_max, 1e-9);

        double Lv = 1.0 - s * S_0 / (S_0 + T_max - T_max * k * s);
        double Cv = s * T_max * S_0 / (S_0 + T_max - T_max * k * s);

        double L = v * Lv;
        double C = v * Cv;

        double Lvt = ToeInv(Lv);
        double Cvt = Cv * Lvt / Math.Max(Lv, 1e-9);

        double Lnew = ToeInv(L);
        C = C * Lnew / Math.Max(L, 1e-9);
        L = Lnew;

        var (rScale, gScale, bScale) = OklabToLinearSrgb(Lvt, a_ * Cvt, b_ * Cvt);
        double scaleL = Math.Cbrt(1.0 / Math.Max(Math.Max(rScale, Math.Max(gScale, bScale)), 1e-9));

        L *= scaleL;
        C *= scaleL;

        var (lr, lg, lb) = OklabToLinearSrgb(L, C * a_, C * b_);
        return Color.FromArgb(
            255,
            (byte)Math.Clamp(Math.Round(LinearToSrgb(lr) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round(LinearToSrgb(lg) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round(LinearToSrgb(lb) * 255.0), 0, 255));
    }

    public static (double HDeg, double S, double V) ColorToOkhsv(Color c)
    {
        double lr = SrgbToLinear(c.R / 255.0);
        double lg = SrgbToLinear(c.G / 255.0);
        double lb = SrgbToLinear(c.B / 255.0);

        var (L, a, b) = LinearSrgbToOklab(lr, lg, lb);
        double C = Math.Sqrt(a * a + b * b);

        if (C < 1e-6)
        {
            return (0.0, 0.0, Math.Clamp(Toe(L), 0.0, 1.0));
        }

        double a_ = a / C;
        double b_ = b / C;
        double h = 0.5 + 0.5 * Math.Atan2(-b, -a) / Math.PI;
        double hDeg = NormalizeHue(h * 360.0);

        var cusp = FindCusp(a_, b_);
        var (S_max, T_max) = ToST(cusp);
        const double S_0 = 0.5;
        double k = 1.0 - S_0 / Math.Max(S_max, 1e-9);

        double t = T_max / Math.Max(C + L * T_max, 1e-9);
        double Lv = t * L;
        double Cv = t * C;

        double Lvt = ToeInv(Lv);
        double Cvt = Cv * Lvt / Math.Max(Lv, 1e-9);

        var (rScale, gScale, bScale) = OklabToLinearSrgb(Lvt, a_ * Cvt, b_ * Cvt);
        double scaleL = Math.Cbrt(1.0 / Math.Max(Math.Max(rScale, Math.Max(gScale, bScale)), 1e-9));

        L /= scaleL;
        C /= scaleL;

        C = C * Toe(L) / Math.Max(L, 1e-9);
        L = Toe(L);

        double v = Math.Clamp(L / Math.Max(Lv, 1e-9), 0.0, 1.0);
        double s = Math.Clamp((S_0 + T_max) * Cv / Math.Max(T_max * S_0 + T_max * k * Cv, 1e-9), 0.0, 1.0);

        return (hDeg, s, v);
    }
}
