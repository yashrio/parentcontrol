# ParentControl 远程控制功能

## 概述

ParentControl 远程控制功能允许家长通过移动设备（H5 Web 或安卓 APP）远程管理家长控制端的状态、修改配置、锁屏和关机。

## 系统架构

```
H5 Mobile / Android APP
        ↓ (WebSocket)
    Cloud Server (ASP.NET Core 8)
        ↓ (WebSocket)
    ParentControl PC (Windows Forms)
```

## 技术栈

- **Cloud Server**: ASP.NET Core 8
- **Client**: .NET 8
- **通信协议**: 原生 WebSocket + JSON 消息
- **加密**: AES-256-CBC（消息加密）
- **认证**: HMAC-SHA256 Token

## 项目结构

### Cloud Server (`ParentControl.Cloud.Server`)
- `Middleware/WebSocketMiddleware.cs` - WebSocket 连接处理
- `Services/ConnectionManager.cs` - 连接管理
- `Services/DeviceManager.cs` - 设备状态管理
- `Controllers/DevicesController.cs` - REST API

### Client (`ParentControl.Client.Client`)
- `Services/RemoteControlClient.cs` - WebSocket 客户端
- `Services/CommandHandler.cs` - 远程命令处理
- `Services/StatusReporter.cs` - 状态上报

### Shared Modules
- `ParentControl.Shared.Cryptography` - AES 加密/解密
- `ParentControl.Shared.Protocol` - 消息协议定义
- `ParentControl.Shared.Auth` - Token 认证

### Web UI (`ParentControl.Web`)
- `wwwroot/index.html` - 移动端 H5 界面
- `wwwroot/css/style.css` - 响应式样式
- `wwwroot/js/app.js` - WebSocket 客户端逻辑

## 部署步骤

### 1. 部署 Cloud Server

```bash
# 构建
cd ParentControl.Cloud.Server
dotnet build -c Release

# 发布（自包含）
dotnet publish -c Release -r linux-x64 --self-contained

# 运行
cd bin/Release/net8.0/linux-x64/publish
./ParentControl.Cloud.Server
```

服务器将监听 `http://localhost:5000`

### 2. 部署 Web UI

```bash
# 构建静态文件
cd ParentControl.Web
dotnet build

# 将 wwwroot 目录部署到 Web 服务器
# 例如：Nginx, Apache, 或 IIS
```

访问 `http://your-web-server/index.html` 打开 H5 界面

### 3. 集成到 ParentControl 主程序

在 `parentcontrol/Program.cs` 或 `Form1.cs` 中添加：

```csharp
using ParentControl.Client.Client.Services;
using Microsoft.Extensions.Logging;

// 创建 logger
using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.AddConsole();
});
var logger = loggerFactory.CreateLogger<RemoteControlClient>();

// 创建远程控制客户端
var deviceId = TokenService.GenerateDeviceId();
var token = TokenService.GenerateToken(deviceId);
var client = new RemoteControlClient(
    "ws://your-cloud-server.com:5000",
    deviceId,
    token,
    logger);

// 连接服务器
await client.ConnectAsync();

// 创建命令处理器
var commandHandler = new CommandHandler(
    client,
    onLockScreen: () => {
        // 调用 SystemActionService.LockScreen()
    },
    onShutdown: () => {
        // 调用 SystemActionService.Shutdown()
    },
    onUpdateConfig: (config) => {
        // 更新 SettingsService 中的配置
    },
    logger);

// 创建状态报告器
var statusReporter = new StatusReporter(
    client,
    deviceId,
    () => {
        // 从 SettingsService 和 MonitorService 获取当前状态
        return new DeviceStatus
        {
            DeviceId = deviceId,
            IsOnline = true,
            IsLocked = monitorService.IsLocked,
            UsageSeconds = /* 计算使用时长 */,
            RemainingSeconds = /* 计算剩余时间 */,
            // ... 其他状态
        };
    },
    logger);
```

## API 文档

### WebSocket 连接

**URL**: `ws://server:5000?deviceId={deviceId}&token={token}`

**消息格式**:

```json
{
  "type": 0,  // 0=Heartbeat, 1=Status, 2=Command, 3=Config, 4=Response
  "deviceId": "PC-XXXXXXXX",
  "data": {}
}
```

### REST API

#### 获取所有设备
```
GET /api/devices
```

#### 获取指定设备
```
GET /api/devices/{deviceId}
```

#### 获取在线设备
```
GET /api/devices/online
```

#### 获取设备统计
```
GET /api/devices/stats
```

## 安全说明

1. **加密**: 所有 WebSocket 消息使用 AES-256-CBC 加密
2. **认证**: 使用 HMAC-SHA256 Token 验证设备身份
3. **传输**: 建议在生产环境使用 WSS (WebSocket over TLS)
4. **密钥管理**: 生产环境应使用安全的密钥存储和轮换策略

## 配置说明

### Cloud Server 配置 (`appsettings.json`)

```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:5000"
      }
    }
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information"
    }
  }
}
```

### Token 密钥

在 `ParentControl.Shared.Auth/Auth/TokenService.cs` 中修改：

```csharp
private const string SecretKey = "Your-Secret-Key-Here";
```

### 加密密钥

在 `ParentControl.Shared.Cryptography/Cryptography/MessageEncryptor.cs` 中修改：

```csharp
public static string GetSharedKey()
{
    // 从安全配置读取或使用密钥管理系统
    return "Your-Encryption-Key-Here";
}
```

## 测试

### 手动测试

1. 启动 Cloud Server
2. 在浏览器中打开 H5 界面
3. 观察连接状态（应显示"在线"）
4. 测试快速操作（锁屏、关机）
5. 修改配置并保存

### 自动化测试

```bash
# 运行所有测试
dotnet test

# 运行特定测试项目
dotnet test parentcontrol.Tests/parentcontrol.Tests.csproj
```

## 故障排除

### 连接失败

1. 检查 Cloud Server 是否正在运行
2. 检查防火墙设置
3. 检查 WebSocket URL 是否正确
4. 检查 Token 是否有效

### 消息未接收

1. 检查 WebSocket 连接状态
2. 检查消息格式是否正确
3. 查看服务器日志

### 配置未更新

1. 检查命令是否正确发送
2. 检查客户端命令处理器是否正确注册
3. 查看客户端日志

## 性能优化

1. **心跳间隔**: 默认 30 秒，可根据网络条件调整
2. **状态上报频率**: 默认 30 秒，可根据需求调整
3. **连接池**: Cloud Server 使用并发字典管理连接，支持高并发
4. **消息压缩**: 可考虑添加消息压缩以减少带宽使用

## 后续改进

1. [ ] 支持 WSS (WebSocket over TLS)
2. [ ] 实现消息重传机制
3. [ ] 添加离线消息队列
4. [ ] 实现设备分组管理
5. [ ] 添加使用统计报表
6. [ ] 实现移动 APP 版本

## 许可证

本功能随 ParentControl 主项目一同发布。
