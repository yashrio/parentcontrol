using ParentControl.Cloud.Server.Services;

namespace ParentControl.Cloud.Server.Middleware;

/// <summary>
/// 网页控制台接口的登录校验：设备接口和需要身份的登录接口必须带有效令牌。
/// 电脑端使用的更新接口和网页静态文件不经过这里。
/// </summary>
public sealed class WebAuthMiddleware
{
    private const string BearerPrefix = "Bearer ";

    private readonly RequestDelegate _next;
    private readonly WebAuthService _webAuthService;

    public WebAuthMiddleware(RequestDelegate next, WebAuthService webAuthService)
    {
        _next = next;
        _webAuthService = webAuthService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!RequiresLogin(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var token = WebAuthService.ReadBearerToken(context.Request.Headers.Authorization.ToString());
        if (!_webAuthService.TryGetSession(token, out var expiresAtUtc))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"success\":false,\"message\":\"未登录或登录已失效\"}");
            return;
        }

        context.Items["WebSessionExpiresAtUtc"] = expiresAtUtc;
        await _next(context);
    }

    private static bool RequiresLogin(PathString path)
    {
        var value = (path.Value ?? string.Empty).TrimEnd('/');

        if (value.StartsWith("/api/devices", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase))
        {
            // 登录和“是否已配置密码”本身不需要令牌。
            return !value.EndsWith("/login", StringComparison.OrdinalIgnoreCase)
                   && !value.EndsWith("/status", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
