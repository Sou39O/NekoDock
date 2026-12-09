// S39O-app-config: NekoDock 配置模型、分布形状枚举、键位预设与绿色便携 JSON 自动持久化
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NekoDock.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LayoutShape
{
    KeyboardNatural,
    Horizontal,
    Vertical,
    Grid,
    StaggeredArc,
    CustomFree
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CountBadgeMode
{
    None,
    Session,
    Lifetime
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StatsScope
{
    Monitored,
    All
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SessionCounterMode
{
    ManualSinceLaunch,
    IdleAutoReset,
    SlidingWindow
}

public sealed class KeyItemConfig
{
    public int VkCode { get; set; }
    public string Label { get; set; } = string.Empty;
    public double WidthUnits { get; set; } = 1.0;
    public double? CustomX { get; set; }
    public double? CustomY { get; set; }
}

public sealed class AppConfig
{
    public List<KeyItemConfig> Keys { get; set; } = CreateDefaultKeys();
    public string Theme { get; set; } = ThemePalette.StarlightNekoId;
    public LayoutShape Layout { get; set; } = LayoutShape.KeyboardNatural;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.96;
    public double KeySpacing { get; set; } = 8.0;
    public int Columns { get; set; } = 4;

    // 独立按键猫萌装饰（无大底托背景）
    public bool ShowKeyCatEars { get; set; } = true;
    public bool ShowKeySparkle { get; set; } = true;
    public CountBadgeMode CountBadge { get; set; } = CountBadgeMode.Session;
    public StatsScope StatsScope { get; set; } = StatsScope.Monitored;
    public SessionCounterMode SessionMode { get; set; } = SessionCounterMode.ManualSinceLaunch;
    public int SessionIdleResetSeconds { get; set; } = 30;
    public int SessionWindowMinutes { get; set; } = 5;
    public string CustomKpsThresholds { get; set; } = string.Empty;
    public bool ShowMiniRateHud { get; set; } = true;

    // 实时近几秒操作流与录制设置
    public bool EnableLiveStream { get; set; } = true;
    public double LiveStreamSeconds { get; set; } = 3.5;
    public int LiveStreamMaxItems { get; set; } = 8;
    public bool LiveStreamAllKeys { get; set; } = false;
    public bool RecordAllKeys { get; set; } = false;
    public bool RecordSimplifyClicks { get; set; } = false;
    public int RecordClickThresholdMs { get; set; } = 180;

    // 自定义配色
    public bool UseCustomColors { get; set; } = false;
    public string CustomIdleBgHex { get; set; } = "#202438";
    public string CustomIdleTextHex { get; set; } = "#C6D0F0";
    public string CustomPressedStartHex { get; set; } = "#548BFF";
    public string CustomPressedEndHex { get; set; } = "#F279CA";

    // 组件位置微调偏移（像素）
    public double KpsOffsetX { get; set; } = 0;
    public double KpsOffsetY { get; set; } = 0;
    public double StreamOffsetX { get; set; } = 0;
    public double StreamOffsetY { get; set; } = 0;
    public double BottomStatsOffsetX { get; set; } = 0;
    public double BottomStatsOffsetY { get; set; } = 0;

    // 窗口交互与多显示器记忆
    public string TargetMonitorDevice { get; set; } = string.Empty;
    public bool ClickThrough { get; set; } = false;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static List<KeyItemConfig> CreateDefaultKeys() =>
    [
        new() { VkCode = 0x57, Label = "W", WidthUnits = 1.0 },
        new() { VkCode = 0x41, Label = "A", WidthUnits = 1.0 },
        new() { VkCode = 0x53, Label = "S", WidthUnits = 1.0 },
        new() { VkCode = 0x44, Label = "D", WidthUnits = 1.0 },
        new() { VkCode = 0xA0, Label = "SHIFT", WidthUnits = 1.55 },
        new() { VkCode = 0x20, Label = "SPACE", WidthUnits = 2.2 },
    ];

    public static List<KeyItemConfig> CreateArrowPreset() =>
    [
        new() { VkCode = 0x26, Label = "↑", WidthUnits = 1.0 },
        new() { VkCode = 0x25, Label = "←", WidthUnits = 1.0 },
        new() { VkCode = 0x28, Label = "↓", WidthUnits = 1.0 },
        new() { VkCode = 0x27, Label = "→", WidthUnits = 1.0 },
    ];

    public static List<KeyItemConfig> CreateRhythm4KPreset() =>
    [
        new() { VkCode = 0x44, Label = "D", WidthUnits = 1.0 },
        new() { VkCode = 0x46, Label = "F", WidthUnits = 1.0 },
        new() { VkCode = 0x4A, Label = "J", WidthUnits = 1.0 },
        new() { VkCode = 0x4B, Label = "K", WidthUnits = 1.0 },
    ];

    public static List<KeyItemConfig> CreateMobaPreset() =>
    [
        new() { VkCode = 0x51, Label = "Q", WidthUnits = 1.0 },
        new() { VkCode = 0x57, Label = "W", WidthUnits = 1.0 },
        new() { VkCode = 0x45, Label = "E", WidthUnits = 1.0 },
        new() { VkCode = 0x52, Label = "R", WidthUnits = 1.0 },
        new() { VkCode = 0x44, Label = "D", WidthUnits = 1.0 },
        new() { VkCode = 0x46, Label = "F", WidthUnits = 1.0 },
    ];

    public static List<KeyItemConfig> CreateModifierMousePreset() =>
    [
        new() { VkCode = 0xA2, Label = "CTRL", WidthUnits = 1.4 },
        new() { VkCode = 0xA0, Label = "SHIFT", WidthUnits = 1.55 },
        new() { VkCode = 0xA4, Label = "ALT", WidthUnits = 1.3 },
        new() { VkCode = 0x01, Label = "LMB", WidthUnits = 1.25 },
        new() { VkCode = 0x02, Label = "RMB", WidthUnits = 1.25 },
    ];

    public static string ResolveDataDirectory()
    {
        try
        {
            string probe = Path.Combine(AppContext.BaseDirectory, ".nekodock_write_probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return AppContext.BaseDirectory;
        }
        catch
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "NekoDock");
            Directory.CreateDirectory(appDataDir);
            return appDataDir;
        }
    }

    public static string ResolveConfigPath() =>
        Path.Combine(ResolveDataDirectory(), "nekodock.config.json");

    public static string ResolveStatsPath() =>
        Path.Combine(ResolveDataDirectory(), "nekodock.stats.json");

    public static AppConfig Load()
    {
        string path = ResolveConfigPath();
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Keys ??= CreateDefaultKeys();
                    loaded.Scale = Math.Clamp(loaded.Scale, 0.6, 2.0);
                    loaded.Opacity = Math.Clamp(loaded.Opacity, 0.35, 1.0);
                    loaded.KeySpacing = Math.Clamp(loaded.KeySpacing, 4.0, 20.0);
                    loaded.Columns = Math.Clamp(loaded.Columns, 1, 12);
                    loaded.LiveStreamSeconds = Math.Clamp(loaded.LiveStreamSeconds, 1.0, 10.0);
                    loaded.LiveStreamMaxItems = Math.Clamp(loaded.LiveStreamMaxItems, 3, 16);
                    loaded.SessionIdleResetSeconds = Math.Clamp(loaded.SessionIdleResetSeconds, 5, 600);
                    loaded.SessionWindowMinutes = Math.Clamp(loaded.SessionWindowMinutes, 1, 120);
                    loaded.RecordClickThresholdMs = Math.Clamp(loaded.RecordClickThresholdMs, 40, 500);
                    loaded.CustomKpsThresholds ??= string.Empty;
                    return loaded;
                }
            }
        }
        catch
        {
            // 配置损坏时回退默认配置
        }

        var cfg = new AppConfig();
        cfg.Save();
        return cfg;
    }

    public void Save()
    {
        try
        {
            string path = ResolveConfigPath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // 忽略偶发磁盘写入失败
        }
    }
}
