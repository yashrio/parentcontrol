using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ParentControl.Cloud.Server;

public class Program
{
    public static void Main(string[] args)
    {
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

        // API 路由
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });

        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("ParentControl Cloud Server starting...");
        
        app.Run();
    }
}
