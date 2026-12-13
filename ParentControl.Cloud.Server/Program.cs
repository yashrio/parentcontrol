using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ParentControl.Shared.Auth;

namespace ParentControl.Cloud.Server;

public class Program
{
    public static void Main(string[] args)
    {
        // 生成网页登录密码的哈希后直接退出，不启动服务。
        if (TryHashWebPassword(args, out var passwordHash))
        {
            Console.WriteLine(passwordHash);
            return;
        }

        var builder = WebApplication.CreateBuilder(args);

        // 配置日志文件
        var logDir = Path.Combine(AppContext.BaseDirectory, "logs");
        if (!Directory.Exists(logDir))
            Directory.CreateDirectory(logDir);
        var logFile = Path.Combine(logDir, $"server-{DateTime.Now:yyyyMMdd}.log");

        // 配置日志
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        builder.Logging.AddProvider(new ServerFileLoggerProvider(logFile));
        builder.Logging.SetMinimumLevel(LogLevel.Information);

        // 添加服务
        builder.Services.AddSingleton<Services.ConnectionManager>();
        builder.Services.AddSingleton<Services.DeviceManager>();
        builder.Services.AddSingleton<Services.WebAuthService>();
        builder.Services.AddSingleton<Services.LoginThrottle>();
        builder.Services.AddControllers();

        // 配置CORS
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowAll",
                builder =>
                {
                    builder.AllowAnyOrigin()
                               .AllowAnyMethod()
                               .AllowAnyHeader();
                });
        });

        var app = builder.Build();

        // 确保 wwwroot 目录存在
        var wwwrootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (!Directory.Exists(wwwrootPath))
        {
            Directory.CreateDirectory(wwwrootPath);
        }

        // 配置中间件管道 - 顺序很重要！
        app.UseCors("AllowAll");

        // WebSocket 必须在静态文件之前启用，否则升级请求会被拦截
        app.UseWebSockets();

        // WebSocket 中间件必须在静态文件之前，处理根路径的 WebSocket 连接
        app.UseMiddleware<Middleware.WebSocketMiddleware>();

        // 默认文件中间件（必须在 UseStaticFiles 之前）
        app.UseDefaultFiles(new DefaultFilesOptions
        {
            DefaultFileNames = new List<string> { "index.html" }
        });

        // 静态文件中间件
        app.UseStaticFiles();

        app.UseRouting();

        // 网页控制台接口的登录校验（设备接口需要令牌，更新接口不需要）
        app.UseMiddleware<Middleware.WebAuthMiddleware>();

        // API 路由
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });

        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("ParentControl Cloud Server starting...");

        // 没有密码时网页拒绝登录，所以要在启动日志里明确提示。
        if (!app.Services.GetRequiredService<Services.WebAuthService>().IsPasswordConfigured)
        {
            logger.LogWarning(
                "WebAuth:PasswordHash（或 WebAuth:Password）尚未配置，网页控制台将无法登录。"
                + "可用 --hash-web-password <密码> 生成哈希后填入配置文件。");
        }
        
        app.Run();
    }

    /// <summary>
    /// 处理 --hash-web-password：打印密码哈希并返回 true。密码也可以放在环境变量 WEBAUTH_PASSWORD 里。
    /// </summary>
    private static bool TryHashWebPassword(string[] args, out string passwordHash)
    {
        passwordHash = string.Empty;
        var index = Array.IndexOf(args, "--hash-web-password");
        if (index < 0)
        {
            return false;
        }

        var password = index + 1 < args.Length
            ? args[index + 1]
            : Environment.GetEnvironmentVariable("WEBAUTH_PASSWORD");
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine(
                "用法：ParentControl.Cloud.Server --hash-web-password <密码>（或预先设置环境变量 WEBAUTH_PASSWORD）");
            Environment.ExitCode = 2;
            return true;
        }

        passwordHash = PasswordHasher.Hash(password);
        return true;
    }
}
