using Microsoft.AspNetCore.Mvc;
using ParentControl.Cloud.Server.Services;

namespace ParentControl.Cloud.Server.Controllers;

/// <summary>
/// 网页控制台的登录接口。
/// </summary>
public class LoginRequest
{
    public string? Password { get; set; }
}

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly WebAuthService _webAuthService;
    private readonly LoginThrottle _loginThrottle;

    public AuthController(WebAuthService webAuthService, LoginThrottle loginThrottle)
    {
        _webAuthService = webAuthService;
        _loginThrottle = loginThrottle;
    }

    /// <summary>
    /// 服务端是否配置了登录密码。不需要登录。
    /// </summary>
    [HttpGet("status")]
    public IActionResult Status() => Ok(new { success = true, configured = _webAuthService.IsPasswordConfigured });

    /// <summary>
    /// 用密码换取登录令牌。
    /// </summary>
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest? request)
    {
        if (!_webAuthService.IsPasswordConfigured)
        {
            return BadRequest(new { success = false, code = "notConfigured", message = "服务端未配置登录密码" });
        }

        var sourceKey = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (_loginThrottle.IsBlocked(sourceKey, out var remaining))
        {
            var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new
                {
                    success = false,
                    code = "throttled",
                    message = $"密码错误次数过多，请 {retryAfterSeconds} 秒后再试",
                    retryAfterSeconds
                });
        }

        if (!_webAuthService.VerifyPassword(request?.Password))
        {
            _loginThrottle.RecordFailure(sourceKey);
            return Unauthorized(new { success = false, code = "badPassword", message = "密码错误" });
        }

        _loginThrottle.Reset(sourceKey);
        var (token, expiresAtUtc) = _webAuthService.CreateSession();
        return Ok(new { success = true, token, expiresAt = expiresAtUtc });
    }

    /// <summary>
    /// 注销当前令牌。
    /// </summary>
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        _webAuthService.EndSession(WebAuthService.ReadBearerToken(Request.Headers.Authorization.ToString()));
        return Ok(new { success = true });
    }

    /// <summary>
    /// 当前令牌是否仍然有效，以及何时过期。
    /// </summary>
    [HttpGet("me")]
    public IActionResult Me()
    {
        var expiresAtUtc = HttpContext.Items["WebSessionExpiresAtUtc"];
        return expiresAtUtc is DateTime expires
            ? Ok(new { success = true, expiresAt = expires })
            : Unauthorized(new { success = false, message = "未登录或登录已失效" });
    }
}
