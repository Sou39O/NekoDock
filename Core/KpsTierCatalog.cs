// S39O-kps-tier: 音游 COMBO 风格 KPS 档位计算器，按监控键数 k 乘以 3/5/7/9/11/13 计算 6 档打击感特效参数
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace NekoDock.Core;

public sealed class KpsTierVisual
{
    public required int Tier { get; init; }
    public required string Badge { get; init; }
    public required MediaBrush NumberBrush { get; init; }
    public required MediaColor GlowColor { get; init; }
    public required double GlowOpacity { get; init; }
    public required double GlowRadius { get; init; }
    public required double PunchScale { get; init; }
    public required double PunchTilt { get; init; }
    public required double ShakeAmplitude { get; init; }
}

public static class KpsTierCatalog
{
    // 单键基础档位阈值：3 / 5 / 7 / 9 / 11 / 13，多键时按监控键数 k 倍缩放
    public static readonly int[] BaseThresholds = [3, 5, 7, 9, 11, 13];

    private static readonly KpsTierVisual[] Visuals =
    [
        // Tier 0: 静息 (0 KPS)
        new()
        {
            Tier = 0, Badge = "IDLE",
            NumberBrush = Solid("#6B7599"),
            GlowColor = Col("#4F6BFF"), GlowOpacity = 0.0, GlowRadius = 0,
            PunchScale = 1.0, PunchTilt = 0, ShakeAmplitude = 0
        },
        // Tier 1: 起步活跃 (1 .. <3k)
        new()
        {
            Tier = 1, Badge = "WARM",
            NumberBrush = Grad("#B8D4FF", "#8DA8FF"),
            GlowColor = Col("#6FA0FF"), GlowOpacity = 0.35, GlowRadius = 10,
            PunchScale = 1.12, PunchTilt = -1.5, ShakeAmplitude = 0
        },
        // Tier 2: >= 3k
        new()
        {
            Tier = 2, Badge = "FLOW ✦",
            NumberBrush = Grad("#5CE1FF", "#6B8BFF"),
            GlowColor = Col("#4FC8FF"), GlowOpacity = 0.62, GlowRadius = 14,
            PunchScale = 1.20, PunchTilt = -3.0, ShakeAmplitude = 1.0
        },
        // Tier 3: >= 5k
        new()
        {
            Tier = 3, Badge = "BURST ✦",
            NumberBrush = Grad("#6B8BFF", "#C972FF"),
            GlowColor = Col("#A46BFF"), GlowOpacity = 0.76, GlowRadius = 18,
            PunchScale = 1.28, PunchTilt = 3.5, ShakeAmplitude = 1.8
        },
        // Tier 4: >= 7k
        new()
        {
            Tier = 4, Badge = "HYPER ✦✦",
            NumberBrush = Grad("#C45EFF", "#FF5EB8"),
            GlowColor = Col("#F25EC4"), GlowOpacity = 0.88, GlowRadius = 22,
            PunchScale = 1.36, PunchTilt = -4.5, ShakeAmplitude = 2.6
        },
        // Tier 5: >= 9k
        new()
        {
            Tier = 5, Badge = "BLAZE ✦✦",
            NumberBrush = Grad("#FF4D94", "#FFB84D"),
            GlowColor = Col("#FF728A"), GlowOpacity = 0.94, GlowRadius = 25,
            PunchScale = 1.44, PunchTilt = 5.0, ShakeAmplitude = 3.5
        },
        // Tier 6: >= 11k
        new()
        {
            Tier = 6, Badge = "OVERDRIVE",
            NumberBrush = Grad3("#47FFD9", "#6E8EFF", "#FF5ED2"),
            GlowColor = Col("#63F5FF"), GlowOpacity = 0.98, GlowRadius = 28,
            PunchScale = 1.52, PunchTilt = -5.5, ShakeAmplitude = 4.5
        },
        // Tier 7: >= 13k
        new()
        {
            Tier = 7, Badge = "GEMINI MAX ✦",
            NumberBrush = Grad3("#FFFFFF", "#8CEBFF", "#FF85E4"),
            GlowColor = Col("#FF8EF0"), GlowOpacity = 1.0, GlowRadius = 32,
            PunchScale = 1.60, PunchTilt = 6.0, ShakeAmplitude = 5.5
        },
    ];

    public static int[] ComputeThresholds(int monitoredKeyCount, string? customThresholds = null)
    {
        if (!string.IsNullOrWhiteSpace(customThresholds))
        {
            var parts = customThresholds
                .Split([',', '，', '/', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out int v) && v > 0 ? v : -1)
                .Where(v => v > 0)
                .OrderBy(v => v)
                .ToArray();

            if (parts.Length == BaseThresholds.Length)
            {
                return parts;
            }
        }

        // 人体工学亚线性多指缩放：k=1 -> 3/5/7/9/11/13；k=4 -> 5/8/12/15/19/22；k=6 -> 6/10/13/17/21/25
        int k = Math.Max(1, monitoredKeyCount);
        double factor = 1.0 + 0.40 * Math.Log(k) + 0.14 * (Math.Sqrt(k) - 1.0);
        int[] result = new int[BaseThresholds.Length];
        for (int i = 0; i < BaseThresholds.Length; i++)
        {
            int val = Math.Max(1, (int)Math.Round(BaseThresholds[i] * factor));
            if (i > 0 && val <= result[i - 1]) val = result[i - 1] + 1;
            result[i] = val;
        }
        return result;
    }

    public static string FormatThresholds(int monitoredKeyCount, string? customThresholds = null) =>
        string.Join(" / ", ComputeThresholds(monitoredKeyCount, customThresholds));

    public static KpsTierVisual Resolve(double kps, int monitoredKeyCount, string? customThresholds = null)
    {
        if (kps <= 0.01) return Visuals[0];

        var thresholds = ComputeThresholds(monitoredKeyCount, customThresholds);
        for (int i = thresholds.Length - 1; i >= 0; i--)
        {
            if (kps >= thresholds[i])
            {
                return Visuals[i + 2];
            }
        }
        return Visuals[1];
    }

    private static MediaColor Col(string hex) =>
        (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush Solid(string hex)
    {
        var b = new SolidColorBrush(Col(hex));
        b.Freeze();
        return b;
    }

    private static LinearGradientBrush Grad(string c1, string c2)
    {
        var g = new LinearGradientBrush(Col(c1), Col(c2), new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        g.Freeze();
        return g;
    }

    private static LinearGradientBrush Grad3(string c1, string c2, string c3)
    {
        var g = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        g.GradientStops.Add(new GradientStop(Col(c1), 0.0));
        g.GradientStops.Add(new GradientStop(Col(c2), 0.5));
        g.GradientStops.Add(new GradientStop(Col(c3), 1.0));
        g.Freeze();
        return g;
    }
}
