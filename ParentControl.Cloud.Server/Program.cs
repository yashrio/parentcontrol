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

        // 配置中间件管道
        app.UseCors("AllowAll"); // 必须在其他中间件之前
        app.UseWebSockets();
        app.UseMiddleware<Middleware.WebSocketMiddleware>();
        app.UseRouting();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });

        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("ParentControl Cloud Server starting...");
        
        app.Run();
    }
}
