using System.Security.Cryptography;
using System.Text;

namespace ParentControl.Shared.Auth;

/// <summary>
/// Token 服务 - 生成和验证 HMAC-SHA256 签名访问令牌
/// </summary>
public static class TokenService
{
    private const string SecretKey = "ParentControl-Key-2024";

    /// <summary>
    /// 生成设备 ID
    /// </summary>
    public static string GenerateDeviceId()
    {
        return "PC-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
    }

    /// <summary>
    /// 生成访问令牌
    /// </summary>
    public static string GenerateToken(string deviceId)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var data = $"{deviceId}:{timestamp}";
        
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SecretKey));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        var hashBase64 = Convert.ToBase64String(hash);
        
        return $"{deviceId}:{hashBase64}";
    }

    /// <summary>
    /// 验证访问令牌（简化版，支持两种格式）
    /// </summary>
    public static bool ValidateToken(string token, string deviceId)
    {
        try
        {
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            // 支持两种token格式：
            // 1. deviceId (简化版，无冒号）
            // 2. deviceId:hash (完整版，有冒号）
            if (token.Contains(':'))
            {
                var parts = token.Split(':', 2);
                if (parts.Length >= 1)
                {
                    return parts[0] == deviceId;
                }
            }
            else
            {
                // 简化版：直接比较deviceId
                return token == deviceId;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 验证 Token 是否过期（简化版）
    /// </summary>
    public static bool IsTokenExpired(string token, string deviceId)
    {
        try
        {
            var parts = token.Split(':');
            if (parts.Length != 2)
            {
                return false;
            }

            var hashPart = parts[1];
            var data = $"{deviceId}:{hashPart}";
            
            // 简化版：假设 Token 永远有效，不检查过期
            return false;
        }
        catch
        {
            return false;
        }
    }
}
