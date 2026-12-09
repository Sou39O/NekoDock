// S39O-overlay-window: 无底托独立猫萌键帽悬浮主窗，支持自由拖拽布局编辑、组件偏移、多显示器切换与自适应节能刷新
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NekoDock.Core;
using NekoDock.Models;
using Forms = System.Windows.Forms;
using MediaBrushes = System.Windows.Media.Brushes;

namespace NekoDock.UI;

public partial class MainWindow : Window
{
    private const double TopStageSlotHeight = 164.0;
    private static readonly TimeSpan ActiveTickInterval = TimeSpan.FromMilliseconds(45);
    private static readonly TimeSpan IdleTickInterval = TimeSpan.FromMilliseconds(350);

    private readonly AppConfig _config;
    private readonly InputHook _inputHook;
    private readonly StatsAndRecorder _stats;
    private readonly Action _openSettingsAction;
    private readonly Action _toggleClickThroughAction;
    private readonly Action _toggleRecordingAction;
    private readonly Action _exitAction;

    private readonly ObservableCollection<KeyCapViewModel> _keyCaps = [];
    private readonly ObservableCollection<LiveStreamBubble> _liveBubbles = [];
    private readonly DispatcherTimer _uiTicker;
    private readonly Random _rng = new();

    private ThemePalette _palette;
    private bool _lastTopStageVisible = true;
    private bool _isWindowLoaded;
    private int _lastDisplayedKps = -1;
    private int _lastDisplayedTier = -1;

    // 自定义分布自由编辑模式状态
    private bool _isEditLayoutMode;
    private KeyCapViewModel? _draggingCap;
    private System.Windows.Point _dragStartMouse;
    private double _dragStartX;
    private double _dragStartY;

    public bool IsEditLayoutMode => _isEditLayoutMode;
    public event Action<bool>? EditLayoutModeChanged;

    public MainWindow(
        AppConfig config,
        InputHook inputHook,
        StatsAndRecorder stats,
        Action openSettingsAction,
        Action toggleClickThroughAction,
        Action toggleRecordingAction,
        Action exitAction)
    {
        InitializeComponent();

        _config = config;
        _inputHook = inputHook;
        _stats = stats;
        _openSettingsAction = openSettingsAction;
        _toggleClickThroughAction = toggleClickThroughAction;
        _toggleRecordingAction = toggleRecordingAction;
        _exitAction = exitAction;
        _palette = ThemePalette.Resolve(_config);

        KeysItemsControl.ItemsSource = _keyCaps;
        LiveStreamControl.ItemsSource = _liveBubbles;

        SourceInitialized += (_, _) => WindowInterop.ApplyOverlayStyles(this, _config.ClickThrough);
        Loaded += (_, _) =>
        {
            _isWindowLoaded = true;
            RestoreWindowPosition();
        };

        _uiTicker = new DispatcherTimer { Interval = IdleTickInterval };
        _uiTicker.Tick += (_, _) => RefreshLiveHudAndStream(fromKeyPress: false);
        _uiTicker.Start();

        _lastTopStageVisible = _config.EnableLiveStream || _config.ShowMiniRateHud;
        ApplyConfig(_config);
    }

    public void SetEditLayoutMode(bool enabled)
    {
        if (enabled)
        {
            // 若尚未有自定义坐标，先拷贝当前排布作为起点
            var currentLayout = LayoutEngine.Compute(_config.Keys, _config.Layout, _config.KeySpacing, _config.Columns);
            for (int i = 0; i < _config.Keys.Count; i++)
            {
                _config.Keys[i].CustomX ??= currentLayout.Placements[i].X;
                _config.Keys[i].CustomY ??= currentLayout.Placements[i].Y;
            }
            _config.Layout = LayoutShape.CustomFree;
            if (_config.ClickThrough)
            {
                _config.ClickThrough = false;
            }
            _config.Save();
        }
        else if (_isEditLayoutMode)
        {
            // 退出编辑模式时归一化坐标并持久化
            NormalizeAndSaveCustomPositions();
        }

        _isEditLayoutMode = enabled;
        EditModeBanner.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        EditModeBorder.BorderThickness = enabled ? new Thickness(1.5) : new Thickness(0);
        EditModeBorder.BorderBrush = enabled ? _palette.CapsuleBorder : MediaBrushes.Transparent;
        EditModeBorder.Background = enabled ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(46, 20, 24, 42)) : MediaBrushes.Transparent;
        EditModeBorder.Padding = enabled ? new Thickness(12, 10, 12, 12) : new Thickness(0);

        ApplyConfig(_config);
        EditLayoutModeChanged?.Invoke(enabled);
    }

    public void MoveToMonitor(string deviceName)
    {
        var screen = Forms.Screen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                     ?? Forms.Screen.PrimaryScreen;
        if (screen is null) return;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        double waLeft = screen.WorkingArea.Left / dpiX;
        double waTop = screen.WorkingArea.Top / dpiY;
        double waWidth = screen.WorkingArea.Width / dpiX;
        double waHeight = screen.WorkingArea.Height / dpiY;

        UpdateLayout();
        Left = waLeft + (waWidth - ActualWidth) / 2.0;
        Top = waTop + waHeight - ActualHeight - 56.0;

        _config.TargetMonitorDevice = screen.DeviceName;
        _config.WindowLeft = Left;
        _config.WindowTop = Top;
        _config.Save();
    }

    public void ApplyConfig(AppConfig config)
    {
        _palette = ThemePalette.Resolve(config);

        var layout = LayoutEngine.Compute(config.Keys, config.Layout, config.KeySpacing, config.Columns);

        _keyCaps.Clear();
        for (int i = 0; i < config.Keys.Count; i++)
        {
            var item = config.Keys[i];
            var vm = new KeyCapViewModel(
                i,
                item,
                layout.Placements[i],
                _palette,
                config.ShowKeyCatEars,
                config.ShowKeySparkle,
                config.CountBadge,
                _stats.GetKeyCount(item.VkCode, config.CountBadge))
            {
                IsPressed = _inputHook.IsPressed(item.VkCode)
            };
            _keyCaps.Add(vm);
        }

        double keysWidth = Math.Max(48, layout.TotalWidth);
        double keysHeight = Math.Max(58, layout.TotalHeight);
        // 编辑模式下给画布预留四周拖拽余量
        KeysItemsControl.Width = _isEditLayoutMode ? Math.Max(340, keysWidth + 90) : keysWidth;
        KeysItemsControl.Height = _isEditLayoutMode ? Math.Max(180, keysHeight + 70) : keysHeight;
        KeysItemsControl.Margin = new Thickness(0, config.ShowKeyCatEars ? 8 : 0, 0, 0);

        TopStageHost.Width = Math.Max(336, keysWidth);

        bool topVisible = config.EnableLiveStream || config.ShowMiniRateHud;
        if (_isWindowLoaded && _lastTopStageVisible != topVisible)
        {
            double deltaY = TopStageSlotHeight * config.Scale;
            Top += topVisible ? -deltaY : deltaY;
            _config.WindowTop = Top;
            _config.Save();
        }
        _lastTopStageVisible = topVisible;

        TopStageHost.Visibility = topVisible ? Visibility.Visible : Visibility.Collapsed;
        KpsComboHost.Visibility = config.ShowMiniRateHud ? Visibility.Visible : Visibility.Collapsed;
        LiveStreamHost.Visibility = config.EnableLiveStream ? Visibility.Visible : Visibility.Collapsed;
        if (!config.EnableLiveStream)
        {
            _liveBubbles.Clear();
        }

        // 组件位置微调偏移
        KpsUserOffset.X = config.KpsOffsetX;
        KpsUserOffset.Y = config.KpsOffsetY;
        StreamUserOffset.X = config.StreamOffsetX;
        StreamUserOffset.Y = config.StreamOffsetY;
        BottomStatsUserOffset.X = config.BottomStatsOffsetX;
        BottomStatsUserOffset.Y = config.BottomStatsOffsetY;

        RootScale.ScaleX = config.Scale;
        RootScale.ScaleY = config.Scale;
        Opacity = config.Opacity;

        BottomStatsHost.Visibility = config.ShowMiniRateHud ? Visibility.Visible : Visibility.Collapsed;
        SessionStatPill.Background = _palette.CapsuleBackground;
        SessionStatPill.BorderBrush = _palette.CapsuleBorder;
        SessionStatText.Foreground = _palette.KeyIdleForeground;

        LifetimeStatPill.Background = _palette.CapsuleBackground;
        LifetimeStatPill.BorderBrush = _palette.CapsuleBorder;
        LifetimeStatText.Foreground = _palette.KeyIdleForeground;

        _lastDisplayedTier = -1;
        RefreshLiveHudAndStream(fromKeyPress: false);
        WindowInterop.SetClickThrough(this, config.ClickThrough && !_isEditLayoutMode);
    }

    public void RefreshCountsOnly()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(RefreshCountsOnly);
            return;
        }

        for (int i = 0; i < _keyCaps.Count; i++)
        {
            _keyCaps[i].DisplayCount = _stats.GetKeyCount(_keyCaps[i].VkCode, _config.CountBadge);
        }
        RefreshLiveHudAndStream(fromKeyPress: false);
    }

    public void HandleKeyStateChanged(int vkCode, bool isPressed)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Send, () => HandleKeyStateChanged(vkCode, isPressed));
            return;
        }

        string? matchedLabel = null;
        for (int i = 0; i < _keyCaps.Count; i++)
        {
            var cap = _keyCaps[i];
            if (KeyCodeCatalog.MatchesVk(cap.VkCode, vkCode))
            {
                cap.IsPressed = isPressed;
                matchedLabel ??= cap.Label;
                if (isPressed && _config.CountBadge != CountBadgeMode.None)
                {
                    cap.DisplayCount = _stats.GetKeyCount(cap.VkCode, _config.CountBadge);
                }
            }
        }

        if (isPressed)
        {
            // 有按键输入立即切回 45ms 高帧刷新
            if (_uiTicker.Interval != ActiveTickInterval)
            {
                _uiTicker.Interval = ActiveTickInterval;
            }

            bool affectsScope = _config.StatsScope == StatsScope.All || matchedLabel is not null;
            if (affectsScope)
            {
                RefreshLiveHudAndStream(fromKeyPress: true);
            }

            if (_config.EnableLiveStream && (matchedLabel is not null || _config.LiveStreamAllKeys))
            {
                string bubbleLabel = matchedLabel ?? KeyCodeCatalog.GetDefaultMeta(vkCode).Label;
                long now = Environment.TickCount64;
                long expiresAt = now + (long)(_config.LiveStreamSeconds * 1000.0);
                _liveBubbles.Add(new LiveStreamBubble(bubbleLabel, now, expiresAt, _palette));
                while (_liveBubbles.Count > _config.LiveStreamMaxItems)
                {
                    _liveBubbles.RemoveAt(0);
                }
            }
        }
    }

    private void RefreshLiveHudAndStream(bool fromKeyPress)
    {
        if (_liveBubbles.Count > 0)
        {
            long now = Environment.TickCount64;
            for (int i = _liveBubbles.Count - 1; i >= 0; i--)
            {
                var b = _liveBubbles[i];
                if (now >= b.ExpiresAtTick)
                {
                    _liveBubbles.RemoveAt(i);
                }
                else
                {
                    b.UpdateLifeFade(now);
                }
            }
        }

        int kps = 0;
        if (_config.ShowMiniRateHud)
        {
            var scope = _config.StatsScope;
            kps = (int)Math.Round(_stats.GetCurrentKps(scope));
            long session = _stats.GetSessionTotal(scope);
            long lifetime = _stats.GetLifetimeTotal(scope);

            RecIndicatorDot.Visibility = _stats.IsRecording ? Visibility.Visible : Visibility.Collapsed;
            SessionStatLabel.Text = _config.SessionMode switch
            {
                SessionCounterMode.SlidingWindow => $"近{_config.SessionWindowMinutes}分  ",
                SessionCounterMode.IdleAutoReset => "本轮  ",
                _ => "临时  "
            };
            SessionStatText.Text = session.ToString("N0");
            LifetimeStatText.Text = lifetime.ToString("N0");
            KpsScopeUnitText.Text = scope == StatsScope.Monitored ? "指定 KPS" : "全键 KPS";

            var tier = KpsTierCatalog.Resolve(kps, Math.Max(1, _config.Keys.Count), _config.CustomKpsThresholds);
            if (tier.Tier != _lastDisplayedTier)
            {
                _lastDisplayedTier = tier.Tier;
                KpsBigNumberText.Foreground = tier.NumberBrush;
                KpsNumberGlow.Color = tier.GlowColor;
                KpsNumberGlow.Opacity = tier.GlowOpacity;
                KpsNumberGlow.BlurRadius = tier.GlowRadius;
                KpsTierBadgeText.Text = tier.Badge;
                KpsTierBadgeText.Foreground = tier.Tier >= 2 ? MediaBrushes.White : tier.NumberBrush;
                KpsTierBadgeBorder.Background = tier.Tier >= 2
                    ? tier.NumberBrush
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 107, 123, 255));
            }

            if (kps != _lastDisplayedKps)
            {
                _lastDisplayedKps = kps;
                KpsBigNumberText.Text = kps.ToString();
            }

            if (fromKeyPress && tier.Tier >= 1)
            {
                TriggerComboPunch(tier);
            }
        }

        // 自适应节能降频：无活跃气泡且 KPS=0 时降至 350ms，几乎零 CPU 占用
        if (_liveBubbles.Count == 0 && kps == 0 && _uiTicker.Interval != IdleTickInterval)
        {
            _uiTicker.Interval = IdleTickInterval;
        }
    }

    private void TriggerComboPunch(KpsTierVisual tier)
    {
        var dur = TimeSpan.FromMilliseconds(165);
        var backEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };

        KpsPunchScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(tier.PunchScale, 1.0, dur) { EasingFunction = backEase });
        KpsPunchScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(tier.PunchScale, 1.0, dur) { EasingFunction = backEase });

        if (Math.Abs(tier.PunchTilt) > 0.1)
        {
            double angle = (_rng.Next(2) == 0 ? 1 : -1) * Math.Abs(tier.PunchTilt);
            KpsPunchRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, 0.0, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        if (tier.ShakeAmplitude > 0.1)
        {
            double dx = (_rng.NextDouble() * 2 - 1) * tier.ShakeAmplitude;
            double dy = -Math.Abs((_rng.NextDouble() * 0.6 + 0.4) * tier.ShakeAmplitude);
            var shakeDur = TimeSpan.FromMilliseconds(120);
            KpsShakeOffset.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, shakeDur));
            KpsShakeOffset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, shakeDur));
        }
    }

    // 自由布局编辑模式：单独拖拽每个键帽（4px 磁吸网格对齐）
    private void KeyCap_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isEditLayoutMode || sender is not FrameworkElement { Tag: KeyCapViewModel cap } fe) return;
        _draggingCap = cap;
        _dragStartMouse = e.GetPosition(KeysItemsControl);
        _dragStartX = cap.X;
        _dragStartY = cap.Y;
        fe.CaptureMouse();
        e.Handled = true;
    }

    private void KeyCap_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isEditLayoutMode || _draggingCap is null || e.LeftButton != MouseButtonState.Pressed) return;
        var cur = e.GetPosition(KeysItemsControl);
        double nx = Math.Max(0, Math.Round((_dragStartX + (cur.X - _dragStartMouse.X)) / 4.0) * 4.0);
        double ny = Math.Max(0, Math.Round((_dragStartY + (cur.Y - _dragStartMouse.Y)) / 4.0) * 4.0);
        _draggingCap.X = nx;
        _draggingCap.Y = ny;
        e.Handled = true;
    }

    private void KeyCap_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isEditLayoutMode || _draggingCap is null) return;
        if (sender is FrameworkElement fe) fe.ReleaseMouseCapture();

        int idx = _draggingCap.ConfigIndex;
        if (idx >= 0 && idx < _config.Keys.Count)
        {
            _config.Keys[idx].CustomX = _draggingCap.X;
            _config.Keys[idx].CustomY = _draggingCap.Y;
            _config.Save();
        }
        _draggingCap = null;
        e.Handled = true;
    }

    private void NormalizeAndSaveCustomPositions()
    {
        if (_keyCaps.Count == 0) return;
        double minX = _keyCaps.Min(c => c.X);
        double minY = _keyCaps.Min(c => c.Y);
        foreach (var cap in _keyCaps)
        {
            if (cap.ConfigIndex >= 0 && cap.ConfigIndex < _config.Keys.Count)
            {
                _config.Keys[cap.ConfigIndex].CustomX = Math.Round(cap.X - minX);
                _config.Keys[cap.ConfigIndex].CustomY = Math.Round(cap.Y - minY);
            }
        }
        _config.Save();
    }

    private void RestoreWindowPosition()
    {
        var vLeft = SystemParameters.VirtualScreenLeft;
        var vTop = SystemParameters.VirtualScreenTop;
        var vRight = vLeft + SystemParameters.VirtualScreenWidth;
        var vBottom = vTop + SystemParameters.VirtualScreenHeight;

        if (_config.WindowLeft.HasValue && _config.WindowTop.HasValue)
        {
            Left = Math.Clamp(_config.WindowLeft.Value, vLeft - 40, vRight - 80);
            Top = Math.Clamp(_config.WindowTop.Value, vTop - 180, vBottom - 60);
        }
        else if (!string.IsNullOrWhiteSpace(_config.TargetMonitorDevice))
        {
            MoveToMonitor(_config.TargetMonitorDevice);
        }
        else
        {
            var workArea = SystemParameters.WorkArea;
            UpdateLayout();
            Left = workArea.Left + (workArea.Width - ActualWidth) / 2.0;
            Top = workArea.Bottom - ActualHeight - 56.0;
        }
    }

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_config.ClickThrough || _draggingCap is not null) return;
        try
        {
            DragMove();
            _config.WindowLeft = Left;
            _config.WindowTop = Top;
            _config.Save();
        }
        catch { }
    }

    private void Root_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_config.ClickThrough) return;

        var menu = new ContextMenu
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NekoContextMenu")
        };

        MenuItem MakeItem(string header, Action onClick, bool isChecked = false)
        {
            var mi = new MenuItem { Header = header, IsChecked = isChecked };
            mi.Click += (_, _) => onClick();
            return mi;
        }

        Separator MakeSep() => new()
        {
            Style = (Style)System.Windows.Application.Current.FindResource("NekoMenuSeparator")
        };

        if (_isEditLayoutMode)
        {
            menu.Items.Add(MakeItem("✓ 完成自由布局编辑并保存", () => SetEditLayoutMode(false), true));
            menu.Items.Add(MakeSep());
        }

        menu.Items.Add(MakeItem("打开 NekoDock 设置中心", _openSettingsAction));
        menu.Items.Add(MakeSep());

        menu.Items.Add(MakeItem(
            _config.EnableLiveStream ? "关闭实时流光瀑布" : "开启实时流光瀑布",
            () => { _config.EnableLiveStream = !_config.EnableLiveStream; _config.Save(); ApplyConfig(_config); },
            _config.EnableLiveStream));

        menu.Items.Add(MakeItem(
            _stats.IsRecording ? "停止操作流录制" : "开始操作流录制",
            _toggleRecordingAction,
            _stats.IsRecording));

        menu.Items.Add(MakeItem(
            "自由布局拖拽编辑模式",
            () => SetEditLayoutMode(!_isEditLayoutMode),
            _isEditLayoutMode));

        menu.Items.Add(MakeItem(
            "鼠标穿透 (Ctrl+Alt+P)",
            _toggleClickThroughAction,
            _config.ClickThrough));

        menu.Items.Add(MakeSep());

        var scopeMenu = new MenuItem { Header = "统计口径" };
        scopeMenu.Items.Add(MakeItem("仅统计指定按键", () =>
        {
            _config.StatsScope = StatsScope.Monitored; _config.Save(); RefreshLiveHudAndStream(false);
        }, _config.StatsScope == StatsScope.Monitored));
        scopeMenu.Items.Add(MakeItem("全键盘统计", () =>
        {
            _config.StatsScope = StatsScope.All; _config.Save(); RefreshLiveHudAndStream(false);
        }, _config.StatsScope == StatsScope.All));
        menu.Items.Add(scopeMenu);

        var layoutMenu = new MenuItem { Header = "按键分布形状" };
        (LayoutShape Shape, string Name)[] shapes =
        [
            (LayoutShape.KeyboardNatural, "天然物理键盘分布"),
            (LayoutShape.Horizontal, "极简一字横排"),
            (LayoutShape.StaggeredArc, "猫耳微弧阶梯"),
            (LayoutShape.Grid, "紧凑多行网格"),
            (LayoutShape.Vertical, "竖向侧边条"),
            (LayoutShape.CustomFree, "自定义自由排布"),
        ];
        foreach (var (shape, name) in shapes)
        {
            layoutMenu.Items.Add(MakeItem(name, () =>
            {
                _config.Layout = shape; _config.Save(); ApplyConfig(_config);
            }, _config.Layout == shape));
        }
        menu.Items.Add(layoutMenu);

        var themeMenu = new MenuItem { Header = "猫萌主题配色" };
        foreach (var palette in ThemePalette.All)
        {
            themeMenu.Items.Add(MakeItem(palette.DisplayName, () =>
            {
                _config.UseCustomColors = false; _config.Theme = palette.Id; _config.Save(); ApplyConfig(_config);
            }, !_config.UseCustomColors && string.Equals(_config.Theme, palette.Id, StringComparison.OrdinalIgnoreCase)));
        }
        menu.Items.Add(themeMenu);

        menu.Items.Add(MakeSep());
        menu.Items.Add(MakeItem("清零临时计数器", () => { _stats.ResetSessionCounts(); RefreshCountsOnly(); }));
        menu.Items.Add(MakeItem("重置卡键状态", () => _inputHook.ResetAllStates()));
        menu.Items.Add(MakeItem("退出 NekoDock", _exitAction));

        menu.IsOpen = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _uiTicker.Stop();
        base.OnClosed(e);
    }
}
