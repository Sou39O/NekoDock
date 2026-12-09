// S39O-input-hook: Win32 低级键盘与鼠标全局钩子，提供零延迟按下/松开通知与一次性按键录制
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NekoDock.Core;

public sealed class InputHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;

    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmXButtonDown = 0x020B;
    private const int WmXButtonUp = 0x020C;

    private const int VkLButton = 0x01;
    private const int VkRButton = 0x02;
    private const int VkMButton = 0x04;
    private const int VkXButton1 = 0x05;
    private const int VkXButton2 = 0x06;
    private const int VkLCtrl = 0xA2;
    private const int VkRCtrl = 0xA3;
    private const int VkLAlt = 0xA4;
    private const int VkRAlt = 0xA5;
    private const int VkP = 0x50;

    private delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

    // 必须持有委托强引用，避免被 GC 回收导致钩子崩溃
    private readonly LowLevelHookProc _keyboardProc;
    private readonly LowLevelHookProc _mouseProc;
    private IntPtr _keyboardHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    private readonly HashSet<int> _pressedCodes = [];
    private Action<int>? _captureCallback;
    private long _captureMouseArmTick;
    private bool _disposed;

    public event Action<int, bool>? KeyStateChanged;
    public event Action? ToggleClickThroughShortcut;

    public bool IsCapturing => _captureCallback is not null;

    public InputHook()
    {
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
    }

    public void Start()
    {
        if (_keyboardHookId != IntPtr.Zero) return;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        IntPtr moduleHandle = module is not null ? GetModuleHandle(module.ModuleName) : IntPtr.Zero;

        _keyboardHookId = SetWindowsHookEx(WhKeyboardLl, _keyboardProc, moduleHandle, 0);
        _mouseHookId = SetWindowsHookEx(WhMouseLl, _mouseProc, moduleHandle, 0);
    }

    public void BeginCapture(Action<int> onCaptured, int mouseArmDelayMs = 220)
    {
        _captureCallback = onCaptured;
        _captureMouseArmTick = Environment.TickCount64 + mouseArmDelayMs;
    }

    public void CancelCapture()
    {
        _captureCallback = null;
    }

    public void ResetAllStates()
    {
        if (_pressedCodes.Count == 0) return;
        var active = _pressedCodes.ToArray();
        _pressedCodes.Clear();
        foreach (int vk in active)
        {
            KeyStateChanged?.Invoke(vk, false);
        }
    }

    public bool IsPressed(int vkCode) => _pressedCodes.Contains(vkCode);

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            bool isDown = msg == WmKeyDown || msg == WmSysKeyDown;
            bool isUp = msg == WmKeyUp || msg == WmSysKeyUp;

            if (isDown || isUp)
            {
                var info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                int vk = (int)info.VkCode;

                if (isDown && _captureCallback is not null)
                {
                    var cb = _captureCallback;
                    _captureCallback = null;
                    cb(vk);
                }
                else
                {
                    UpdateState(vk, isDown);

                    // 全局快捷键 Ctrl + Alt + P 切换鼠标穿透
                    if (isDown && vk == VkP &&
                        (_pressedCodes.Contains(VkLCtrl) || _pressedCodes.Contains(VkRCtrl)) &&
                        (_pressedCodes.Contains(VkLAlt) || _pressedCodes.Contains(VkRAlt)))
                    {
                        ToggleClickThroughShortcut?.Invoke();
                    }
                }
            }
        }

        return CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            int vk = 0;
            bool isDown = false;

            switch (msg)
            {
                case WmLButtonDown:
                    vk = VkLButton; isDown = true; break;
                case WmLButtonUp:
                    vk = VkLButton; isDown = false; break;
                case WmRButtonDown:
                    vk = VkRButton; isDown = true; break;
                case WmRButtonUp:
                    vk = VkRButton; isDown = false; break;
                case WmMButtonDown:
                    vk = VkMButton; isDown = true; break;
                case WmMButtonUp:
                    vk = VkMButton; isDown = false; break;
                case WmXButtonDown:
                case WmXButtonUp:
                    var ms = Marshal.PtrToStructure<MsLlHookStruct>(lParam);
                    int xBtn = (int)((ms.MouseData >> 16) & 0xFFFF);
                    vk = xBtn == 1 ? VkXButton1 : VkXButton2;
                    isDown = msg == WmXButtonDown;
                    break;
            }

            if (vk != 0)
            {
                if (isDown && _captureCallback is not null)
                {
                    // 避免点击“录制按键”按钮那一下鼠标左键被立即误录
                    if (vk != VkLButton || Environment.TickCount64 >= _captureMouseArmTick)
                    {
                        var cb = _captureCallback;
                        _captureCallback = null;
                        cb(vk);
                    }
                }
                else
                {
                    UpdateState(vk, isDown);
                }
            }
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private void UpdateState(int vk, bool isDown)
    {
        if (isDown)
        {
            // 去重：长按系统自动连发 WM_KEYDOWN 时不重复通知 UI
            if (_pressedCodes.Add(vk))
            {
                KeyStateChanged?.Invoke(vk, true);
            }
        }
        else
        {
            if (_pressedCodes.Remove(vk))
            {
                KeyStateChanged?.Invoke(vk, false);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_keyboardHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsLlHookStruct
    {
        public PointStruct Pt;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
