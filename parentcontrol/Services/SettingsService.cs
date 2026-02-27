using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using parentcontrol.Models;

namespace parentcontrol.Services;

/// <summary>
/// 设置管理服务
/// </summary>
public class SettingsService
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

    private AppSettings _settings = new();
    private DailyUsageRecord _usage = new();

    public AppSettings Settings => _settings;
    public DailyUsageRecord Usage => _usage;

    public SettingsService()
    {
        LoadSettings();
        LoadUsage();
    }

    /// <summary>
    /// 加载设置
    /// </summary>
    public void LoadSettings()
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
                    PasswordHash = HashPassword("123456"),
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

    /// <summary>
    /// 保存设置
    /// </summary>
    public void SaveSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(_settings, options);
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"保存设置失败: {ex.Message}");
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
                
                // 如果是新的日期，重置记录
                if (_usage.Date != DateOnly.FromDateTime(DateTime.Today))
                {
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
            File.WriteAllText(UsagePath, json);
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
        _usage.TotalSeconds += seconds;
        _usage.IsOverLimit = _settings.EnableDailyLimit && 
                             _usage.TotalSeconds >= _settings.MaxDailyMinutes * 60;
        SaveUsage();
    }

    /// <summary>
    /// 检查是否超时
    /// </summary>
    public bool IsOverTimeLimit()
    {
        if (!_settings.EnableDailyLimit)
        {
            return false;
        }
        return _usage.TotalSeconds >= _settings.MaxDailyMinutes * 60;
    }

    /// <summary>
    /// 检查当前是否在允许的时间段内
    /// </summary>
    public bool IsWithinAllowedTime()
    {
        if (!_settings.EnableTimeSlotLimit || _settings.AllowedTimeSlots.Count == 0)
        {
            return true;
        }
        return _settings.AllowedTimeSlots.Any(slot => slot.IsCurrentTimeInSlot());
    }

    /// <summary>
    /// 获取剩余使用时间（分钟）
    /// </summary>
    public int GetRemainingMinutes()
    {
        if (!_settings.EnableDailyLimit)
        {
            return -1; // 无限制
        }
        var remaining = _settings.MaxDailyMinutes - (_usage.TotalSeconds / 60);
        return Math.Max(0, remaining);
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
        if (!_settings.EnableDailyLimit)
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
}
