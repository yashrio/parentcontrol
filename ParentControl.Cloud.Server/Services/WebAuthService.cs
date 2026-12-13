using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using ParentControl.Shared.Auth;

namespace ParentControl.Cloud.Server.Services;

/// <summary>
/// 网页控制台的登录：密码来自服务端配置文件，登录后发放令牌。
/// 电脑端不走这里，它用连接地址里的设备 Token。
/// </summary>
public sealed class WebAuthService
{
    public const string SectionName = "WebAuth";
    private const int DefaultSessionHours = 168;

    private readonly IConfiguration _configuration;
    private readonly ConcurrentDictionary<string, DateTime> _sessions = new(StringComparer.Ordinal);

    public WebAuthService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// 配置文件里是否设置了登录密码（明文或哈希，二选一）。没有设置时拒绝登录。
    /// </summary>
    public bool IsPasswordConfigured =>
        !string.IsNullOrWhiteSpace(PasswordHash) || !string.IsNullOrWhiteSpace(Password);

    private string? PasswordHash => _configuration[$"{SectionName}:PasswordHash"];
    private string? Password => _configuration[$"{SectionName}:Password"];

    private TimeSpan SessionLifetime =>
        int.TryParse(_configuration[$"{SectionName}:SessionHours"], out var hours) && hours > 0
            ? TimeSpan.FromHours(hours)
            : TimeSpan.FromHours(DefaultSessionHours);

    /// <summary>
    /// 校验登录密码。优先使用哈希，其次才看明文。
    /// </summary>
    public bool VerifyPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var hash = PasswordHash;
        if (!string.IsNullOrWhiteSpace(hash))
        {
            return ParentControl.Shared.Auth.PasswordHasher.Verify(password, hash);
        }

        var plainText = Password;
        return !string.IsNullOrWhiteSpace(plainText)
               && CryptographicOperations.FixedTimeEquals(
                   Encoding.UTF8.GetBytes(password),
                   Encoding.UTF8.GetBytes(plainText));
    }

    public (string Token, DateTime ExpiresAtUtc) CreateSession()
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expiresAtUtc = DateTime.UtcNow + SessionLifetime;
        _sessions[token] = expiresAtUtc;
        return (token, expiresAtUtc);
    }

    public bool TryGetSession(string? token, out DateTime expiresAtUtc)
    {
        expiresAtUtc = default;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        if (!_sessions.TryGetValue(token, out var expires))
        {
            return false;
        }

        if (expires <= DateTime.UtcNow)
        {
            _sessions.TryRemove(token, out _);
            return false;
        }

        expiresAtUtc = expires;
        return true;
    }

    public void EndSession(string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            _sessions.TryRemove(token, out _);
        }
    }

    /// <summary>
    /// 从请求的 Authorization: Bearer 头里取出令牌。
    /// </summary>
    public static string? ReadBearerToken(string? authorizationHeader)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader))
        {
            return null;
        }

        const string prefix = "Bearer ";
        return authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? authorizationHeader[prefix.Length..].Trim()
            : null;
    }
}
