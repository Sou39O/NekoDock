// S39O-theme-palette: 四套 Gemini 极简猫萌系调色板，保证未按下与按下状态具备极高视觉对比度
using System.Windows;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;

namespace NekoDock.Models;

public sealed class ThemePalette
{
    public const string StarlightNekoId = "StarlightNeko";
    public const string MilkPeachId = "MilkPeach";
    public const string MintGeminiId = "MintGemini";
    public const string ObsidianPawId = "ObsidianPaw";

    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required MediaBrush CapsuleBackground { get; init; }
    public required MediaBrush CapsuleBorder { get; init; }
    public required MediaBrush EarOuterFill { get; init; }
    public required MediaBrush EarInnerFill { get; init; }
    public required MediaBrush SparkleIdleFill { get; init; }
    public required MediaBrush SparkleActiveFill { get; init; }
    public required MediaColor CapsuleShadowColor { get; init; }

    // 键帽未按下（静息态）
    public required MediaBrush KeyBaseFill { get; init; }
    public required MediaBrush KeyTopIdleFill { get; init; }
    public required MediaBrush KeyIdleBorder { get; init; }
    public required MediaBrush KeyIdleForeground { get; init; }
    public required MediaBrush KeyIdleWatermark { get; init; }

    // 键帽按下（高对比触发态）
    public required MediaBrush KeyTopPressedFill { get; init; }
    public required MediaBrush KeyPressedBorder { get; init; }
    public required MediaBrush KeyPressedForeground { get; init; }
    public required MediaColor KeyPressedGlowColor { get; init; }
    public required MediaBrush KeyPressedSparkleFill { get; init; }

    public static IReadOnlyList<ThemePalette> All { get; } =
    [
        BuildStarlightNeko(),
        BuildMilkPeach(),
        BuildMintGemini(),
        BuildObsidianPaw(),
    ];

    public static ThemePalette Get(string? id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public static ThemePalette Resolve(AppConfig config)
    {
        var baseTheme = Get(config.Theme);
        if (!config.UseCustomColors) return baseTheme;

        MediaColor idleBg = SafeCol(config.CustomIdleBgHex, "#202438");
        MediaColor idleFg = SafeCol(config.CustomIdleTextHex, "#C6D0F0");
        MediaColor press1 = SafeCol(config.CustomPressedStartHex, "#548BFF");
        MediaColor press2 = SafeCol(config.CustomPressedEndHex, "#F279CA");

        MediaColor idleDark = Darken(idleBg, 0.72);
        MediaColor baseDark = Darken(idleBg, 0.45);
        MediaColor idleBorder = Lighten(idleBg, 0.18);
        MediaColor pressFg = RelativeLuminance(Blend(press1, press2)) > 0.62
            ? MediaColor.FromRgb(12, 18, 28)
            : MediaColor.FromRgb(255, 255, 255);

        var topIdle = new LinearGradientBrush(idleBg, idleDark, new System.Windows.Point(0.5, 0), new System.Windows.Point(0.5, 1));
        topIdle.Freeze();
        var topPress = new LinearGradientBrush(press1, press2, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        topPress.Freeze();
        var capBorder = new LinearGradientBrush(press1, press2, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        capBorder.Freeze();
        var earInner = new LinearGradientBrush(Lighten(press2, 0.25), Lighten(press1, 0.2), new System.Windows.Point(0.5, 0), new System.Windows.Point(0.5, 1));
        earInner.Freeze();

        SolidColorBrush MakeSolid(MediaColor c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        return new ThemePalette
        {
            Id = "Custom",
            DisplayName = "✦ 自定义猫萌配色",
            CapsuleBackground = MakeSolid(MediaColor.FromArgb(230, baseDark.R, baseDark.G, baseDark.B)),
            CapsuleBorder = capBorder,
            EarOuterFill = MakeSolid(idleDark),
            EarInnerFill = earInner,
            SparkleIdleFill = MakeSolid(idleBorder),
            SparkleActiveFill = topPress,
            CapsuleShadowColor = MediaColor.FromRgb(6, 7, 15),

            KeyBaseFill = MakeSolid(baseDark),
            KeyTopIdleFill = topIdle,
            KeyIdleBorder = MakeSolid(idleBorder),
            KeyIdleForeground = MakeSolid(idleFg),
            KeyIdleWatermark = MakeSolid(MediaColor.FromArgb(36, idleFg.R, idleFg.G, idleFg.B)),

            KeyTopPressedFill = topPress,
            KeyPressedBorder = MakeSolid(MediaColor.FromRgb(240, 248, 255)),
            KeyPressedForeground = MakeSolid(pressFg),
            KeyPressedGlowColor = press1,
            KeyPressedSparkleFill = MakeSolid(pressFg),
        };
    }

    private static MediaColor SafeCol(string? hex, string fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
                return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex.Trim());
        }
        catch { }
        return Col(fallback);
    }

    private static MediaColor Darken(MediaColor c, double factor) =>
        MediaColor.FromRgb((byte)(c.R * factor), (byte)(c.G * factor), (byte)(c.B * factor));

    private static MediaColor Lighten(MediaColor c, double amount) =>
        MediaColor.FromRgb(
            (byte)Math.Min(255, c.R + (255 - c.R) * amount),
            (byte)Math.Min(255, c.G + (255 - c.G) * amount),
            (byte)Math.Min(255, c.B + (255 - c.B) * amount));

    private static MediaColor Blend(MediaColor a, MediaColor b) =>
        MediaColor.FromRgb((byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2));

    private static double RelativeLuminance(MediaColor c) =>
        (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    private static SolidColorBrush Solid(string hex)
    {
        var b = new SolidColorBrush((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static MediaColor Col(string hex) =>
        (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);

    private static LinearGradientBrush Grad(string hex1, string hex2, double x1 = 0, double y1 = 0, double x2 = 1, double y2 = 1)
    {
        var g = new LinearGradientBrush(Col(hex1), Col(hex2), new System.Windows.Point(x1, y1), new System.Windows.Point(x2, y2));
        g.Freeze();
        return g;
    }

    private static LinearGradientBrush Grad3(string hex1, string hex2, string hex3)
    {
        var g = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        g.GradientStops.Add(new GradientStop(Col(hex1), 0.0));
        g.GradientStops.Add(new GradientStop(Col(hex2), 0.52));
        g.GradientStops.Add(new GradientStop(Col(hex3), 1.0));
        g.Freeze();
        return g;
    }

    // 1. 星夜极光猫（深色现代极简 + 高对比 Gemini 蓝紫极光）
    private static ThemePalette BuildStarlightNeko() => new()
    {
        Id = StarlightNekoId,
        DisplayName = "✦ 星夜极光猫 (深色高对比)",
        CapsuleBackground = Solid("#E6131522"),
        CapsuleBorder = Grad3("#6B7BFF", "#B884FF", "#FF9AD5"),
        EarOuterFill = Solid("#EE181B2C"),
        EarInnerFill = Grad("#FFB3DE", "#B58DFF", 0.5, 0, 0.5, 1),
        SparkleIdleFill = Solid("#6F7A9F"),
        SparkleActiveFill = Grad("#8AE4FF", "#E49CFF"),
        CapsuleShadowColor = Col("#06070F"),

        KeyBaseFill = Solid("#0B0D16"),
        KeyTopIdleFill = Grad("#22263B", "#1A1D2E", 0.5, 0, 0.5, 1),
        KeyIdleBorder = Solid("#343A59"),
        KeyIdleForeground = Solid("#B7C0E0"),
        KeyIdleWatermark = Solid("#22FFFFFF"),

        KeyTopPressedFill = Grad3("#4E8CFF", "#9B6BFF", "#F077C8"),
        KeyPressedBorder = Solid("#E6F4FF"),
        KeyPressedForeground = Solid("#FFFFFF"),
        KeyPressedGlowColor = Col("#7AA8FF"),
        KeyPressedSparkleFill = Solid("#FFFFFF"),
    };

    // 2. 奶霜蜜桃猫（浅色柔和治愈 + 高对比莓果粉紫按下）
    private static ThemePalette BuildMilkPeach() => new()
    {
        Id = MilkPeachId,
        DisplayName = "✦ 奶霜蜜桃猫 (浅色治愈)",
        CapsuleBackground = Solid("#ECFFF8FB"),
        CapsuleBorder = Grad3("#FF9AC7", "#C59BFF", "#8AC8FF"),
        EarOuterFill = Solid("#F5FFF4F9"),
        EarInnerFill = Grad("#FF9AC7", "#FFC8E2", 0.5, 0, 0.5, 1),
        SparkleIdleFill = Solid("#D6A8C8"),
        SparkleActiveFill = Grad("#FF5FA2", "#8E6CFF"),
        CapsuleShadowColor = Col("#552843"),

        KeyBaseFill = Solid("#DDD0DF"),
        KeyTopIdleFill = Grad("#FFFFFF", "#F6EEF7", 0.5, 0, 0.5, 1),
        KeyIdleBorder = Solid("#E8D6EA"),
        KeyIdleForeground = Solid("#4A3B59"),
        KeyIdleWatermark = Solid("#1E9E6095"),

        KeyTopPressedFill = Grad3("#FF5B9F", "#A66BFF", "#5C9CFF"),
        KeyPressedBorder = Solid("#FFF2FA"),
        KeyPressedForeground = Solid("#FFFFFF"),
        KeyPressedGlowColor = Col("#FF6DB3"),
        KeyPressedSparkleFill = Solid("#FFFDF6"),
    };

    // 3. 薄荷星芒猫（深灰底 + 高亮青碧极光，极高明度反差）
    private static ThemePalette BuildMintGemini() => new()
    {
        Id = MintGeminiId,
        DisplayName = "✦ 薄荷星芒猫 (高明度反差)",
        CapsuleBackground = Solid("#E6101B21"),
        CapsuleBorder = Grad("#4EF0D0", "#6AA8FF"),
        EarOuterFill = Solid("#F014232B"),
        EarInnerFill = Grad("#7BF7DE", "#69B4FF", 0.5, 0, 0.5, 1),
        SparkleIdleFill = Solid("#577A84"),
        SparkleActiveFill = Solid("#7CFFE6"),
        CapsuleShadowColor = Col("#04090C"),

        KeyBaseFill = Solid("#0A1216"),
        KeyTopIdleFill = Grad("#1B2C34", "#15232A", 0.5, 0, 0.5, 1),
        KeyIdleBorder = Solid("#2C4652"),
        KeyIdleForeground = Solid("#A9CCD6"),
        KeyIdleWatermark = Solid("#207CFFE6"),

        KeyTopPressedFill = Grad("#47FFD9", "#69C5FF"),
        KeyPressedBorder = Solid("#E8FFFB"),
        KeyPressedForeground = Solid("#071E24"),
        KeyPressedGlowColor = Col("#4FFFE0"),
        KeyPressedSparkleFill = Solid("#071E24"),
    };

    // 4. 黑猫微光（纯黑极简 + 亮粉紫星芒）
    private static ThemePalette BuildObsidianPaw() => new()
    {
        Id = ObsidianPawId,
        DisplayName = "✦ 黑猫极简 (暗黑霓虹)",
        CapsuleBackground = Solid("#EB0B0B10"),
        CapsuleBorder = Grad("#3D3F52", "#8E6CFF"),
        EarOuterFill = Solid("#F20F0F16"),
        EarInnerFill = Grad("#D17CFF", "#FF8AC7", 0.5, 0, 0.5, 1),
        SparkleIdleFill = Solid("#555568"),
        SparkleActiveFill = Solid("#F3A6FF"),
        CapsuleShadowColor = Col("#000000"),

        KeyBaseFill = Solid("#050508"),
        KeyTopIdleFill = Grad("#1A1A22", "#14141B", 0.5, 0, 0.5, 1),
        KeyIdleBorder = Solid("#2B2B38"),
        KeyIdleForeground = Solid("#9898AD"),
        KeyIdleWatermark = Solid("#1CFFFFFF"),

        KeyTopPressedFill = Grad("#B85CFF", "#FF5CA8"),
        KeyPressedBorder = Solid("#FFE0F5"),
        KeyPressedForeground = Solid("#FFFFFF"),
        KeyPressedGlowColor = Col("#DE6EFF"),
        KeyPressedSparkleFill = Solid("#FFFFFF"),
    };
}
