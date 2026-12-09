// S39O-stats-recorder: 后台全键盘与指定键双口径计数器（支持手动/空闲归零/滑动时间窗）、实时 KPS、分布统计与操作流录制
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using NekoDock.Models;

namespace NekoDock.Core;

public sealed class StreamEventRecord
{
    public long OffsetMs { get; set; }
    public int VkCode { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsDown { get; set; }
    public bool IsClick { get; set; }
    public long? DurationMs { get; set; }
    public string ActionKind => IsClick ? "CLICK" : (IsDown ? "DOWN" : "UP");
    public string ActionText => IsClick
        ? $"单击 ({DurationMs ?? 0}ms)"
        : (IsDown ? "按下" : (DurationMs.HasValue ? $"松开 ({DurationMs}ms)" : "松开"));
    public string TimeText => $"{OffsetMs / 1000.0:0.000}s";
}

public sealed class RecordedSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public DateTime StartedAt { get; set; }
    public long TotalDurationMs { get; set; }
    public int KeyDownCount { get; set; }
    public double AverageKps => TotalDurationMs > 0 ? Math.Round(KeyDownCount / (TotalDurationMs / 1000.0), 2) : 0;
    public List<StreamEventRecord> Events { get; set; } = [];
    public string SummaryTitle => $"{StartedAt:HH:mm:ss}  ·  {KeyDownCount} 次击键  ·  {TotalDurationMs / 1000.0:0.0}s  ({AverageKps:0.0} KPS)";
}

public sealed class KeyDistributionItem
{
    public int VkCode { get; init; }
    public string Label { get; init; } = string.Empty;
    public long Count { get; init; }
    public double Percent { get; init; }
    public double BarRatio { get; init; }
    public string PercentText => $"{Percent:0.0}%";
}

internal sealed class PersistedStatsDto
{
    public long LifetimeTotal { get; set; }
    public long MonitoredLifetimeTotal { get; set; }
    public Dictionary<int, long> LifetimeCounts { get; set; } = [];
}

public sealed class StatsAndRecorder : IDisposable
{
    private readonly object _lock = new();
    private readonly Dictionary<int, long> _lifetimeCounts = [];
    private readonly Dictionary<int, long> _sessionCounts = [];

    // 滑动时间窗临时计数事件流
    private readonly Queue<(long TickMs, int VkCode, bool IsMonitored)> _windowEvents = new();
    private readonly Dictionary<int, long> _windowCounts = [];
    private long _windowAllTotal;
    private long _windowMonitoredTotal;

    // 临时计数器周期策略
    private SessionCounterMode _sessionMode = SessionCounterMode.ManualSinceLaunch;
    private long _idleResetMs = 30_000;
    private long _windowMs = 300_000;
    private long _lastInputTickMs;

    // 全键盘滑动 1s 窗口与统计
    private readonly Queue<long> _allRecentTicks = new();
    private long _allLifetimeTotal;
    private long _allSessionTotal;
    private double _allPeakKps;

    // 指定键滑动 1s 窗口与统计
    private readonly Queue<long> _monitoredRecentTicks = new();
    private long _monitoredLifetimeTotal;
    private long _monitoredSessionTotal;
    private double _monitoredPeakKps;

    private readonly Dictionary<int, StreamEventRecord> _activeDownRecords = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Threading.Timer _saveTimer;
    private bool _dirty;

    // 录制状态与策略（默认仅录制指定键，支持可选单击简化）
    private bool _recordAllKeys;
    private bool _simplifyClicks;
    private int _clickThresholdMs = 180;
    private bool _isRecording;
    private long _recordStartMs;
    private DateTime _recordStartedAt;
    private List<StreamEventRecord> _currentEvents = [];
    private readonly List<RecordedSession> _recordedSessions = [];

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public event Action? StatsUpdated;
    public event Action<bool>? RecordingStateChanged;

    public bool IsRecording { get { lock (_lock) return _isRecording; } }

    public StatsAndRecorder()
    {
        LoadPersistedStats();
        _saveTimer = new System.Threading.Timer(_ => FlushSaveIfDirty(), null, 2000, 2000);
    }

    public void ConfigureSessionPolicy(SessionCounterMode mode, int idleResetSeconds, int windowMinutes)
    {
        lock (_lock)
        {
            _sessionMode = mode;
            _idleResetMs = Math.Clamp(idleResetSeconds, 5, 600) * 1000L;
            _windowMs = Math.Clamp(windowMinutes, 1, 120) * 60_000L;
            PruneWindowLocked(_clock.ElapsedMilliseconds);
        }
    }

    public void ConfigureRecordingPolicy(bool recordAllKeys, bool simplifyClicks, int clickThresholdMs)
    {
        lock (_lock)
        {
            _recordAllKeys = recordAllKeys;
            _simplifyClicks = simplifyClicks;
            _clickThresholdMs = Math.Clamp(clickThresholdMs, 40, 500);
        }
    }

    public void RecordInput(int vkCode, bool isDown, string displayLabel, bool isMonitored)
    {
        long nowMs = _clock.ElapsedMilliseconds;

        lock (_lock)
        {
            if (isDown)
            {
                CheckIdleResetLocked(nowMs);
                _lastInputTickMs = nowMs;

                _allLifetimeTotal++;
                _allSessionTotal++;
                _lifetimeCounts[vkCode] = _lifetimeCounts.TryGetValue(vkCode, out long lc) ? lc + 1 : 1;
                _sessionCounts[vkCode] = _sessionCounts.TryGetValue(vkCode, out long sc) ? sc + 1 : 1;
                _dirty = true;

                // 同步写入滑动时间窗桶，切换模式时无缝衔接
                _windowEvents.Enqueue((nowMs, vkCode, isMonitored));
                _windowCounts[vkCode] = _windowCounts.TryGetValue(vkCode, out long wc) ? wc + 1 : 1;
                _windowAllTotal++;
                if (isMonitored) _windowMonitoredTotal++;
                PruneWindowLocked(nowMs);

                _allRecentTicks.Enqueue(nowMs);
                PruneQueueLocked(_allRecentTicks, nowMs);
                if (_allRecentTicks.Count > _allPeakKps)
                {
                    _allPeakKps = _allRecentTicks.Count;
                }

                if (isMonitored)
                {
                    _monitoredLifetimeTotal++;
                    _monitoredSessionTotal++;
                    _monitoredRecentTicks.Enqueue(nowMs);
                    PruneQueueLocked(_monitoredRecentTicks, nowMs);
                    if (_monitoredRecentTicks.Count > _monitoredPeakKps)
                    {
                        _monitoredPeakKps = _monitoredRecentTicks.Count;
                    }
                }
            }

            if (_isRecording && (_recordAllKeys || isMonitored))
            {
                long offset = Math.Max(0, nowMs - _recordStartMs);
                if (isDown)
                {
                    var rec = new StreamEventRecord
                    {
                        OffsetMs = offset,
                        VkCode = vkCode,
                        Label = displayLabel,
                        IsDown = true
                    };
                    _activeDownRecords[vkCode] = rec;
                    _currentEvents.Add(rec);
                }
                else
                {
                    long? duration = null;
                    if (_activeDownRecords.Remove(vkCode, out var downRec))
                    {
                        duration = Math.Max(0, offset - downRec.OffsetMs);
                        if (_simplifyClicks && duration.Value <= _clickThresholdMs)
                        {
                            // 短按在阈值内：直接将按下条目原地合并为“单击”，不再追加松开条目
                            downRec.IsClick = true;
                            downRec.DurationMs = duration;
                            goto DoneRecord;
                        }
                    }

                    _currentEvents.Add(new StreamEventRecord
                    {
                        OffsetMs = offset,
                        VkCode = vkCode,
                        Label = displayLabel,
                        IsDown = false,
                        DurationMs = duration
                    });
                }
                DoneRecord:;
            }
        }

        StatsUpdated?.Invoke();
    }

    public long GetLifetimeTotal(StatsScope scope)
    {
        lock (_lock) return scope == StatsScope.Monitored ? _monitoredLifetimeTotal : _allLifetimeTotal;
    }

    public long GetSessionTotal(StatsScope scope)
    {
        long nowMs = _clock.ElapsedMilliseconds;
        lock (_lock)
        {
            if (_sessionMode == SessionCounterMode.SlidingWindow)
            {
                PruneWindowLocked(nowMs);
                return scope == StatsScope.Monitored ? _windowMonitoredTotal : _windowAllTotal;
            }

            CheckIdleResetLocked(nowMs);
            return scope == StatsScope.Monitored ? _monitoredSessionTotal : _allSessionTotal;
        }
    }

    public double GetCurrentKps(StatsScope scope)
    {
        long nowMs = _clock.ElapsedMilliseconds;
        lock (_lock)
        {
            var q = scope == StatsScope.Monitored ? _monitoredRecentTicks : _allRecentTicks;
            PruneQueueLocked(q, nowMs);
            return q.Count;
        }
    }

    public double GetPeakKps(StatsScope scope)
    {
        lock (_lock) return scope == StatsScope.Monitored ? _monitoredPeakKps : _allPeakKps;
    }

    public long GetKeyCount(int vkCode, CountBadgeMode mode)
    {
        if (mode == CountBadgeMode.None) return 0;
        long nowMs = _clock.ElapsedMilliseconds;
        lock (_lock)
        {
            if (mode == CountBadgeMode.Lifetime)
            {
                return GetKeyCountLocked(_lifetimeCounts, vkCode);
            }

            if (_sessionMode == SessionCounterMode.SlidingWindow)
            {
                PruneWindowLocked(nowMs);
                return GetKeyCountLocked(_windowCounts, vkCode);
            }

            CheckIdleResetLocked(nowMs);
            return GetKeyCountLocked(_sessionCounts, vkCode);
        }
    }

    private static long GetKeyCountLocked(Dictionary<int, long> dict, int vkCode)
    {
        long total = dict.TryGetValue(vkCode, out long c) ? c : 0;
        if (vkCode == 0x10)
            total += (dict.TryGetValue(0xA0, out long l) ? l : 0) + (dict.TryGetValue(0xA1, out long r) ? r : 0);
        else if (vkCode == 0x11)
            total += (dict.TryGetValue(0xA2, out long l) ? l : 0) + (dict.TryGetValue(0xA3, out long r) ? r : 0);
        else if (vkCode == 0x12)
            total += (dict.TryGetValue(0xA4, out long l) ? l : 0) + (dict.TryGetValue(0xA5, out long r) ? r : 0);
        return total;
    }

    public IReadOnlyList<KeyDistributionItem> GetDistribution(bool useLifetime, StatsScope scope, IReadOnlyList<KeyItemConfig> configuredKeys)
    {
        long nowMs = _clock.ElapsedMilliseconds;
        lock (_lock)
        {
            Dictionary<int, long> dict;
            if (useLifetime)
            {
                dict = _lifetimeCounts;
            }
            else if (_sessionMode == SessionCounterMode.SlidingWindow)
            {
                PruneWindowLocked(nowMs);
                dict = _windowCounts;
            }
            else
            {
                CheckIdleResetLocked(nowMs);
                dict = _sessionCounts;
            }

            var merged = new Dictionary<int, (string Label, long Count)>();

            if (scope == StatsScope.Monitored)
            {
                foreach (var k in configuredKeys)
                {
                    long count = GetKeyCountLocked(dict, k.VkCode);
                    string label = string.IsNullOrWhiteSpace(k.Label)
                        ? KeyCodeCatalog.GetDefaultMeta(k.VkCode).Label
                        : k.Label;
                    merged[k.VkCode] = (label, count);
                }
            }
            else
            {
                var labelMap = configuredKeys
                    .GroupBy(k => k.VkCode)
                    .ToDictionary(g => g.Key, g => g.First().Label);

                foreach (var kv in dict)
                {
                    if (kv.Value <= 0) continue;
                    string label = labelMap.TryGetValue(kv.Key, out var custom) && !string.IsNullOrWhiteSpace(custom)
                        ? custom
                        : KeyCodeCatalog.GetDefaultMeta(kv.Key).Label;
                    merged[kv.Key] = (label, kv.Value);
                }
            }

            long sum = merged.Values.Sum(v => v.Count);
            long maxCount = merged.Values.Select(v => v.Count).DefaultIfEmpty(0).Max();

            return merged
                .OrderByDescending(x => x.Value.Count)
                .ThenBy(x => x.Value.Label)
                .Take(16)
                .Select(x => new KeyDistributionItem
                {
                    VkCode = x.Key,
                    Label = x.Value.Label,
                    Count = x.Value.Count,
                    Percent = sum > 0 ? x.Value.Count * 100.0 / sum : 0.0,
                    BarRatio = maxCount > 0 ? (double)x.Value.Count / maxCount : 0.0
                })
                .ToList();
        }
    }

    public void ResetSessionCounts()
    {
        lock (_lock)
        {
            ClearSessionBucketsLocked();
        }
        StatsUpdated?.Invoke();
    }

    public void ResetLifetimeCounts()
    {
        lock (_lock)
        {
            _lifetimeCounts.Clear();
            _allLifetimeTotal = 0;
            _monitoredLifetimeTotal = 0;
            _dirty = true;
        }
        FlushSaveIfDirty();
        StatsUpdated?.Invoke();
    }

    private void CheckIdleResetLocked(long nowMs)
    {
        if (_sessionMode == SessionCounterMode.IdleAutoReset &&
            _lastInputTickMs > 0 &&
            _allSessionTotal > 0 &&
            nowMs - _lastInputTickMs >= _idleResetMs)
        {
            ClearSessionBucketsLocked();
        }
    }

    private void ClearSessionBucketsLocked()
    {
        _sessionCounts.Clear();
        _allSessionTotal = 0;
        _allPeakKps = 0;
        _allRecentTicks.Clear();
        _monitoredSessionTotal = 0;
        _monitoredPeakKps = 0;
        _monitoredRecentTicks.Clear();
        _windowEvents.Clear();
        _windowCounts.Clear();
        _windowAllTotal = 0;
        _windowMonitoredTotal = 0;
    }

    private void PruneWindowLocked(long nowMs)
    {
        while (_windowEvents.Count > 0 && nowMs - _windowEvents.Peek().TickMs > _windowMs)
        {
            var expired = _windowEvents.Dequeue();
            _windowAllTotal = Math.Max(0, _windowAllTotal - 1);
            if (expired.IsMonitored) _windowMonitoredTotal = Math.Max(0, _windowMonitoredTotal - 1);
            if (_windowCounts.TryGetValue(expired.VkCode, out long c))
            {
                if (c <= 1) _windowCounts.Remove(expired.VkCode);
                else _windowCounts[expired.VkCode] = c - 1;
            }
        }
    }

    public void StartRecording()
    {
        lock (_lock)
        {
            if (_isRecording) return;
            _isRecording = true;
            _recordStartMs = _clock.ElapsedMilliseconds;
            _recordStartedAt = DateTime.Now;
            _currentEvents = [];
            _activeDownRecords.Clear();
        }
        RecordingStateChanged?.Invoke(true);
    }

    public RecordedSession? StopRecording()
    {
        RecordedSession? session = null;
        lock (_lock)
        {
            if (!_isRecording) return null;
            _isRecording = false;
            long totalMs = Math.Max(1, _clock.ElapsedMilliseconds - _recordStartMs);
            session = new RecordedSession
            {
                StartedAt = _recordStartedAt,
                TotalDurationMs = totalMs,
                KeyDownCount = _currentEvents.Count(e => e.IsDown || e.IsClick),
                Events = _currentEvents
            };
            _recordedSessions.Insert(0, session);
            if (_recordedSessions.Count > 12)
            {
                _recordedSessions.RemoveAt(_recordedSessions.Count - 1);
            }
            _currentEvents = [];
            _activeDownRecords.Clear();
        }
        RecordingStateChanged?.Invoke(false);
        return session;
    }

    public IReadOnlyList<RecordedSession> GetRecordedSessions()
    {
        lock (_lock) return _recordedSessions.ToList();
    }

    public int GetCurrentRecordingEventCount()
    {
        lock (_lock) return _currentEvents.Count;
    }

    public static void ExportSessionJson(RecordedSession session, string filePath)
    {
        File.WriteAllText(filePath, JsonSerializer.Serialize(session, JsonOptions), Encoding.UTF8);
    }

    public static void ExportSessionCsv(RecordedSession session, string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("OffsetMs,VkCode,Label,Action,DurationMs");
        foreach (var e in session.Events)
        {
            string safeLabel = e.Label.Replace("\"", "\"\"");
            sb.AppendLine($"{e.OffsetMs},0x{e.VkCode:X2},\"{safeLabel}\",{e.ActionKind},{e.DurationMs?.ToString() ?? ""}");
        }
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
    }

    private static void PruneQueueLocked(Queue<long> queue, long nowMs)
    {
        while (queue.Count > 0 && nowMs - queue.Peek() > 1000)
        {
            queue.Dequeue();
        }
    }

    private void LoadPersistedStats()
    {
        try
        {
            string path = AppConfig.ResolveStatsPath();
            if (!File.Exists(path)) return;
            var dto = JsonSerializer.Deserialize<PersistedStatsDto>(File.ReadAllText(path));
            if (dto is null) return;
            lock (_lock)
            {
                _allLifetimeTotal = dto.LifetimeTotal;
                _monitoredLifetimeTotal = dto.MonitoredLifetimeTotal;
                _lifetimeCounts.Clear();
                foreach (var kv in dto.LifetimeCounts)
                {
                    _lifetimeCounts[kv.Key] = kv.Value;
                }
            }
        }
        catch
        {
            // 忽略损坏统计文件
        }
    }

    public void FlushSaveIfDirty()
    {
        PersistedStatsDto? snapshot = null;
        lock (_lock)
        {
            if (!_dirty) return;
            _dirty = false;
            snapshot = new PersistedStatsDto
            {
                LifetimeTotal = _allLifetimeTotal,
                MonitoredLifetimeTotal = _monitoredLifetimeTotal,
                LifetimeCounts = new Dictionary<int, long>(_lifetimeCounts)
            };
        }

        try
        {
            string path = AppConfig.ResolveStatsPath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(snapshot, JsonOptions));
        }
        catch
        {
            // 忽略偶发写盘异常
        }
    }

    public void Dispose()
    {
        _saveTimer.Dispose();
        FlushSaveIfDirty();
    }
}
