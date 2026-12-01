using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 设置管理服务
/// </summary>
public class SettingsService : IDisposable
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ParentControl",
        "settings.json"
    );

    private static readonly string UsagePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ParentControl",
        "usage.json"
    );

    private static readonly string HistoryDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ParentControl",
        "history"
    );

    private AppSettings _settings = new();
    private DailyUsageRecord _usage = new();
    private FileSystemWatcher? _settingsWatcher;
    private readonly object _lockObject = new();
    private bool _isDisposed;
    private bool _isSaving;

    public AppSettings Settings => _settings;
    public DailyUsageRecord Usage => _usage;

    /// <summary>
    /// 配置变更事件
    /// </summary>
    public event EventHandler? SettingsChanged;
    public event EventHandler<ScenarioActivatedEventArgs>? ScenarioActivated;

    public SettingsService()
    {
        LoadSettings();
        LoadUsage();
        InitializeFileWatcher();
    }

    /// <summary>
    /// 初始化文件监视器
    /// </summary>
    private void InitializeFileWatcher()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }

            // 确保目录存在
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _settingsWatcher = new FileSystemWatcher(directory)
            {
                Filter = "settings.json",
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };

            // 防抖处理：延迟加载以避免保存时的重复触发
            var debounceTimer = new System.Timers.Timer(500) { AutoReset = false };
            debounceTimer.Elapsed += (s, e) =>
            {
                ReloadSettings();
            };

            _settingsWatcher.Changed += (s, e) =>
            {
                if (!_isSaving && e.ChangeType == WatcherChangeTypes.Changed)
                {
                    debounceTimer.Stop();
                    debounceTimer.Start();
                }
            };

            System.Diagnostics.Debug.WriteLine("Settings file watcher initialized");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to initialize file watcher: {ex.Message}");
        }
    }

    /// <summary>
    /// 重新加载设置（当文件被外部修改时）
    /// </summary>
    public void ReloadSettings()
    {
        lock (_lockObject)
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    return;
                }

                var json = File.ReadAllText(SettingsPath);
                var newSettings = JsonSerializer.Deserialize<AppSettings>(json);

                if (newSettings != null)
                {
                    _settings = newSettings;
                    System.Diagnostics.Debug.WriteLine("Settings reloaded from file");

                    // 触发配置变更事件
                    SettingsChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to reload settings: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 加载设置
    /// </summary>
    public void LoadSettings()
    {
        lock (_lockObject)
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
                else
                {
                    // 首次运行，设置默认密码
                    _settings = new AppSettings
                    {
                        PasswordHash = HashPassword("20260308"),
                        MaxDailyMinutes = 120,
                        AllowedTimeSlots = new List<TimeSlot>
                        {
                            new() { StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(22, 0), Description = "默认时段" }
                        }
                    };
                    SaveSettings();
                }
            }
            catch
            {
                _settings = new AppSettings();
            }
        }
    }

    /// <summary>
    /// 保存设置
    /// </summary>
    public void SaveSettings()
    {
        lock (_lockObject)
        {
            try
            {
                _isSaving = true;
                var directory = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(_settings, options);
                File.WriteAllText(SettingsPath, json);
                System.Diagnostics.Debug.WriteLine("Settings saved to file");

                // 手动触发配置变更事件（文件监视器会跳过我们自己保存的文件）
                Task.Run(async () =>
                {
                    // 延迟触发，让文件写入完成
                    await Task.Delay(100);
                    SettingsChanged?.Invoke(this, EventArgs.Empty);
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"保存设置失败: {ex.Message}");
            }
            finally
            {
                // 延迟重置保存标志，确保文件系统事件不会立即触发重新加载
                Task.Run(async () =>
                {
                    await Task.Delay(1000);
                    _isSaving = false;
                });
            }
        }
    }

    /// <summary>
    /// 加载使用记录
    /// </summary>
    public void LoadUsage()
    {
        try
        {
            if (File.Exists(UsagePath))
            {
                var json = File.ReadAllText(UsagePath);
                _usage = JsonSerializer.Deserialize<DailyUsageRecord>(json) ?? DailyUsageRecord.GetToday();
                NormalizeUsage(_usage);

                // 如果是新的日期，先备份旧数据，再重置记录
                if (_usage.Date != DateOnly.FromDateTime(DateTime.Today))
                {
                    BackupUsageFile(_usage.Date);
                    CleanupOldHistoryFiles();
                    _usage = DailyUsageRecord.GetToday();
                }
            }
            else
            {
                _usage = DailyUsageRecord.GetToday();
            }
        }
        catch
        {
            _usage = DailyUsageRecord.GetToday();
            NormalizeUsage(_usage);
        }
    }

    private static void NormalizeUsage(DailyUsageRecord usage)
    {
        if (usage.Date == default)
        {
            usage.Date = DateOnly.FromDateTime(DateTime.Today);
        }

        foreach (var app in usage.AppUsages)
        {
            if (string.IsNullOrWhiteSpace(app.UsageKey))
            {
                app.UsageKey = UsageMath.GetUsageKey(app.ProcessName, app.ExecutablePath);
            }

            foreach (var session in app.Sessions.Where(session => session.EndTime is null))
            {
                session.EndTime = session.StartTime > app.LastActiveTime
                    ? session.StartTime
                    : app.LastActiveTime;
            }
        }
    }

    /// <summary>
    /// 保存使用记录
    /// </summary>
    public void SaveUsage()
    {
        try
        {
            var directory = Path.GetDirectoryName(UsagePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(_usage, options);
            var temporaryPath = $"{UsagePath}.{Environment.ProcessId}.tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, UsagePath, overwrite: true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"保存使用记录失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 增加使用时间
    /// </summary>
    public void AddUsageSeconds(int seconds)
    {
        AddUsageMilliseconds(seconds * 1000L);
    }

    /// <summary>
    /// 增加实际活跃使用时间（毫秒）
    /// </summary>
    public void AddUsageMilliseconds(long milliseconds)
    {
        if (milliseconds <= 0)
        {
            return;
        }

        _usage.TotalMilliseconds += milliseconds;

        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();
        _usage.IsOverLimit = effectiveSettings.EnableDailyLimit &&
                             _usage.TotalSeconds >= effectiveSettings.MaxDailyMinutes * 60;
        SaveUsage();
    }

    /// <summary>
    /// 检查是否超时
    /// </summary>
    public bool IsOverTimeLimit()
    {
        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();

        if (!effectiveSettings.EnableDailyLimit)
        {
            return false;
        }
        return _usage.TotalSeconds >= effectiveSettings.MaxDailyMinutes * 60;
    }

    /// <summary>
    /// 检查当前是否在允许的时间段内
    /// </summary>
    public bool IsWithinAllowedTime()
    {
        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();

        if (!effectiveSettings.EnableTimeSlotLimit || effectiveSettings.AllowedTimeSlots.Count == 0)
        {
            return true;
        }
        return effectiveSettings.AllowedTimeSlots.Any(slot => slot.IsCurrentTimeInSlot());
    }

    /// <summary>
    /// 获取剩余使用时间（分钟）
    /// </summary>
    public int GetRemainingMinutes()
    {
        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();

        if (!effectiveSettings.EnableDailyLimit)
        {
            return -1; // 无限制
        }
        var remaining = effectiveSettings.MaxDailyMinutes - (_usage.TotalSeconds / 60);
        return Math.Max(0, remaining);
    }

    /// <summary>
    /// 获取剩余使用时间（秒），按毫秒数据向上取整，避免提前显示为 0。
    /// </summary>
    public int GetRemainingSeconds()
    {
        var effectiveSettings = GetEffectiveSettings();
        if (!effectiveSettings.EnableDailyLimit)
        {
            return -1;
        }

        var remainingMilliseconds =
            effectiveSettings.MaxDailyMinutes * 60_000L - _usage.TotalMilliseconds;
        return remainingMilliseconds <= 0
            ? 0
            : (int)Math.Ceiling(remainingMilliseconds / 1000.0);
    }

    /// <summary>
    /// 获取当前时间段的剩余秒数（用于时间段限制警告）
    /// </summary>
    public int GetTimeSlotRemainingSeconds()
    {
        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();

        if (!effectiveSettings.EnableTimeSlotLimit || effectiveSettings.AllowedTimeSlots.Count == 0)
        {
            return -1; // 无限制
        }

        var now = DateTime.Now;
        var currentTime = TimeOnly.FromDateTime(now);

        // 找到包含当前时间的时间段
        var currentSlot = effectiveSettings.AllowedTimeSlots
            .Where(s => s.IsCurrentTimeInSlot())
            .OrderByDescending(s => s.EndTime)
            .FirstOrDefault();

        if (currentSlot == null)
        {
            // 当前不在任何允许的时间段内
            return 0;
        }

        // 计算到当前时间段结束的剩余秒数
        var endDateTime = now.Date.Add(currentSlot.EndTime.ToTimeSpan());
        var remainingSeconds = (int)(endDateTime - now).TotalSeconds;
        return Math.Max(0, remainingSeconds);
    }

    /// <summary>
    /// 哈希密码
    /// </summary>
    public static string HashPassword(string password)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        var hash = SHA256.HashData(bytes);
        return Convert.ToBase64String(hash);
    }

    /// <summary>
    /// 验证密码
    /// </summary>
    public bool VerifyPassword(string password)
    {
        if (string.IsNullOrEmpty(_settings.PasswordHash))
        {
            return string.IsNullOrEmpty(password);
        }
        return _settings.PasswordHash == HashPassword(password);
    }

    /// <summary>
    /// 设置密码
    /// </summary>
    public void SetPassword(string password)
    {
        _settings.PasswordHash = HashPassword(password);
        SaveSettings();
    }

    /// <summary>
    /// 获取剩余时间显示文本
    /// </summary>
    public string GetRemainingTimeText()
    {
        // 使用生效的配置（考虑场景模板）
        var effectiveSettings = GetEffectiveSettings();

        if (!effectiveSettings.EnableDailyLimit)
        {
            return "无限制";
        }
        var remaining = GetRemainingMinutes();
        if (remaining <= 0)
        {
            return "已超时";
        }
        if (remaining < 60)
        {
            return $"{remaining}分钟";
        }
        var hours = remaining / 60;
        var mins = remaining % 60;
        return $"{hours}小时{mins}分钟";
    }

    /// <summary>
    /// 备份使用记录文件
    /// </summary>
    private void BackupUsageFile(DateOnly date)
    {
        try
        {
            if (!File.Exists(UsagePath))
                return;

            // 确保历史目录存在
            if (!Directory.Exists(HistoryDirectory))
            {
                Directory.CreateDirectory(HistoryDirectory);
            }

            // 按日期命名备份文件
            var backupFileName = $"usage_{date:yyyyMMdd}.json";
            var backupPath = Path.Combine(HistoryDirectory, backupFileName);

            // 复制文件（如果已存在则不覆盖，保留最早的数据）
            if (!File.Exists(backupPath))
            {
                File.Copy(UsagePath, backupPath, overwrite: false);
                System.Diagnostics.Debug.WriteLine($"已备份使用记录到: {backupPath}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"备份使用记录失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取指定日期的使用记录
    /// </summary>
    public DailyUsageRecord? GetUsageByDate(DateOnly date)
    {
        try
        {
            // 如果是今天，返回当前数据
            if (date == DateOnly.FromDateTime(DateTime.Today))
            {
                return _usage;
            }

            // 否则从历史文件读取
            var historyFileName = $"usage_{date:yyyyMMdd}.json";
            var historyPath = Path.Combine(HistoryDirectory, historyFileName);

            if (File.Exists(historyPath))
            {
                var json = File.ReadAllText(historyPath);
                var history = JsonSerializer.Deserialize<DailyUsageRecord>(json);
                if (history is not null)
                {
                    NormalizeUsage(history);
                }
                return history;
            }

            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"读取历史使用记录失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 清理超过30天的历史数据
    /// </summary>
    private void CleanupOldHistoryFiles()
    {
        try
        {
            if (!Directory.Exists(HistoryDirectory))
            {
                return;
            }

            var cutoffDate = DateTime.Today.AddDays(-30);
            var files = Directory.GetFiles(HistoryDirectory, "usage_*.json");
            int deletedCount = 0;

            foreach (var file in files)
            {
                try
                {
                    var fileName = Path.GetFileNameWithoutExtension(file);
                    if (fileName.StartsWith("usage_") && fileName.Length == 14)
                    {
                        if (DateOnly.TryParseExact(fileName.Substring(6), "yyyyMMdd", out var date))
                        {
                            if (date.ToDateTime(TimeOnly.MinValue) < cutoffDate)
                            {
                                File.Delete(file);
                                deletedCount++;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"删除过期历史文件失败: {ex.Message}");
                }
            }

            if (deletedCount > 0)
            {
                System.Diagnostics.Debug.WriteLine($"已清理 {deletedCount} 个过期历史文件");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"清理历史文件失败: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _settingsWatcher?.Dispose();
        }
    }

    #region 场景模板管理

    /// <summary>
    /// 激活指定的场景
    /// </summary>
    public void ActivateScenario(string? scenarioId)
    {
        if (string.IsNullOrEmpty(scenarioId))
        {
            // 使用全局默认配置
            _settings.ActiveScenarioId = null;
            SaveSettings();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
            ScenarioActivated?.Invoke(this, new ScenarioActivatedEventArgs(null, "默认配置"));
            return;
        }

        var scenario = _settings.ScenarioTemplates.FirstOrDefault(s => s.Id == scenarioId);
        if (scenario != null && scenario.IsEnabled)
        {
            _settings.ActiveScenarioId = scenarioId;
            SaveSettings();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
            ScenarioActivated?.Invoke(this, new ScenarioActivatedEventArgs(scenarioId, scenario.Name));
        }
    }

    /// <summary>
    /// 获取当前激活的场景
    /// </summary>
    public ScenarioTemplate? GetActiveScenario()
    {
        if (string.IsNullOrEmpty(_settings.ActiveScenarioId))
            return null;
        return _settings.ScenarioTemplates.FirstOrDefault(s => s.Id == _settings.ActiveScenarioId);
    }

    /// <summary>
    /// 获取当前生效的配置（考虑场景模板）
    /// </summary>
    public AppSettings GetEffectiveSettings()
    {
        var scenario = GetActiveScenario();
        if (scenario == null)
        {
            System.Diagnostics.Debug.WriteLine($"[Settings] Using default settings. ActiveScenarioId={_settings.ActiveScenarioId}");
            return _settings;
        }

        System.Diagnostics.Debug.WriteLine($"[Settings] Using scenario: {scenario.Name} (ID: {scenario.Id})");
        System.Diagnostics.Debug.WriteLine($"[Settings] Scenario config: MaxDailyMinutes={scenario.MaxDailyMinutes}, EnableDailyLimit={scenario.EnableDailyLimit}");

        // 创建临时配置对象，应用场景模板的设置
        var effective = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(_settings));
        if (effective == null) return _settings;

        // 应用场景模板的设置
        effective.MaxDailyMinutes = scenario.MaxDailyMinutes;
        effective.EnableDailyLimit = scenario.EnableDailyLimit;
        effective.AllowedTimeSlots = scenario.AllowedTimeSlots;
        effective.EnableTimeSlotLimit = scenario.EnableTimeSlotLimit;
        effective.ActionOnTimeLimit = scenario.ActionOnTimeLimit;
        effective.TimeLimitWarningSeconds = scenario.TimeLimitWarningSeconds;
        effective.TimeLimitActionDelaySeconds = scenario.TimeLimitActionDelaySeconds;

        // 合并全局禁用列表和场景禁用列表
        var allBlockedApps = new List<BlockedApp>(_settings.BlockedApps.Where(a => a.IsEnabled));

        // 处理场景特定的禁用应用（需要检查时间段）
        foreach (var app in scenario.BlockedApps.Where(a => a.IsEnabled))
        {
            if (app.IsCurrentTimeBlocked())
            {
                allBlockedApps.Add(new BlockedApp
                {
                    Name = app.Name,
                    ProcessName = app.ProcessName,
                    ExecutablePath = app.ExecutablePath,
                    IsEnabled = true,
                    BlockCount = app.BlockCount
                });
            }
        }

        effective.BlockedApps = allBlockedApps;

        return effective;
    }

    /// <summary>
    /// 添加场景模板
    /// </summary>
    public void AddScenario(ScenarioTemplate scenario)
    {
        _settings.ScenarioTemplates.Add(scenario);
        SaveSettings();
    }

    /// <summary>
    /// 更新场景模板
    /// </summary>
    public void UpdateScenario(ScenarioTemplate scenario)
    {
        var index = _settings.ScenarioTemplates.FindIndex(s => s.Id == scenario.Id);
        if (index >= 0)
        {
            _settings.ScenarioTemplates[index] = scenario;
            SaveSettings();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 删除场景模板
    /// </summary>
    public void DeleteScenario(string scenarioId)
    {
        var scenario = _settings.ScenarioTemplates.FirstOrDefault(s => s.Id == scenarioId);
        if (scenario != null)
        {
            _settings.ScenarioTemplates.Remove(scenario);
            // 如果删除的是当前激活的场景，则切回全局默认配置
            if (_settings.ActiveScenarioId == scenarioId)
            {
                _settings.ActiveScenarioId = null;
            }
            SaveSettings();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 添加应用到禁用列表（从应用使用统计）
    /// </summary>
    public void AddBlockedApp(string name, string processName, string? executablePath = null)
    {
        // 检查是否已存在
        var existing = _settings.BlockedApps.FirstOrDefault(a =>
            a.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            _settings.BlockedApps.Add(new BlockedApp
            {
                Name = name,
                ProcessName = processName,
                ExecutablePath = executablePath,
                IsEnabled = true
            });
            SaveSettings();
        }
    }

    /// <summary>
    /// 添加应用到场景的禁用列表
    /// </summary>
    public void AddBlockedAppToScenario(string scenarioId, string name, string processName, string? executablePath = null)
    {
        var scenario = _settings.ScenarioTemplates.FirstOrDefault(s => s.Id == scenarioId);
        if (scenario == null) return;

        // 检查是否已存在
        var existing = scenario.BlockedApps.FirstOrDefault(a =>
            a.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            scenario.BlockedApps.Add(new BlockedAppInScenario
            {
                Name = name,
                ProcessName = processName,
                ExecutablePath = executablePath,
                IsEnabled = true
            });
            SaveSettings();
        }
    }

    #endregion
}

/// <summary>
/// 场景激活事件参数
/// </summary>
public class ScenarioActivatedEventArgs : EventArgs
{
    public string? ScenarioId { get; }
    public string ScenarioName { get; }

    public ScenarioActivatedEventArgs(string? scenarioId, string scenarioName)
    {
        ScenarioId = scenarioId;
        ScenarioName = scenarioName;
    }
}
