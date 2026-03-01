# 解决方案项目清单

## 项目列表（共7个）

### 主应用项目
1. **parentcontrol** (.NET 10-windows)
   - 路径: `parentcontrol/parentcontrol.csproj`
   - 描述: Windows Forms 主应用程序
   - 目标框架: net10.0-windows

2. **SysMonitorPct** (.NET 10-windows)
   - 路径: `SysMonitorPct/SysMonitorPct.csproj`
   - 描述: 监控服务
   - 目标框架: net10.0-windows

### 远程控制项目
3. **ParentControl.Cloud.Server** (.NET 8)
   - 路径: `ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj`
   - 描述: 云端 WebSocket 服务器和 REST API
   - 目标框架: net8.0

4. **ParentControl.Client.Client** (.NET 8)
   - 路径: `ParentControl.Client.Client/ParentControl.Client.Client.csproj`
   - 描述: 客户端库（WebSocket 客户端、命令处理器、状态报告）
   - 目标框架: net8.0

5. **ParentControl.Web.UniApp** (uni-app) 🆕
   - 路径: `ParentControl.Web.UniApp/package.json`
   - 描述: H5 移动端界面（uni-app + Vue 3 + TailwindCSS）
   - 支持平台: H5、微信小程序、APP

### 共享模块项目
6. **ParentControl.Shared.Cryptography** (.NET 8)
   - 路径: `ParentControl.Shared.Cryptography/ParentControl.Shared.Cryptography.csproj`
   - 描述: AES-256-CBC 加密/解密
   - 目标框架: net8.0

7. **ParentControl.Shared.Protocol** (.NET 8)
   - 路径: `ParentControl.Shared.Protocol/ParentControl.Shared.Protocol.csproj`
   - 描述: 消息协议定义
   - 目标框架: net8.0

8. **ParentControl.Shared.Auth** (.NET 8)
   - 路径: `ParentControl.Shared.Auth/ParentControl.Shared.Auth.csproj`
   - 描述: HMAC-SHA256 Token 认证
   - 目标框架: net8.0

## 项目依赖关系

```
ParentControl.Cloud.Server
├── ParentControl.Shared.Cryptography
├── ParentControl.Shared.Protocol
└── ParentControl.Shared.Auth

ParentControl.Client.Client
├── ParentControl.Shared.Cryptography
├── ParentControl.Shared.Protocol
└── ParentControl.Shared.Auth

parentcontrol
├── ParentControl.Client.Client (可选集成)
├── ParentControl.Shared.Cryptography (可选)
├── ParentControl.Shared.Protocol (可选)
└── ParentControl.Shared.Auth (可选)

SysMonitorPct
└── (无外部依赖)

ParentControl.Web.UniApp
└── (无外部依赖，独立项目）
```

## 构建输出

```
✅ ParentControl.Shared.Cryptography → bin\Debug\net8.0\ParentControl.Shared.Cryptography.dll
✅ ParentControl.Shared.Protocol → bin\Debug\net8.0\ParentControl.Shared.Protocol.dll
✅ ParentControl.Shared.Auth → bin\Debug\net8.0\ParentControl.Shared.Auth.dll
✅ ParentControl.Client.Client → bin\Debug\net8.0\ParentControl.Client.Client.dll
✅ ParentControl.Cloud.Server → bin\Debug\net8.0\ParentControl.Cloud.Server.dll
✅ SysMonitorPct → bin\Debug\net10.0-windows\win-x64\SysMonitorPct.dll
✅ parentcontrol → bin\Debug\net10.0-windows\win-x64\parentcontrol.dll

构建结果: 成功 (0 警告, 0 错误)
```

## 解决方案配置文件

**文件路径**: `D:\sample\parentcontrol\parentcontrol.slnx`

```xml
<Solution>
  <Project Path="ParentControl.Client.Client/ParentControl.Client.Client.csproj" />
  <Project Path="ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj" />
  <Project Path="ParentControl.Shared.Cryptography/ParentControl.Shared.Cryptography.csproj" />
  <Project Path="ParentControl.Shared.Protocol/ParentControl.Shared.Protocol.csproj" />
  <Project Path="ParentControl.Shared.Auth/ParentControl.Shared.Auth.csproj" />
  <Project Path="parentcontrol/parentcontrol.csproj" />
  <Project Path="SysMonitorPct/SysMonitorPct.csproj" />
</Solution>
```

## 常用命令

### 构建所有项目
```bash
dotnet build
```

### 构建特定项目
```bash
dotnet build ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj
```

### 运行 Cloud Server
```bash
dotnet run --project ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj
```

### 运行主应用
```bash
dotnet run --project parentcontrol/parentcontrol.csproj
```

### 清理所有项目
```bash
dotnet clean
```

### 发布项目
```bash
# Cloud Server (Linux 自包含)
dotnet publish ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj -c Release -r linux-x64 --self-contained

# 主应用 (Windows 自包含)
dotnet publish parentcontrol/parentcontrol.csproj -c Release -r win-x64 --self-contained
```

## H5 端开发

### uni-app H5 开发
```bash
cd ParentControl.Web.UniApp
pnpm install
pnpm dev:h5
# 访问 http://localhost:8080
```

### 构建 H5 产物
```bash
cd ParentControl.Web.UniApp
pnpm build:h5
# 产物在 dist/build/h5 目录
```

## Visual Studio 使用

1. 在 Visual Studio 中打开 `parentcontrol.slnx`
2. 解决方案资源管理器将显示所有7个项目
3. 可以右键单个项目进行构建、运行或调试
4. 可以设置启动项目（默认：parentcontrol）

## 注意事项

- **共享模块**（Cryptography, Protocol, Auth）不包含 Main 方法，不能直接运行
- **ParentControl.Web.UniApp** 是 uni-app 项目，需单独开发
  - 使用 pnpm 管理依赖
  - 使用 `pnpm dev:h5` 进行开发
  - 使用 `pnpm build:h5` 进行构建
- **parentcontrol** 和 **SysMonitorPct** 是 Windows 应用程序，只能在 Windows 平台运行
- **Cloud Server** 可在 Windows、Linux 或 macOS 上运行

## H5 端说明

### ParentControl.Web.UniApp（推荐）

**特点**：
- 基于 uni-app 框架
- Vue 3 + Vite + TailwindCSS
- TypeScript 类型安全
- Pinia 状态管理
- 组件化架构
- 跨平台支持（H5、小程序、APP）

**开发命令**：
```bash
cd ParentControl.Web.UniApp
pnpm install
pnpm dev:h5        # H5 开发
pnpm build:h5     # H5 构建
```

**部署**：
- 将 `dist/build/h5` 目录部署到 Web 服务器
- 支持多种部署方式（Nginx、Apache、CDN 等）

## 文档说明

- **技术文档**: `REMOTE_CONTROL_README.md`
- **快速开始**: `QUICKSTART.md`
- **H5 端说明**: `ParentControl.Web.UniApp/README_ParentControl.md`
- **快速指南**: `ParentControl.Web.UniApp/QUICKSTART.md`
- **实现总结**: `ParentControl.Web.UniApp/IMPLEMENTATION_SUMMARY.md`
- **完整报告**: `PROJECT_COMPLETION_REPORT.md`
- **集成示例**: `RemoteControlIntegration.cs`

## 总结

解决方案现在包含7个项目：
- 2个主应用（.NET 10）
- 2个远程控制后端/客户端（.NET 8）
- 1个跨平台 H5 端（uni-app）
- 3个共享模块（.NET 8）

所有项目均已正确配置依赖关系并成功构建。
