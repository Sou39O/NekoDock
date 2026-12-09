// S39O-layout-engine: 按键分布几何布局引擎，支持天然物理键盘错位排布与多种现代悬浮形状
using NekoDock.Models;

namespace NekoDock.Core;

public readonly record struct KeyPlacement(double X, double Y, double Width, double Height);

public readonly record struct LayoutResult(IReadOnlyList<KeyPlacement> Placements, double TotalWidth, double TotalHeight);

public static class LayoutEngine
{
    public const double UnitWidth = 56.0;
    public const double UnitHeight = 58.0;

    // 物理键盘标准坐标表 (ColUnits, RowIndex)
    private static readonly Dictionary<int, (double Col, int Row)> PhysicalMap = new()
    {
        // Row 0: 功能行
        [0x1B] = (0.0, 0),
        [0x70] = (1.6, 0), [0x71] = (2.6, 0), [0x72] = (3.6, 0), [0x73] = (4.6, 0),
        [0x74] = (6.0, 0), [0x75] = (7.0, 0), [0x76] = (8.0, 0), [0x77] = (9.0, 0),
        [0x78] = (10.4, 0), [0x79] = (11.4, 0), [0x7A] = (12.4, 0), [0x7B] = (13.4, 0),

        // Row 1: 数字行
        [0xC0] = (0.0, 1),
        [0x31] = (1.0, 1), [0x32] = (2.0, 1), [0x33] = (3.0, 1), [0x34] = (4.0, 1), [0x35] = (5.0, 1),
        [0x36] = (6.0, 1), [0x37] = (7.0, 1), [0x38] = (8.0, 1), [0x39] = (9.0, 1), [0x30] = (10.0, 1),
        [0xBD] = (11.0, 1), [0xBB] = (12.0, 1), [0x08] = (13.0, 1),

        // Row 2: QWERTY 行（相对数字行错位 +0.4u）
        [0x09] = (0.0, 2),
        [0x51] = (1.45, 2), [0x57] = (2.45, 2), [0x45] = (3.45, 2), [0x52] = (4.45, 2), [0x54] = (5.45, 2),
        [0x59] = (6.45, 2), [0x55] = (7.45, 2), [0x49] = (8.45, 2), [0x4F] = (9.45, 2), [0x50] = (10.45, 2),
        [0xDB] = (11.45, 2), [0xDD] = (12.45, 2), [0xDC] = (13.45, 2),

        // Row 3: ASDF 行（错位 +0.7u）
        [0x14] = (0.0, 3),
        [0x41] = (1.7, 3), [0x53] = (2.7, 3), [0x44] = (3.7, 3), [0x46] = (4.7, 3), [0x47] = (5.7, 3),
        [0x48] = (6.7, 3), [0x4A] = (7.7, 3), [0x4B] = (8.7, 3), [0x4C] = (9.7, 3),
        [0xBA] = (10.7, 3), [0xDE] = (11.7, 3), [0x0D] = (12.7, 3),

        // Row 4: ZXCV 行（错位 +1.15u）
        [0xA0] = (0.55, 4), [0x10] = (0.55, 4),
        [0x5A] = (2.2, 4), [0x58] = (3.2, 4), [0x43] = (4.2, 4), [0x56] = (5.2, 4), [0x42] = (6.2, 4),
        [0x4E] = (7.2, 4), [0x4D] = (8.2, 4),
        [0xBC] = (9.2, 4), [0xBE] = (10.2, 4), [0xBF] = (11.2, 4),
        [0xA1] = (12.2, 4),

        // Row 5: 底部功能与空格行
        [0xA2] = (0.55, 5), [0x11] = (0.55, 5),
        [0x5B] = (2.05, 5),
        [0xA4] = (3.4, 5), [0x12] = (3.4, 5),
        [0x20] = (3.2, 5), // 仅与 WASD 共存时天然居中偏下；若存在 Alt 会自动防重叠
        [0xA5] = (9.6, 5),
        [0x5C] = (11.0, 5),
        [0xA3] = (12.4, 5),

        // 方向键倒 T 区
        [0x26] = (15.5, 4),
        [0x25] = (14.5, 5), [0x28] = (15.5, 5), [0x27] = (16.5, 5),

        // 编辑区
        [0x2D] = (14.5, 1), [0x24] = (15.5, 1), [0x21] = (16.5, 1),
        [0x2E] = (14.5, 2), [0x23] = (15.5, 2), [0x22] = (16.5, 2),

        // 小键盘
        [0x67] = (18.0, 2), [0x68] = (19.0, 2), [0x69] = (20.0, 2),
        [0x64] = (18.0, 3), [0x65] = (19.0, 3), [0x66] = (20.0, 3),
        [0x61] = (18.0, 4), [0x62] = (19.0, 4), [0x63] = (20.0, 4),
        [0x60] = (18.0, 5), [0x6E] = (20.0, 5),
    };

    private static readonly Dictionary<int, (double Col, int Row)> MouseMap = new()
    {
        [0x01] = (0.0, 0),
        [0x04] = (1.3, 0),
        [0x02] = (2.6, 0),
        [0x05] = (0.0, 1),
        [0x06] = (1.3, 1),
    };

    public static LayoutResult Compute(IReadOnlyList<KeyItemConfig> keys, LayoutShape shape, double spacing, int columns)
    {
        if (keys.Count == 0)
        {
            return new LayoutResult([], 0, 0);
        }

        return shape switch
        {
            LayoutShape.Horizontal => ComputeHorizontal(keys, spacing),
            LayoutShape.Vertical => ComputeVertical(keys, spacing),
            LayoutShape.Grid => ComputeGrid(keys, spacing, Math.Max(1, columns)),
            LayoutShape.StaggeredArc => ComputeStaggeredArc(keys, spacing),
            LayoutShape.CustomFree => ComputeCustomFree(keys, spacing),
            _ => ComputeKeyboardNatural(keys, spacing)
        };
    }

    private static LayoutResult ComputeCustomFree(IReadOnlyList<KeyItemConfig> keys, double spacing)
    {
        var fallback = ComputeKeyboardNatural(keys, spacing);
        var raw = new (double X, double Y, double W)[keys.Count];
        for (int i = 0; i < keys.Count; i++)
        {
            double w = KeyPixelWidth(keys[i]);
            double x = keys[i].CustomX ?? fallback.Placements[i].X;
            double y = keys[i].CustomY ?? fallback.Placements[i].Y;
            raw[i] = (x, y, w);
        }

        double minX = raw.Min(p => p.X);
        double minY = raw.Min(p => p.Y);
        double totalW = 0;
        double totalH = 0;
        var list = new List<KeyPlacement>(keys.Count);
        for (int i = 0; i < keys.Count; i++)
        {
            double nx = Math.Round(raw[i].X - minX);
            double ny = Math.Round(raw[i].Y - minY);
            list.Add(new KeyPlacement(nx, ny, raw[i].W, UnitHeight));
            totalW = Math.Max(totalW, nx + raw[i].W);
            totalH = Math.Max(totalH, ny + UnitHeight);
        }
        return new LayoutResult(list, totalW, totalH);
    }

    private static double KeyPixelWidth(KeyItemConfig k) =>
        Math.Round(UnitWidth * Math.Clamp(k.WidthUnits <= 0 ? 1.0 : k.WidthUnits, 0.8, 3.0));

    private static LayoutResult ComputeHorizontal(IReadOnlyList<KeyItemConfig> keys, double spacing)
    {
        var list = new List<KeyPlacement>(keys.Count);
        double x = 0;
        for (int i = 0; i < keys.Count; i++)
        {
            double w = KeyPixelWidth(keys[i]);
            list.Add(new KeyPlacement(x, 0, w, UnitHeight));
            x += w + (i < keys.Count - 1 ? spacing : 0);
        }
        return new LayoutResult(list, x, UnitHeight);
    }

    private static LayoutResult ComputeVertical(IReadOnlyList<KeyItemConfig> keys, double spacing)
    {
        var list = new List<KeyPlacement>(keys.Count);
        double maxW = keys.Max(KeyPixelWidth);
        double y = 0;
        for (int i = 0; i < keys.Count; i++)
        {
            double w = KeyPixelWidth(keys[i]);
            double x = (maxW - w) / 2.0;
            list.Add(new KeyPlacement(x, y, w, UnitHeight));
            y += UnitHeight + (i < keys.Count - 1 ? spacing : 0);
        }
        return new LayoutResult(list, maxW, y);
    }

    private static LayoutResult ComputeGrid(IReadOnlyList<KeyItemConfig> keys, double spacing, int cols)
    {
        var list = new List<KeyPlacement>(keys.Count);
        double x = 0;
        double y = 0;
        double maxW = 0;
        int col = 0;

        for (int i = 0; i < keys.Count; i++)
        {
            double w = KeyPixelWidth(keys[i]);
            if (col >= cols)
            {
                maxW = Math.Max(maxW, x - spacing);
                x = 0;
                y += UnitHeight + spacing;
                col = 0;
            }
            list.Add(new KeyPlacement(x, y, w, UnitHeight));
            x += w + spacing;
            col++;
        }

        maxW = Math.Max(maxW, x - spacing);
        return new LayoutResult(list, Math.Max(0, maxW), y + UnitHeight);
    }

    // 猫耳微弧形阶梯排布：中间略低、两侧轻盈上扬，富有节奏感
    private static LayoutResult ComputeStaggeredArc(IReadOnlyList<KeyItemConfig> keys, double spacing)
    {
        var list = new List<KeyPlacement>(keys.Count);
        double x = 0;
        double mid = (keys.Count - 1) / 2.0;
        double maxLift = Math.Min(18.0, keys.Count * 2.8);
        double maxY = 0;

        for (int i = 0; i < keys.Count; i++)
        {
            double w = KeyPixelWidth(keys[i]);
            double norm = mid <= 0 ? 0 : (i - mid) / mid; // -1 .. 1
            double y = (1.0 - norm * norm) * maxLift; // 两侧在 y=0 处上扬，中间下沉呈猫耳微弧
            list.Add(new KeyPlacement(x, Math.Round(y), w, UnitHeight));
            maxY = Math.Max(maxY, Math.Round(y) + UnitHeight);
            x += w + (i < keys.Count - 1 ? spacing : 0);
        }

        return new LayoutResult(list, x, maxY);
    }

    // 天然物理键盘分布：保留真实行列错位，压缩空行并防同键重叠，鼠标按键优雅置于右侧
    private static LayoutResult ComputeKeyboardNatural(IReadOnlyList<KeyItemConfig> keys, double spacing)
    {
        double pitchX = UnitWidth + spacing;
        double pitchY = UnitHeight + spacing;

        var rawPos = new (double X, double Y, double W, bool IsMouse)[keys.Count];
        var usedKeyboardRows = new SortedSet<int>();
        var rowRightEdge = new Dictionary<int, double>();

        // 1. 先收集出现的键盘行，便于压缩空行
        foreach (var k in keys)
        {
            if (PhysicalMap.TryGetValue(k.VkCode, out var pm))
            {
                usedKeyboardRows.Add(pm.Row);
            }
        }

        var rowYMap = new Dictionary<int, double>();
        double curY = 0;
        int? prevRow = null;
        foreach (int r in usedKeyboardRows)
        {
            if (prevRow.HasValue)
            {
                int gap = r - prevRow.Value;
                curY += gap == 1 ? pitchY : pitchY + spacing * 1.1;
            }
            rowYMap[r] = curY;
            prevRow = r;
        }

        double maxKeyboardRight = 0;
        double minKeyboardX = double.PositiveInfinity;
        bool hasKeyboard = false;
        var unknownIndices = new List<int>();
        var mouseIndices = new List<int>();

        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            double w = KeyPixelWidth(k);

            if (PhysicalMap.TryGetValue(k.VkCode, out var pm))
            {
                double x = Math.Round(pm.Col * pitchX);
                double y = rowYMap[pm.Row];

                // 若用户同时选了 Alt + Space 或重复录制同一键，自动右移避免重叠
                if (rowRightEdge.TryGetValue(pm.Row, out double prevRight) && x < prevRight + spacing)
                {
                    // 只对同一行相交的才推开（按物理列顺序一般不会，除非同键或宽键）
                    bool overlaps = false;
                    for (int j = 0; j < i; j++)
                    {
                        if (!rawPos[j].IsMouse && Math.Abs(rawPos[j].Y - y) < 1 &&
                            x < rawPos[j].X + rawPos[j].W + spacing * 0.6 &&
                            x + w + spacing * 0.6 > rawPos[j].X)
                        {
                            overlaps = true;
                            x = Math.Max(x, rawPos[j].X + rawPos[j].W + spacing);
                        }
                    }
                    if (!overlaps) rowRightEdge[pm.Row] = Math.Max(prevRight, x + w);
                    else rowRightEdge[pm.Row] = Math.Max(prevRight, x + w);
                }
                else
                {
                    rowRightEdge[pm.Row] = x + w;
                }

                rawPos[i] = (x, y, w, false);
                minKeyboardX = Math.Min(minKeyboardX, x);
                maxKeyboardRight = Math.Max(maxKeyboardRight, x + w);
                hasKeyboard = true;
            }
            else if (MouseMap.ContainsKey(k.VkCode))
            {
                mouseIndices.Add(i);
            }
            else
            {
                unknownIndices.Add(i);
            }
        }

        // 2. 放置鼠标键区（紧贴键盘区右侧，保留优雅分组间隔）
        double mouseBaseX = hasKeyboard ? maxKeyboardRight + spacing * 2.2 : 0;
        double mouseBaseY = 0;
        double maxMouseRight = mouseBaseX;
        foreach (int idx in mouseIndices)
        {
            var k = keys[idx];
            double w = KeyPixelWidth(k);
            var mm = MouseMap[k.VkCode];
            double x = Math.Round(mouseBaseX + mm.Col * pitchX);
            double y = Math.Round(mouseBaseY + mm.Row * pitchY);
            rawPos[idx] = (x, y, w, true);
            maxMouseRight = Math.Max(maxMouseRight, x + w);
        }

        // 3. 未知键排在最右侧
        double extraX = Math.Max(hasKeyboard ? maxKeyboardRight : 0, maxMouseRight);
        if (extraX > 0) extraX += spacing * 1.5;
        foreach (int idx in unknownIndices)
        {
            double w = KeyPixelWidth(keys[idx]);
            rawPos[idx] = (extraX, 0, w, false);
            extraX += w + spacing;
        }

        // 4. 归一化原点到 (0, 0)
        double minX = rawPos.Min(p => p.X);
        double minY = rawPos.Min(p => p.Y);
        double totalW = 0;
        double totalH = 0;
        var placements = new List<KeyPlacement>(keys.Count);

        for (int i = 0; i < keys.Count; i++)
        {
            double nx = Math.Round(rawPos[i].X - minX);
            double ny = Math.Round(rawPos[i].Y - minY);
            placements.Add(new KeyPlacement(nx, ny, rawPos[i].W, UnitHeight));
            totalW = Math.Max(totalW, nx + rawPos[i].W);
            totalH = Math.Max(totalH, ny + UnitHeight);
        }

        return new LayoutResult(placements, totalW, totalH);
    }
}
