# ParentControl - 家长控制系统

[![.NET](https://img.shields.io/badge/.NET-8.0%2F10-blue)](https://dotnet.microsoft.com/)
[![Vue](https://img.shields.io/badge/Vue-3-green)](https://vuejs.org/)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

一套完整的 Windows 家长控制解决方案，支持远程管理孩子的电脑使用时间。

## 功能特性

- **时间限制**：设置每日使用时长限制
- **时段控制**：限定可使用电脑的时间段
- **程序阻止**：阻止指定程序运行
- **远程控制**：通过手机 H5 页面远程锁屏、关机、修改配置
- **实时监控**：后台监控使用时间，超时自动锁定

## 系统架构

```
┌─────────────────┐     WebSocket      ┌──────────────────┐
│   H5 移动端     │ ◄────────────────► │   Cloud Server   │
│  (uni-app)      │                    │  (ASP.NET Core)  │
└─────────────────┘                    └────────┬─────────┘
                                                │
                                                │ WebSocket
                                                │
                                        ┌───────▼─────────┐
                                        │  ParentControl  │
                                        │   (WinForms)    │
                                        └─────────────────┘
```

## 项目结构

| 项目 | 说明 | 技术栈 |
|------|------|--------|
| `parentcontrol` | 主程序（系统托盘应用） | .NET 10, WinForms |
| `SysMonitorPct` | 后台监控服务 | .NET 10 |
| `ParentControl.Cloud.Server` | WebSocket 云端服务器 | ASP.NET Core 8 |
| `ParentControl.Client.Client` | 远程控制客户端库 | .NET 8 |
| `ParentControl.Shared.*` | 共享库（协议、加密、认证） | .NET 8 |
| `ParentControl.Web.UniApp` | H5 移动端管理界面 | uni-app, Vue 3 |
| `TokenGenerator` | 设备令牌生成工具 | .NET 8 |

## 快速开始

### 1. 启动 Cloud Server

```bash
cd ParentControl.Cloud.Server
dotnet run
```
服务器默认监听 `http://localhost:5505`

### 2. 启动主程序

```bash
cd parentcontrol
dotnet run
```

### 3. 启动 H5 移动端

```bash
cd ParentControl.Web.UniApp
pnpm install
pnpm dev:h5
```
访问 `http://localhost:8080`

## 使用说明

### 首次使用

1. 启动 `parentcontrol` 后，右键系统托盘图标设置密码（默认：123456）
2. 在 H5 页面选择设备，即可远程管理

### 远程控制

- **锁屏**：立即锁定电脑屏幕
- **关机**：远程关闭电脑
- **配置管理**：修改每日时长、监控间隔、超时动作等

### 托盘图标

鼠标悬停在托盘图标上可查看：
- 连接状态
- 剩余使用时间
- 当前配置规则（时段限制等）

## 配置说明

### 主程序配置

配置文件位置：`%AppData%/ParentControl/settings.json`

```json
{
  "MaxDailyMinutes": 120,
  "EnableDailyLimit": true,
  "EnableTimeSlotLimit": true,
  "AllowedTimeSlots": [
    { "StartTime": "08:00", "EndTime": "22:00" }
  ],
  "EnableAppBlocking": true,
  "BlockedApps": [
    { "Name": "游戏", "ProcessName": "game.exe" }
  ]
}
```

### 远程控制配置

`parentcontrol/appsettings.json`:

```json
{
  "RemoteControl": {
    "ServerUrl": "ws://localhost:5505",
    "DeviceId": "YOUR_DEVICE_ID",
    "Token": "YOUR_TOKEN",
    "AutoConnect": true
  }
}
```

## 构建发布

```bash
# 构建整个解决方案
dotnet build

# 发布主程序
dotnet publish parentcontrol/parentcontrol.csproj -c Release -r win-x64 --self-contained

# 发布 Cloud Server
dotnet publish ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj -c Release

# 构建 H5
pnpm --dir ParentControl.Web.UniApp build:h5
```

## 文档

- [CLAUDE.md](CLAUDE.md) - 开发指南
- [AGENTS.md](AGENTS.md) - 代码规范
- [QUICKSTART.md](QUICKSTART.md) - 快速开始详解
- [REMOTE_CONTROL_README.md](REMOTE_CONTROL_README.md) - 远程控制技术文档

## 技术栈

- **后端**: ASP.NET Core 8, WebSocket, .NET 10
- **前端**: uni-app, Vue 3, TypeScript, TailwindCSS
- **通信**: WebSocket + JSON 消息协议
- **安全**: AES-256-CBC 加密, HMAC-SHA256 Token 认证

## 许可证

MIT License

## 贡献

欢迎提交 Issue 和 Pull Request。
