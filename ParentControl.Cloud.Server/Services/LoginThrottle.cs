using System.Collections.Concurrent;

namespace ParentControl.Cloud.Server.Services;

/// <summary>
/// 登录失败限速：同一来源在时间窗口内失败次数达到上限后，暂时拒绝登录，防止猜密码。
/// 状态只在内存里，服务端重启后清空。
/// </summary>
public sealed class LoginThrottle
{
    public static readonly int MaxFailures = 10;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (DateTime WindowStartUtc, int Count)> _failures = new(StringComparer.Ordinal);
    private readonly Func<DateTime> _nowUtc;

    public LoginThrottle(Func<DateTime>? nowUtc = null)
    {
        _nowUtc = nowUtc ?? (() => DateTime.UtcNow);
    }

    public bool IsBlocked(string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_failures.TryGetValue(key, out var failure))
        {
            return false;
        }

        var elapsed = _nowUtc() - failure.WindowStartUtc;
        if (elapsed >= Window)
        {
            return false;
        }

        if (failure.Count < MaxFailures)
        {
            return false;
        }

        remaining = Window - elapsed;
        return true;
    }

    public void RecordFailure(string key)
    {
        var now = _nowUtc();
        _failures.AddOrUpdate(
            key,
            _ => (now, 1),
            (_, existing) => now - existing.WindowStartUtc < Window
                ? (existing.WindowStartUtc, existing.Count + 1)
                : (now, 1));
    }

    public void Reset(string key)
    {
        _failures.TryRemove(key, out _);
    }
}
