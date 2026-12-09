// S39O-settings-window: Keyviz 风格多栏动画设置中心，承载布局编辑、自定义配色、操作流录制、统计分布、多屏微调与关于页
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NekoDock.Core;
using NekoDock.Models;
using Forms = System.Windows.Forms;

namespace NekoDock.UI;

public sealed class EditableKeyRow : INotifyPropertyChanged
{
    private string _label;
    private double _widthUnits;

    public int VkCode { get; }
    public string VkDescription => KeyCodeCatalog.DescribeVk(VkCode);
    public double? CustomX { get; set; }
    public double? CustomY { get; set; }

    public string Label
    {
        get => _label;
        set { if (_label == value) return; _label = value; OnPropertyChanged(); }
    }

    public double WidthUnits
    {
        get => _widthUnits;
        set { if (Math.Abs(_widthUnits - value) < 0.001) return; _widthUnits = value; OnPropertyChanged(); OnPropertyChanged(nameof(WidthTag)); }
    }

    public string WidthTag
    {
        get => _widthUnits.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        set
        {
            if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v))
                WidthUnits = v;
        }
    }

    public EditableKeyRow(KeyItemConfig item)
    {
        VkCode = item.VkCode;
        _label = item.Label;
        _widthUnits = SnapWidth(item.WidthUnits);
        CustomX = item.CustomX;
        CustomY = item.CustomY;
    }

    public KeyItemConfig ToConfig() => new()
    {
        VkCode = VkCode,
        Label = string.IsNullOrWhiteSpace(Label) ? KeyCodeCatalog.GetDefaultMeta(VkCode).Label : Label.Trim(),
        WidthUnits = WidthUnits,
        CustomX = CustomX,
        CustomY = CustomY
    };

    private static double SnapWidth(double raw)
    {
        double[] stops = [1.0, 1.3, 1.6, 2.0, 2.4];
        return stops.MinBy(s => Math.Abs(s - raw));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class DistributionRowView
{
    public string Label { get; init; } = string.Empty;
    public long Count { get; init; }
    public string PercentText { get; init; } = "0.0%";
    public double BarPixelWidth { get; init; }
}

public sealed class MonitorOption
{
    public required string DeviceName { get; init; }
    public required string DisplayName { get; init; }
}

public partial class SettingsWindow : Window
{
    private readonly AppConfig _config;
    private readonly InputHook _inputHook;
    private readonly StatsAndRecorder _stats;
    private readonly MainWindow _mainWindow;
    private readonly Action _onConfigApplied;
    private readonly Action _centerOverlayAction;
    private readonly ObservableCollection<EditableKeyRow> _rows = [];
    private readonly DispatcherTimer _statsTimer;
    private readonly UIElement[] _pages;

    private bool _initializing = true;
    private bool _distributionUseLifetime;

    private static readonly (string Title, string Subtitle)[] PageHeaders =
    [
        ("按键与布局", "定制常驻监控按键与桌面排布形状"),
        ("外观与配色", "切换猫萌主题、自定义配色与键帽比例"),
        ("操作流与录制", "控制实时流光瀑布与毫秒级输入流录制"),
        ("统计与分布", "查看双口径计数、速率档位与按键频次分布"),
        ("窗口与组件", "切换显示屏幕、鼠标穿透与各组件位置偏移"),
        ("关于", "NekoDock 项目信息与致谢"),
    ];

    public SettingsWindow(
        AppConfig config,
        InputHook inputHook,
        StatsAndRecorder stats,
        MainWindow mainWindow,
        Action onConfigApplied,
        Action centerOverlayAction)
    {
        InitializeComponent();

        _config = config;
        _inputHook = inputHook;
        _stats = stats;
        _mainWindow = mainWindow;
        _onConfigApplied = onConfigApplied;
        _centerOverlayAction = centerOverlayAction;
        _pages = [PageKeys, PageStyle, PageStream, PageStats, PageWindow, PageAbout];

        KeyRowsControl.ItemsSource = _rows;
        BuildThemeCards();
        LoadMonitors();
        LoadFromConfig();

        _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _statsTimer.Tick += (_, _) => RefreshStatsAndRecordingUi();
        _statsTimer.Start();

        _stats.RecordingStateChanged += OnRecordingStateChanged;
        _mainWindow.EditLayoutModeChanged += OnEditLayoutModeChanged;

        Closed += (_, _) =>
        {
            _statsTimer.Stop();
            _stats.RecordingStateChanged -= OnRecordingStateChanged;
            _mainWindow.EditLayoutModeChanged -= OnEditLayoutModeChanged;
            _inputHook.CancelCapture();
        };

        RefreshStatsAndRecordingUi();
        RefreshRecordedSessionsList();
    }

    public void SyncClickThroughFromOutside(bool clickThrough)
    {
        _initializing = true;
        ClickThroughSwitch.IsChecked = clickThrough;
        _initializing = false;
    }

    private void OnEditLayoutModeChanged(bool editing)
    {
        Dispatcher.BeginInvoke(() =>
        {
            ToggleFreeEditBtn.Content = editing ? "✓ 完成自由编辑" : "✦ 进入自由拖拽编辑";
            ToggleFreeEditBtn.Style = (Style)FindResource(editing ? "NekoPrimaryButton" : "NekoGhostButton");
            UpdateLayoutButtonHighlights();
        });
    }

    private void LoadMonitors()
    {
        var screens = Forms.Screen.AllScreens;
        var list = new List<MonitorOption>(screens.Length);
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            string primary = s.Primary ? "（主屏）" : "";
            list.Add(new MonitorOption
            {
                DeviceName = s.DeviceName,
                DisplayName = $"显示器 {i + 1}{primary} · {s.Bounds.Width}×{s.Bounds.Height}"
            });
        }
        MonitorCombo.ItemsSource = list;
        var selected = list.FirstOrDefault(m => string.Equals(m.DeviceName, _config.TargetMonitorDevice, StringComparison.OrdinalIgnoreCase))
                       ?? list.FirstOrDefault();
        if (selected is not null) MonitorCombo.SelectedValue = selected.DeviceName;
    }

    private void BuildThemeCards()
    {
        ThemeCardsGrid.Children.Clear();
        foreach (var palette in ThemePalette.All)
        {
            var card = new Border
            {
                Tag = palette.Id,
                Background = (System.Windows.Media.Brush)FindResource("NekoInputBg"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("NekoBorder"),
                BorderThickness = new Thickness(1.4),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 10, 9),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = palette.DisplayName,
                Foreground = (System.Windows.Media.Brush)FindResource("NekoTextPrimary"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 7)
            });

            var preview = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            preview.Children.Add(new Border
            {
                Width = 40, Height = 22, CornerRadius = new CornerRadius(6),
                Background = palette.KeyTopIdleFill, BorderBrush = palette.KeyIdleBorder, BorderThickness = new Thickness(1.1),
                Margin = new Thickness(0, 0, 7, 0),
                Child = new TextBlock { Text = "静息", FontSize = 9.5, Foreground = palette.KeyIdleForeground, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            preview.Children.Add(new Border
            {
                Width = 40, Height = 22, CornerRadius = new CornerRadius(6),
                Background = palette.KeyTopPressedFill, BorderBrush = palette.KeyPressedBorder, BorderThickness = new Thickness(1.1),
                Child = new TextBlock { Text = "按下", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = palette.KeyPressedForeground, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            stack.Children.Add(preview);
            card.Child = stack;

            card.MouseLeftButtonUp += (_, _) =>
            {
                _config.UseCustomColors = false;
                _config.Theme = palette.Id;
                _initializing = true;
                UseCustomColorsSwitch.IsChecked = false;
                _initializing = false;
                UpdateThemeCardHighlights();
                CommitAndApply();
            };

            ThemeCardsGrid.Children.Add(card);
        }
    }

    private void UpdateThemeCardHighlights()
    {
        var accent = (System.Windows.Media.Brush)FindResource("NekoGeminiBrush");
        var normal = (System.Windows.Media.Brush)FindResource("NekoBorder");
        foreach (Border card in ThemeCardsGrid.Children)
        {
            bool selected = !_config.UseCustomColors &&
                            string.Equals(card.Tag as string, _config.Theme, StringComparison.OrdinalIgnoreCase);
            card.BorderBrush = selected ? accent : normal;
            card.BorderThickness = selected ? new Thickness(2) : new Thickness(1.2);
        }

        CustomColorsGrid.Visibility = _config.UseCustomColors ? Visibility.Visible : Visibility.Collapsed;
        ApplySwatchButton(PickIdleBgBtn, _config.CustomIdleBgHex);
        ApplySwatchButton(PickIdleTextBtn, _config.CustomIdleTextHex);
        ApplySwatchButton(PickPressStartBtn, _config.CustomPressedStartHex);
        ApplySwatchButton(PickPressEndBtn, _config.CustomPressedEndHex);
    }

    private static void ApplySwatchButton(System.Windows.Controls.Button btn, string hex)
    {
        try
        {
            var col = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            btn.Background = new SolidColorBrush(col);
            btn.Content = string.Empty;
        }
        catch { }
    }

    private void UpdateLayoutButtonHighlights()
    {
        var primary = (Style)FindResource("NekoPrimaryButton");
        var ghost = (Style)FindResource("NekoGhostButton");

        (System.Windows.Controls.Button Btn, LayoutShape Shape)[] map =
        [
            (LayoutNaturalBtn, LayoutShape.KeyboardNatural),
            (LayoutHorizontalBtn, LayoutShape.Horizontal),
            (LayoutArcBtn, LayoutShape.StaggeredArc),
            (LayoutGridBtn, LayoutShape.Grid),
            (LayoutVerticalBtn, LayoutShape.Vertical),
            (LayoutCustomBtn, LayoutShape.CustomFree),
        ];

        foreach (var (btn, shape) in map)
        {
            btn.Style = _config.Layout == shape ? primary : ghost;
        }
        GridColumnsRow.Visibility = _config.Layout == LayoutShape.Grid ? Visibility.Visible : Visibility.Collapsed;
    }

    private void LoadFromConfig()
    {
        _initializing = true;

        _rows.Clear();
        foreach (var k in _config.Keys) AddRowInternal(k);
        UpdateKeyCount();

        ColumnsSlider.Value = _config.Columns;
        ScaleSlider.Value = _config.Scale;
        OpacitySlider.Value = _config.Opacity;
        SpacingSlider.Value = _config.KeySpacing;

        UseCustomColorsSwitch.IsChecked = _config.UseCustomColors;
        ShowKeyCatEarsSwitch.IsChecked = _config.ShowKeyCatEars;
        ShowKeySparkleSwitch.IsChecked = _config.ShowKeySparkle;
        ShowMiniRateHudSwitch.IsChecked = _config.ShowMiniRateHud;
        CountBadgeCombo.SelectedValue = _config.CountBadge.ToString();

        EnableLiveStreamSwitch.IsChecked = _config.EnableLiveStream;
        LiveStreamAllKeysSwitch.IsChecked = _config.LiveStreamAllKeys;
        StreamSecondsSlider.Value = _config.LiveStreamSeconds;
        StreamMaxItemsSlider.Value = _config.LiveStreamMaxItems;
        RecordAllKeysSwitch.IsChecked = _config.RecordAllKeys;
        RecordSimplifyClicksSwitch.IsChecked = _config.RecordSimplifyClicks;
        ClickThresholdSlider.Value = _config.RecordClickThresholdMs;

        SessionModeCombo.SelectedValue = _config.SessionMode.ToString();
        IdleResetSlider.Value = _config.SessionIdleResetSeconds;
        WindowMinutesSlider.Value = _config.SessionWindowMinutes;
        CustomKpsBox.Text = _config.CustomKpsThresholds;

        KpsXSlider.Value = _config.KpsOffsetX;
        KpsYSlider.Value = _config.KpsOffsetY;
        StreamXSlider.Value = _config.StreamOffsetX;
        StreamYSlider.Value = _config.StreamOffsetY;
        BottomXSlider.Value = _config.BottomStatsOffsetX;
        BottomYSlider.Value = _config.BottomStatsOffsetY;

        ClickThroughSwitch.IsChecked = _config.ClickThrough;
        ConfigPathText.Text = $"配置目录：{AppConfig.ResolveDataDirectory()}";

        UpdateThemeCardHighlights();
        UpdateLayoutButtonHighlights();
        UpdateScopeButtons();
        UpdateDistModeButtons();
        UpdateSliderLabels();
        OnEditLayoutModeChanged(_mainWindow.IsEditLayoutMode);

        _initializing = false;
    }

    private void AddRowInternal(KeyItemConfig item)
    {
        var row = new EditableKeyRow(item);
        row.PropertyChanged += (_, _) => CommitAndApply();
        _rows.Add(row);
    }

    private void UpdateKeyCount() => KeyCountText.Text = $"共 {_rows.Count} 键";

    private void UpdateSliderLabels()
    {
        ScaleValueText.Text = $"{Math.Round(ScaleSlider.Value * 100)}%";
        OpacityValueText.Text = $"{Math.Round(OpacitySlider.Value * 100)}%";
        SpacingValueText.Text = $"{Math.Round(SpacingSlider.Value)} px";
        ColumnsValueText.Text = $"{(int)Math.Round(ColumnsSlider.Value)} 列";
        StreamSecondsValueText.Text = $"{StreamSecondsSlider.Value:0.0} 秒";
        StreamMaxItemsValueText.Text = $"{(int)Math.Round(StreamMaxItemsSlider.Value)} 条";
        ClickThresholdValueText.Text = $"{(int)Math.Round(ClickThresholdSlider.Value)} ms";
        ClickThresholdRow.Visibility = _config.RecordSimplifyClicks ? Visibility.Visible : Visibility.Collapsed;
        IdleResetValueText.Text = $"{(int)Math.Round(IdleResetSlider.Value)} 秒";
        WindowMinutesValueText.Text = $"{(int)Math.Round(WindowMinutesSlider.Value)} 分钟";

        KpsXText.Text = $"{Math.Round(KpsXSlider.Value):+#;-#;0} px";
        KpsYText.Text = $"{Math.Round(KpsYSlider.Value):+#;-#;0} px";
        StreamXText.Text = $"{Math.Round(StreamXSlider.Value):+#;-#;0} px";
        StreamYText.Text = $"{Math.Round(StreamYSlider.Value):+#;-#;0} px";
        BottomXText.Text = $"{Math.Round(BottomXSlider.Value):+#;-#;0} px";
        BottomYText.Text = $"{Math.Round(BottomYSlider.Value):+#;-#;0} px";

        IdleResetRow.Visibility = _config.SessionMode == SessionCounterMode.IdleAutoReset ? Visibility.Visible : Visibility.Collapsed;
        WindowMinutesRow.Visibility = _config.SessionMode == SessionCounterMode.SlidingWindow ? Visibility.Visible : Visibility.Collapsed;
        StatsSessionHintText.Text = _config.SessionMode switch
        {
            SessionCounterMode.IdleAutoReset => $"空闲 {_config.SessionIdleResetSeconds}s 归零",
            SessionCounterMode.SlidingWindow => $"近 {_config.SessionWindowMinutes} 分钟",
            _ => "本次启动"
        };

        string tiers = KpsTierCatalog.FormatThresholds(Math.Max(1, _rows.Count), _config.CustomKpsThresholds);
        bool isCustom = !string.IsNullOrWhiteSpace(_config.CustomKpsThresholds) &&
                        _config.CustomKpsThresholds.Split([',', '，', '/', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Length == 6;
        EffectiveKpsTiersText.Text = isCustom
            ? $"已启用自定义 6 档打击特效阈值：{tiers} KPS"
            : $"用逗号填 6 个递增数字（对应 6 档打击特效），留空自动适配 · 当前：{tiers} KPS";
    }

    private void CommitAndApply()
    {
        if (_initializing) return;

        _config.Keys = _rows.Select(r => r.ToConfig()).ToList();
        _config.Scale = Math.Round(ScaleSlider.Value, 2);
        _config.Opacity = Math.Round(OpacitySlider.Value, 2);
        _config.KeySpacing = Math.Round(SpacingSlider.Value, 1);
        _config.Columns = (int)Math.Round(ColumnsSlider.Value);

        _config.UseCustomColors = UseCustomColorsSwitch.IsChecked == true;
        _config.ShowKeyCatEars = ShowKeyCatEarsSwitch.IsChecked == true;
        _config.ShowKeySparkle = ShowKeySparkleSwitch.IsChecked == true;
        _config.ShowMiniRateHud = ShowMiniRateHudSwitch.IsChecked == true;
        if (CountBadgeCombo.SelectedValue is string badgeStr && Enum.TryParse<CountBadgeMode>(badgeStr, out var badgeMode))
            _config.CountBadge = badgeMode;

        _config.EnableLiveStream = EnableLiveStreamSwitch.IsChecked == true;
        _config.LiveStreamAllKeys = LiveStreamAllKeysSwitch.IsChecked == true;
        _config.LiveStreamSeconds = Math.Round(StreamSecondsSlider.Value, 1);
        _config.LiveStreamMaxItems = (int)Math.Round(StreamMaxItemsSlider.Value);
        _config.RecordAllKeys = RecordAllKeysSwitch.IsChecked == true;
        _config.RecordSimplifyClicks = RecordSimplifyClicksSwitch.IsChecked == true;
        _config.RecordClickThresholdMs = (int)Math.Round(ClickThresholdSlider.Value);

        if (SessionModeCombo.SelectedValue is string smStr && Enum.TryParse<SessionCounterMode>(smStr, out var sm))
            _config.SessionMode = sm;
        _config.SessionIdleResetSeconds = (int)Math.Round(IdleResetSlider.Value);
        _config.SessionWindowMinutes = (int)Math.Round(WindowMinutesSlider.Value);
        _config.CustomKpsThresholds = CustomKpsBox.Text.Trim();

        _config.KpsOffsetX = Math.Round(KpsXSlider.Value);
        _config.KpsOffsetY = Math.Round(KpsYSlider.Value);
        _config.StreamOffsetX = Math.Round(StreamXSlider.Value);
        _config.StreamOffsetY = Math.Round(StreamYSlider.Value);
        _config.BottomStatsOffsetX = Math.Round(BottomXSlider.Value);
        _config.BottomStatsOffsetY = Math.Round(BottomYSlider.Value);
        _config.ClickThrough = ClickThroughSwitch.IsChecked == true;

        UpdateThemeCardHighlights();
        UpdateSliderLabels();
        UpdateKeyCount();

        _config.Save();
        _onConfigApplied();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (_pages is null || sender is not System.Windows.Controls.RadioButton { Tag: string tagStr } || !int.TryParse(tagStr, out int index))
            return;

        for (int i = 0; i < _pages.Length; i++)
            _pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;

        PageTitleText.Text = PageHeaders[index].Title;
        PageSubtitleText.Text = PageHeaders[index].Subtitle;

        var target = _pages[index];
        var transform = new TranslateTransform(0, 12);
        target.RenderTransform = transform;
        target.Opacity = 0;

        target.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(210)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        if (index == 3) RefreshStatsAndRecordingUi();
    }

    private void LayoutShape_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string s } && Enum.TryParse<LayoutShape>(s, out var shape))
        {
            if (shape != LayoutShape.CustomFree && _mainWindow.IsEditLayoutMode)
                _mainWindow.SetEditLayoutMode(false);
            _config.Layout = shape;
            UpdateLayoutButtonHighlights();
            CommitAndApply();
        }
    }

    private void ToggleFreeEditBtn_Click(object sender, RoutedEventArgs e)
    {
        _mainWindow.SetEditLayoutMode(!_mainWindow.IsEditLayoutMode);
    }

    private void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string slot }) return;
        string currentHex = slot switch
        {
            "IdleBg" => _config.CustomIdleBgHex,
            "IdleText" => _config.CustomIdleTextHex,
            "PressStart" => _config.CustomPressedStartHex,
            _ => _config.CustomPressedEndHex
        };

        using var dlg = new Forms.ColorDialog { FullOpen = true };
        try
        {
            var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(currentHex);
            dlg.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
        }
        catch { }

        if (dlg.ShowDialog() == Forms.DialogResult.OK)
        {
            string hex = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
            switch (slot)
            {
                case "IdleBg": _config.CustomIdleBgHex = hex; break;
                case "IdleText": _config.CustomIdleTextHex = hex; break;
                case "PressStart": _config.CustomPressedStartHex = hex; break;
                case "PressEnd": _config.CustomPressedEndHex = hex; break;
            }
            _config.UseCustomColors = true;
            _initializing = true;
            UseCustomColorsSwitch.IsChecked = true;
            _initializing = false;
            CommitAndApply();
        }
    }

    private void MoveToMonitor_Click(object sender, RoutedEventArgs e)
    {
        if (MonitorCombo.SelectedValue is string deviceName)
        {
            _mainWindow.MoveToMonitor(deviceName);
        }
    }

    private void ResetOffsets_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        KpsXSlider.Value = 0; KpsYSlider.Value = 0;
        StreamXSlider.Value = 0; StreamYSlider.Value = 0;
        BottomXSlider.Value = 0; BottomYSlider.Value = 0;
        _initializing = false;
        CommitAndApply();
    }

    private void RecordKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_inputHook.IsCapturing)
        {
            _inputHook.CancelCapture();
            RecordKeyButton.Content = "✦ 添加按键（点击后直接按键盘或鼠标键）";
            return;
        }

        RecordKeyButton.Content = "● 等待输入… 直接按下任意键盘或鼠标键（再点取消）";
        _inputHook.BeginCapture(vk =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                RecordKeyButton.Content = "✦ 添加按键（点击后直接按键盘或鼠标键）";
                var (label, width) = KeyCodeCatalog.GetDefaultMeta(vk);
                AddRowInternal(new KeyItemConfig { VkCode = vk, Label = label, WidthUnits = width });
                CommitAndApply();
            });
        });
    }

    private void ApplyPreset(List<KeyItemConfig> preset)
    {
        _inputHook.CancelCapture();
        RecordKeyButton.Content = "✦ 添加按键（点击后直接按键盘或鼠标键）";
        _initializing = true;
        _rows.Clear();
        foreach (var item in preset) AddRowInternal(item);
        _initializing = false;
        CommitAndApply();
    }

    private void PresetWasd_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppConfig.CreateDefaultKeys());
    private void PresetArrows_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppConfig.CreateArrowPreset());
    private void PresetMoba_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppConfig.CreateMobaPreset());
    private void Preset4K_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppConfig.CreateRhythm4KPreset());
    private void PresetModMouse_Click(object sender, RoutedEventArgs e) => ApplyPreset(AppConfig.CreateModifierMousePreset());
    private void ClearKeys_Click(object sender, RoutedEventArgs e) => ApplyPreset([]);

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: EditableKeyRow row })
        {
            int idx = _rows.IndexOf(row);
            if (idx > 0) { _rows.Move(idx, idx - 1); CommitAndApply(); }
        }
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: EditableKeyRow row })
        {
            int idx = _rows.IndexOf(row);
            if (idx >= 0 && idx < _rows.Count - 1) { _rows.Move(idx, idx + 1); CommitAndApply(); }
        }
    }

    private void RemoveKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: EditableKeyRow row })
        {
            _rows.Remove(row);
            CommitAndApply();
        }
    }

    private void AppearanceChanged(object sender, RoutedEventArgs e) => CommitAndApply();
    private void CustomKpsBox_TextChanged(object sender, TextChangedEventArgs e) => CommitAndApply();

    private void RefreshStatsAndRecordingUi()
    {
        var scope = _config.StatsScope;
        double kps = _stats.GetCurrentKps(scope);
        long sessionTotal = _stats.GetSessionTotal(scope);
        long lifetimeTotal = _stats.GetLifetimeTotal(scope);
        string scopeTag = scope == StatsScope.Monitored ? "指定" : "全键";

        SidebarKpsText.Text = $"✦ {scopeTag}  {kps:0} KPS";
        SidebarCountText.Text = $"临时 {sessionTotal}  ·  历史 {lifetimeTotal}";

        if (PageStream.Visibility == Visibility.Visible)
        {
            if (_stats.IsRecording)
            {
                ToggleRecordStreamBtn.Content = "■ 停止并保存";
                ToggleRecordStreamBtn.Style = (Style)FindResource("NekoDangerButton");
                RecordingStatusText.Text = $"● 录制中 · 已捕获 {_stats.GetCurrentRecordingEventCount()} 条";
            }
            else
            {
                ToggleRecordStreamBtn.Content = "● 开始录制";
                ToggleRecordStreamBtn.Style = (Style)FindResource("NekoPrimaryButton");
                RecordingStatusText.Text = $"已保存 {_stats.GetRecordedSessions().Count} 段";
            }
        }

        if (PageStats.Visibility == Visibility.Visible)
        {
            StatsLifetimeText.Text = lifetimeTotal.ToString("N0");
            StatsSessionText.Text = sessionTotal.ToString("N0");
            StatsRateText.Text = $"{kps:0} / {_stats.GetPeakKps(scope):0}";

            var dist = _stats.GetDistribution(_distributionUseLifetime, scope, _config.Keys);
            const double maxBarWidth = 370.0;
            DistributionList.ItemsSource = dist.Select(d => new DistributionRowView
            {
                Label = d.Label,
                Count = d.Count,
                PercentText = d.PercentText,
                BarPixelWidth = Math.Max(d.Count > 0 ? 6.0 : 0.0, d.BarRatio * maxBarWidth)
            }).ToList();
        }
    }

    private void OnRecordingStateChanged(bool isRecording)
    {
        Dispatcher.BeginInvoke(() =>
        {
            RefreshStatsAndRecordingUi();
            if (!isRecording) RefreshRecordedSessionsList();
        });
    }

    private void ToggleRecordStreamBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_stats.IsRecording) _stats.StopRecording();
        else _stats.StartRecording();
    }

    private void RefreshRecordedSessionsList()
    {
        var sessions = _stats.GetRecordedSessions();
        RecordedSessionsCombo.ItemsSource = sessions;
        if (sessions.Count > 0)
        {
            // SelectedIndex 变更会自动触发 SelectionChanged 绑定列表，避免重复赋值两次
            if (RecordedSessionsCombo.SelectedIndex != 0)
                RecordedSessionsCombo.SelectedIndex = 0;
            else
                RecordedEventsList.ItemsSource = sessions[0].Events;
        }
        else
        {
            RecordedEventsList.ItemsSource = null;
        }
    }

    private void RecordedSessionsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecordedSessionsCombo.SelectedItem is RecordedSession session)
            RecordedEventsList.ItemsSource = session.Events;
    }

    private void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (RecordedSessionsCombo.SelectedItem is not RecordedSession session) return;
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = $"nekodock-stream-{session.StartedAt:yyyyMMdd-HHmmss}.json" };
        if (dlg.ShowDialog() == true) StatsAndRecorder.ExportSessionJson(session, dlg.FileName);
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (RecordedSessionsCombo.SelectedItem is not RecordedSession session) return;
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"nekodock-stream-{session.StartedAt:yyyyMMdd-HHmmss}.csv" };
        if (dlg.ShowDialog() == true) StatsAndRecorder.ExportSessionCsv(session, dlg.FileName);
    }

    private void UpdateScopeButtons()
    {
        var primary = (Style)FindResource("NekoPrimaryButton");
        var ghost = (Style)FindResource("NekoGhostButton");
        ScopeMonitoredBtn.Style = _config.StatsScope == StatsScope.Monitored ? primary : ghost;
        ScopeAllBtn.Style = _config.StatsScope == StatsScope.All ? primary : ghost;
    }

    private void ScopeMonitored_Click(object sender, RoutedEventArgs e) { _config.StatsScope = StatsScope.Monitored; UpdateScopeButtons(); CommitAndApply(); RefreshStatsAndRecordingUi(); }
    private void ScopeAll_Click(object sender, RoutedEventArgs e) { _config.StatsScope = StatsScope.All; UpdateScopeButtons(); CommitAndApply(); RefreshStatsAndRecordingUi(); }

    private void UpdateDistModeButtons()
    {
        var primary = (Style)FindResource("NekoPrimaryButton");
        var ghost = (Style)FindResource("NekoGhostButton");
        DistSessionBtn.Style = !_distributionUseLifetime ? primary : ghost;
        DistLifetimeBtn.Style = _distributionUseLifetime ? primary : ghost;
    }

    private void DistModeSession_Click(object sender, RoutedEventArgs e) { _distributionUseLifetime = false; UpdateDistModeButtons(); RefreshStatsAndRecordingUi(); }
    private void DistModeLifetime_Click(object sender, RoutedEventArgs e) { _distributionUseLifetime = true; UpdateDistModeButtons(); RefreshStatsAndRecordingUi(); }

    private void ResetSessionStats_Click(object sender, RoutedEventArgs e) { _stats.ResetSessionCounts(); _onConfigApplied(); RefreshStatsAndRecordingUi(); }
    private void ResetLifetimeStats_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.MessageBox.Show("确定要清空全部历史累计计数吗？", "NekoDock", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            _stats.ResetLifetimeCounts(); _onConfigApplied(); RefreshStatsAndRecordingUi();
        }
    }

    private void ResetHookStates_Click(object sender, RoutedEventArgs e) => _inputHook.ResetAllStates();
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { try { DragMove(); } catch { } }
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
