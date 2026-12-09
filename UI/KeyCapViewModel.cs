// S39O-keycap-vm: 独立猫萌机械键帽与实时操作流气泡视图模型，提供零延迟状态切换与逐键计数显示
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using NekoDock.Core;
using NekoDock.Models;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace NekoDock.UI;

public sealed class KeyCapViewModel : INotifyPropertyChanged
{
    private bool _isPressed;
    private ThemePalette _palette;
    private long _displayCount;
    private CountBadgeMode _badgeMode;
    private bool _showCatEars;
    private bool _showSparkle;
    private double _x;
    private double _y;

    public int ConfigIndex { get; }
    public int VkCode { get; }
    public string Label { get; }
    public double PixelWidth { get; }
    public double PixelHeight { get; }

    public double X
    {
        get => _x;
        set
        {
            if (Math.Abs(_x - value) < 0.01) return;
            _x = value;
            OnPropertyChanged();
        }
    }

    public double Y
    {
        get => _y;
        set
        {
            if (Math.Abs(_y - value) < 0.01) return;
            _y = value;
            OnPropertyChanged();
        }
    }

    public double LabelFontSize => Label.Length switch
    {
        <= 1 => 18.0,
        2 => 15.5,
        3 => 13.5,
        4 => 12.0,
        _ => 11.0
    };

    public bool IsPressed
    {
        get => _isPressed;
        set
        {
            if (_isPressed == value) return;
            _isPressed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentTopFill));
            OnPropertyChanged(nameof(CurrentBorder));
            OnPropertyChanged(nameof(CurrentForeground));
            OnPropertyChanged(nameof(CurrentEarOuter));
            OnPropertyChanged(nameof(CurrentEarInner));
            OnPropertyChanged(nameof(PressOffsetY));
            OnPropertyChanged(nameof(GlowOpacity));
            OnPropertyChanged(nameof(SparkleVisibility));
            OnPropertyChanged(nameof(WatermarkOpacity));
        }
    }

    public long DisplayCount
    {
        get => _displayCount;
        set
        {
            if (_displayCount == value) return;
            _displayCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CountText));
        }
    }

    public string CountText => _displayCount >= 10000
        ? $"{_displayCount / 1000.0:0.0}k"
        : _displayCount.ToString();

    public Visibility CountVisibility => _badgeMode == CountBadgeMode.None ? Visibility.Collapsed : Visibility.Visible;
    public Visibility CatEarsVisibility => _showCatEars ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SparkleVisibility => (_isPressed && _showSparkle) ? Visibility.Visible : Visibility.Collapsed;

    public MediaBrush BaseFill => _palette.KeyBaseFill;
    public MediaBrush CurrentTopFill => _isPressed ? _palette.KeyTopPressedFill : _palette.KeyTopIdleFill;
    public MediaBrush CurrentBorder => _isPressed ? _palette.KeyPressedBorder : _palette.KeyIdleBorder;
    public MediaBrush CurrentForeground => _isPressed ? _palette.KeyPressedForeground : _palette.KeyIdleForeground;
    public MediaBrush CurrentEarOuter => _isPressed ? _palette.KeyTopPressedFill : _palette.EarOuterFill;
    public MediaBrush CurrentEarInner => _isPressed ? _palette.KeyPressedSparkleFill : _palette.EarInnerFill;
    public MediaColor GlowColor => _palette.KeyPressedGlowColor;
    public MediaBrush WatermarkFill => _palette.KeyIdleWatermark;
    public MediaBrush PressedSparkleFill => _palette.KeyPressedSparkleFill;

    // 按下瞬间物理下沉 3.5px，零补间延迟
    public double PressOffsetY => _isPressed ? 3.5 : 0.0;
    public double GlowOpacity => _isPressed ? 0.92 : 0.0;
    public double WatermarkOpacity => (_isPressed || _badgeMode != CountBadgeMode.None) ? 0.0 : 1.0;

    public KeyCapViewModel(
        int configIndex,
        KeyItemConfig config,
        KeyPlacement placement,
        ThemePalette palette,
        bool showCatEars,
        bool showSparkle,
        CountBadgeMode badgeMode,
        long initialCount)
    {
        ConfigIndex = configIndex;
        VkCode = config.VkCode;
        Label = string.IsNullOrWhiteSpace(config.Label) ? "?" : config.Label.Trim();
        _x = placement.X;
        _y = placement.Y;
        PixelWidth = placement.Width;
        PixelHeight = placement.Height;
        _palette = palette;
        _showCatEars = showCatEars;
        _showSparkle = showSparkle;
        _badgeMode = badgeMode;
        _displayCount = initialCount;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class LiveStreamBubble : INotifyPropertyChanged
{
    private double _fadeOpacity = 1.0;
    private double _exitSlideX = 0.0;

    public long CreatedAtTick { get; }
    public long ExpiresAtTick { get; }
    public string Label { get; }
    public MediaBrush Background { get; }
    public MediaBrush AccentGlowBrush { get; }
    public MediaBrush BorderBrush { get; }
    public MediaBrush Foreground { get; }

    public double FadeOpacity
    {
        get => _fadeOpacity;
        set
        {
            if (Math.Abs(_fadeOpacity - value) < 0.01) return;
            _fadeOpacity = value;
            OnPropertyChanged();
        }
    }

    // 临近消失前向右侧高速流出位移
    public double ExitSlideX
    {
        get => _exitSlideX;
        set
        {
            if (Math.Abs(_exitSlideX - value) < 0.2) return;
            _exitSlideX = value;
            OnPropertyChanged();
        }
    }

    public LiveStreamBubble(string label, long createdAtTick, long expiresAtTick, ThemePalette palette)
    {
        Label = label;
        CreatedAtTick = createdAtTick;
        ExpiresAtTick = expiresAtTick;
        Background = palette.CapsuleBackground;
        AccentGlowBrush = palette.KeyTopPressedFill;
        BorderBrush = palette.CapsuleBorder;
        Foreground = palette.KeyIdleForeground;
    }

    public void UpdateLifeFade(long nowTick)
    {
        long remainMs = ExpiresAtTick - nowTick;
        double total = Math.Max(1.0, ExpiresAtTick - CreatedAtTick);
        double progress = (nowTick - CreatedAtTick) / total;

        // 末尾 380ms 启动向右高速流出 + 渐隐
        if (remainMs < 380)
        {
            double exitT = Math.Clamp(1.0 - remainMs / 380.0, 0.0, 1.0); // 0 -> 1
            double eased = exitT * exitT;
            ExitSlideX = eased * 96.0;
            FadeOpacity = Math.Clamp(1.0 - exitT * 1.15, 0.0, 1.0);
            return;
        }

        ExitSlideX = 0.0;
        if (progress <= 0.6)
        {
            FadeOpacity = 0.96;
        }
        else
        {
            double soft = Math.Clamp(1.0 - (progress - 0.6) / 0.4 * 0.35, 0.55, 0.96);
            FadeOpacity = soft;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
