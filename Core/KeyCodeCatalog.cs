// S39O-keycode-catalog: Win32 虚拟键码到键帽短标签、推荐宽度与通用修饰键映射表
namespace NekoDock.Core;

public static class KeyCodeCatalog
{
    private static readonly Dictionary<int, (string Label, double WidthUnits)> KnownKeys = new()
    {
        // 鼠标按键
        [0x01] = ("LMB", 1.25),
        [0x02] = ("RMB", 1.25),
        [0x04] = ("MMB", 1.25),
        [0x05] = ("X1", 1.1),
        [0x06] = ("X2", 1.1),

        // 常用功能与控制键
        [0x08] = ("⌫", 1.4),
        [0x09] = ("TAB", 1.4),
        [0x0D] = ("ENTER", 1.65),
        [0x10] = ("SHIFT", 1.6),
        [0x11] = ("CTRL", 1.45),
        [0x12] = ("ALT", 1.35),
        [0x14] = ("CAPS", 1.5),
        [0x1B] = ("ESC", 1.25),
        [0x20] = ("SPACE", 2.2),
        [0x21] = ("PGUP", 1.25),
        [0x22] = ("PGDN", 1.25),
        [0x23] = ("END", 1.2),
        [0x24] = ("HOME", 1.3),
        [0x25] = ("←", 1.0),
        [0x26] = ("↑", 1.0),
        [0x27] = ("→", 1.0),
        [0x28] = ("↓", 1.0),
        [0x2C] = ("PRTSC", 1.4),
        [0x2D] = ("INS", 1.2),
        [0x2E] = ("DEL", 1.2),

        // 左右修饰键
        [0x5B] = ("WIN", 1.3),
        [0x5C] = ("R-WIN", 1.4),
        [0xA0] = ("SHIFT", 1.6),
        [0xA1] = ("R-SHF", 1.6),
        [0xA2] = ("CTRL", 1.45),
        [0xA3] = ("R-CTL", 1.45),
        [0xA4] = ("ALT", 1.35),
        [0xA5] = ("R-ALT", 1.35),

        // 标点符号
        [0xBA] = (";", 1.0),
        [0xBB] = ("=", 1.0),
        [0xBC] = (",", 1.0),
        [0xBD] = ("-", 1.0),
        [0xBE] = (".", 1.0),
        [0xBF] = ("/", 1.0),
        [0xC0] = ("`", 1.0),
        [0xDB] = ("[", 1.0),
        [0xDC] = ("\\", 1.0),
        [0xDD] = ("]", 1.0),
        [0xDE] = ("'", 1.0),

        // 小键盘
        [0x6A] = ("N*", 1.0),
        [0x6B] = ("N+", 1.0),
        [0x6D] = ("N-", 1.0),
        [0x6E] = ("N.", 1.0),
        [0x6F] = ("N/", 1.0),
    };

    public static (string Label, double WidthUnits) GetDefaultMeta(int vkCode)
    {
        if (KnownKeys.TryGetValue(vkCode, out var meta))
        {
            return meta;
        }

        // 数字 0-9
        if (vkCode is >= 0x30 and <= 0x39)
        {
            return (((char)vkCode).ToString(), 1.0);
        }

        // 字母 A-Z
        if (vkCode is >= 0x41 and <= 0x5A)
        {
            return (((char)vkCode).ToString(), 1.0);
        }

        // 小键盘 0-9
        if (vkCode is >= 0x60 and <= 0x69)
        {
            return ($"N{vkCode - 0x60}", 1.0);
        }

        // F1-F24
        if (vkCode is >= 0x70 and <= 0x87)
        {
            return ($"F{vkCode - 0x70 + 1}", 1.1);
        }

        return ($"0x{vkCode:X2}", 1.25);
    }

    public static string DescribeVk(int vkCode)
    {
        var (label, _) = GetDefaultMeta(vkCode);
        return $"{label} (0x{vkCode:X2})";
    }

    // 当用户配置了通用修饰键 VK_SHIFT/CTRL/ALT 时，兼容左右两个实际硬件键码
    public static bool MatchesVk(int configuredVk, int incomingVk)
    {
        if (configuredVk == incomingVk) return true;
        return configuredVk switch
        {
            0x10 => incomingVk is 0xA0 or 0xA1,
            0x11 => incomingVk is 0xA2 or 0xA3,
            0x12 => incomingVk is 0xA4 or 0xA5,
            _ => false
        };
    }
}
