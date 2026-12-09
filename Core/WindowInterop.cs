// S39O-window-interop: Win32 透明置顶、不抢焦点、鼠标穿透扩展样式与矢量托盘猫耳星芒图标生成
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace NekoDock.Core;

public static class WindowInterop
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExLayered = 0x00080000;
    private const int WsExNoActivate = 0x08000000;

    private static readonly IntPtr HwndTopMost = new(-1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    public static void ApplyOverlayStyles(Window window, bool clickThrough)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        int exStyle = GetWindowLong(hwnd, GwlExStyle);
        exStyle |= WsExToolWindow | WsExNoActivate | WsExLayered;

        if (clickThrough)
            exStyle |= WsExTransparent;
        else
            exStyle &= ~WsExTransparent;

        SetWindowLong(hwnd, GwlExStyle, exStyle);
        EnsureTopmost(window);
    }

    public static void SetClickThrough(Window window, bool clickThrough)
    {
        ApplyOverlayStyles(window, clickThrough);
    }

    public static void EnsureTopmost(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public static Icon LoadAppOrFallbackTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Images/nekodock.ico"));
            if (streamInfo?.Stream is not null)
            {
                using var s = streamInfo.Stream;
                return new Icon(s, new System.Drawing.Size(32, 32));
            }
        }
        catch { }
        return CreateNekoTrayIcon();
    }

    // 程序化绘制极简 Gemini 星芒猫耳托盘图标（兜底方案）
    public static Icon CreateNekoTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new LinearGradientBrush(
                new Rectangle(0, 0, 32, 32),
                Color.FromArgb(255, 114, 147, 255),
                Color.FromArgb(255, 209, 122, 255),
                45f);

            // 猫耳外轮廓 + 圆润猫头
            using var path = new GraphicsPath();
            path.AddPolygon(new[]
            {
                new PointF(5, 13),
                new PointF(6, 4),
                new PointF(13, 10),
                new PointF(19, 10),
                new PointF(26, 4),
                new PointF(27, 13),
                new PointF(28, 22),
                new PointF(23, 28),
                new PointF(9, 28),
                new PointF(4, 22),
            });
            g.FillPath(bgBrush, path);

            // 居中 Gemini 四芒星
            using var starBrush = new SolidBrush(Color.White);
            var star = new[]
            {
                new PointF(16, 12.5f),
                new PointF(17.7f, 17.3f),
                new PointF(22.5f, 19.0f),
                new PointF(17.7f, 20.7f),
                new PointF(16, 25.5f),
                new PointF(14.3f, 20.7f),
                new PointF(9.5f, 19.0f),
                new PointF(14.3f, 17.3f),
            };
            g.FillPolygon(starBrush, star);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
