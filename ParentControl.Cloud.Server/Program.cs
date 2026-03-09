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

        // 配置中间件管道 - 顺序很重要！
        app.UseCors("AllowAll");
        app.UseRouting();  // 必须在 UseEndpoints 之前
        app.UseWebSockets();

        // API 路由必须在 WebSocket 中间件之前注册
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });

        // WebSocket 中间件最后处理非 API 请求
        app.UseMiddleware<Middleware.WebSocketMiddleware>();

        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("ParentControl Cloud Server starting...");
        
        app.Run();
    }
}
