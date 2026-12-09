// S39O-app-lifecycle: NekoDock 应用入口，负责单实例互斥、O(1) 零分配钩子热路径、统计录制与系统托盘联动
using System.Windows;
using NekoDock.Core;
using NekoDock.Models;
using NekoDock.UI;
using Forms = System.Windows.Forms;

namespace NekoDock;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private AppConfig _config = null!;
    private InputHook _inputHook = null!;
    private StatsAndRecorder _stats = null!;
    private MainWindow _mainWindow = null!;
    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _trayClickThroughItem;
    private Forms.ToolStripMenuItem? _trayRecordItem;

    // 预构建 O(1) 监控键查找表，消除钩子热路径 LINQ 分配
    private volatile Dictionary<int, string> _monitoredLookup = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && e.Args[0] == "--export-preview")
        {
            ExportPreviewScreenshots(e.Args[1]);
            Shutdown();
            return;
        }

        _singleInstanceMutex = new Mutex(true, "NekoDock_SingleInstance_Mutex", out bool isNew);
        if (!isNew)
        {
            System.Windows.MessageBox.Show("NekoDock 已经在后台运行，请查看右下角系统托盘图标。", "NekoDock", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _config = AppConfig.Load();
        RebuildMonitoredLookup();

        _stats = new StatsAndRecorder();
        _stats.ConfigureSessionPolicy(_config.SessionMode, _config.SessionIdleResetSeconds, _config.SessionWindowMinutes);
        _stats.ConfigureRecordingPolicy(_config.RecordAllKeys, _config.RecordSimplifyClicks, _config.RecordClickThresholdMs);
        _inputHook = new InputHook();

        _mainWindow = new MainWindow(
            _config,
            _inputHook,
            _stats,
            OpenSettings,
            ToggleClickThrough,
            ToggleRecording,
            ExitApp);

        _inputHook.KeyStateChanged += HandleGlobalKeyEvent;
        _inputHook.ToggleClickThroughShortcut += () => Dispatcher.BeginInvoke(ToggleClickThrough);
        _stats.RecordingStateChanged += isRec => Dispatcher.BeginInvoke(() =>
        {
            if (_trayRecordItem is not null)
            {
                _trayRecordItem.Checked = isRec;
                _trayRecordItem.Text = isRec ? "■ 停止操作流录制" : "● 开始操作流录制";
            }
        });

        _inputHook.Start();
        SetupTrayIcon();
        _mainWindow.Show();
    }

    private void RebuildMonitoredLookup()
    {
        var map = new Dictionary<int, string>(_config.Keys.Count + 6);
        foreach (var k in _config.Keys)
        {
            string label = string.IsNullOrWhiteSpace(k.Label)
                ? KeyCodeCatalog.GetDefaultMeta(k.VkCode).Label
                : k.Label;
            map[k.VkCode] = label;

            // 展开通用修饰键，保证热路径 O(1) 精确命中
            if (k.VkCode == 0x10) { map.TryAdd(0xA0, label); map.TryAdd(0xA1, label); }
            else if (k.VkCode == 0x11) { map.TryAdd(0xA2, label); map.TryAdd(0xA3, label); }
            else if (k.VkCode == 0x12) { map.TryAdd(0xA4, label); map.TryAdd(0xA5, label); }
        }
        _monitoredLookup = map;
    }

    private void HandleGlobalKeyEvent(int vkCode, bool isPressed)
    {
        bool isMonitored = _monitoredLookup.TryGetValue(vkCode, out string? customLabel);
        string label = customLabel ?? KeyCodeCatalog.GetDefaultMeta(vkCode).Label;

        _stats.RecordInput(vkCode, isPressed, label, isMonitored);
        _mainWindow.HandleKeyStateChanged(vkCode, isPressed);
    }

    private void SetupTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();

        var openSettingsItem = new Forms.ToolStripMenuItem("✦ 打开 NekoDock 设置中心");
        openSettingsItem.Click += (_, _) => Dispatcher.BeginInvoke(OpenSettings);
        menu.Items.Add(openSettingsItem);

        _trayRecordItem = new Forms.ToolStripMenuItem("● 开始操作流录制");
        _trayRecordItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleRecording);
        menu.Items.Add(_trayRecordItem);

        _trayClickThroughItem = new Forms.ToolStripMenuItem("鼠标穿透 (Ctrl+Alt+P)")
        {
            CheckOnClick = false,
            Checked = _config.ClickThrough
        };
        _trayClickThroughItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleClickThrough);
        menu.Items.Add(_trayClickThroughItem);

        var resetSessionItem = new Forms.ToolStripMenuItem("清零临时计数器");
        resetSessionItem.Click += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _stats.ResetSessionCounts();
            _mainWindow.RefreshCountsOnly();
        });
        menu.Items.Add(resetSessionItem);

        var centerItem = new Forms.ToolStripMenuItem("重置悬浮位置到底部居中");
        centerItem.Click += (_, _) => Dispatcher.BeginInvoke(CenterOverlay);
        menu.Items.Add(centerItem);

        menu.Items.Add(new Forms.ToolStripSeparator());

        var exitItem = new Forms.ToolStripMenuItem("退出 NekoDock");
        exitItem.Click += (_, _) => Dispatcher.BeginInvoke(ExitApp);
        menu.Items.Add(exitItem);

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = WindowInterop.LoadAppOrFallbackTrayIcon(),
            Text = "NekoDock · Gemini 猫萌按键悬浮（双击打开设置）",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(OpenSettings);
    }

    private void OpenSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _config,
            _inputHook,
            _stats,
            _mainWindow,
            () =>
            {
                RebuildMonitoredLookup();
                _stats.ConfigureSessionPolicy(_config.SessionMode, _config.SessionIdleResetSeconds, _config.SessionWindowMinutes);
                _stats.ConfigureRecordingPolicy(_config.RecordAllKeys, _config.RecordSimplifyClicks, _config.RecordClickThresholdMs);
                _mainWindow.ApplyConfig(_config);
                if (_trayClickThroughItem is not null)
                {
                    _trayClickThroughItem.Checked = _config.ClickThrough;
                }
            },
            CenterOverlay);

        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ToggleClickThrough()
    {
        _config.ClickThrough = !_config.ClickThrough;
        _config.Save();
        _mainWindow.ApplyConfig(_config);
        _settingsWindow?.SyncClickThroughFromOutside(_config.ClickThrough);

        if (_trayClickThroughItem is not null)
        {
            _trayClickThroughItem.Checked = _config.ClickThrough;
        }

        _trayIcon?.ShowBalloonTip(
            1400,
            "NekoDock",
            _config.ClickThrough ? "已开启鼠标穿透（Ctrl+Alt+P 可随时关闭）" : "已关闭鼠标穿透（可拖动或右键设置）",
            Forms.ToolTipIcon.Info);
    }

    private void ToggleRecording()
    {
        if (_stats.IsRecording)
        {
            var session = _stats.StopRecording();
            if (session is not null)
            {
                _trayIcon?.ShowBalloonTip(1600, "NekoDock 操作流录制已保存", session.SummaryTitle, Forms.ToolTipIcon.Info);
            }
        }
        else
        {
            _stats.StartRecording();
            _trayIcon?.ShowBalloonTip(1400, "NekoDock", "开始录制操作流…（右键或托盘可随时停止）", Forms.ToolTipIcon.Info);
        }
    }

    private void CenterOverlay()
    {
        _mainWindow.MoveToMonitor(_config.TargetMonitorDevice);
    }

    private void ExportPreviewScreenshots(string outputDir)
    {
        System.IO.Directory.CreateDirectory(outputDir);
        _config = new AppConfig
        {
            Layout = LayoutShape.KeyboardNatural,
            Theme = ThemePalette.StarlightNekoId,
            ShowKeyCatEars = true,
            ShowKeySparkle = true,
            ShowMiniRateHud = true,
            EnableLiveStream = true,
            CountBadge = CountBadgeMode.Session
        };
        RebuildMonitoredLookup();
        _stats = new StatsAndRecorder();
        _inputHook = new InputHook();

        // 模拟真实操作态：产生实时 KPS、计数与倒瀑布气泡
        int[] demoSeq = [0x57, 0x41, 0x53, 0x44, 0xA0, 0x57, 0x44, 0x20, 0x57, 0xA0, 0x44, 0x57, 0x41, 0x53, 0x57];
        foreach (int vk in demoSeq)
        {
            string lbl = _monitoredLookup.TryGetValue(vk, out var l) ? l : KeyCodeCatalog.GetDefaultMeta(vk).Label;
            _stats.RecordInput(vk, true, lbl, true);
        }

        _mainWindow = new MainWindow(_config, _inputHook, _stats, () => { }, () => { }, () => { }, () => { });
        _mainWindow.Left = -20000;
        _mainWindow.Top = -20000;
        _mainWindow.Show();
        _mainWindow.HandleKeyStateChanged(0x41, true);
        _mainWindow.HandleKeyStateChanged(0x41, false);
        _mainWindow.HandleKeyStateChanged(0x53, true);
        _mainWindow.HandleKeyStateChanged(0x53, false);
        _mainWindow.HandleKeyStateChanged(0xA0, true);
        _mainWindow.HandleKeyStateChanged(0x57, true);
        _mainWindow.RefreshCountsOnly();
        _mainWindow.UpdateLayout();
        RenderVisualToPng(_mainWindow, System.IO.Path.Combine(outputDir, "overlay-demo.png"), withBackdrop: true);

        var settings = new SettingsWindow(_config, _inputHook, _stats, _mainWindow, () => { }, () => { });
        settings.Left = -20000;
        settings.Top = -20000;
        settings.Show();
        settings.UpdateLayout();
        RenderVisualToPng(settings, System.IO.Path.Combine(outputDir, "settings-demo.png"), withBackdrop: false);

        settings.Close();
        _mainWindow.Close();
        _inputHook.Dispose();
        _stats.Dispose();
    }

    private static void RenderVisualToPng(Window win, string path, bool withBackdrop)
    {
        win.UpdateLayout();
        int w = Math.Max(1, (int)Math.Ceiling(win.ActualWidth));
        int h = Math.Max(1, (int)Math.Ceiling(win.ActualHeight));
        const double dpi = 144.0;
        double scale = dpi / 96.0;
        int pad = withBackdrop ? 32 : 0;

        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            if (withBackdrop)
            {
                var bg = new System.Windows.Media.LinearGradientBrush(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FF0B0D18"),
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FF18152B"),
                    new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
                dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, w + pad * 2, h + pad * 2), 20, 20);
            }
            var vb = new System.Windows.Media.VisualBrush(win) { Stretch = System.Windows.Media.Stretch.None };
            dc.DrawRectangle(vb, null, new Rect(pad, pad, w, h));
        }

        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling((w + pad * 2) * scale),
            (int)Math.Ceiling((h + pad * 2) * scale),
            dpi, dpi, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(dv);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = System.IO.File.Create(path);
        encoder.Save(fs);
    }

    private void ExitApp()
    {
        _settingsWindow?.Close();
        _inputHook.Dispose();
        _stats.Dispose();

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
