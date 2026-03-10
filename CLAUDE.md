# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

ParentControl is a Windows desktop parental control application with remote management capabilities. It allows parents to monitor and control children's computer usage, including time limits, app blocking, and remote lock/shutdown via an H5 mobile interface.

## Architecture

The solution consists of 8 projects organized in a client-server architecture:

### Main Applications (Windows-only)
- **parentcontrol** - Windows Forms tray application (.NET 10), the main parental control client
- **SysMonitorPct** - Background monitoring service (.NET 10), runs without UI to track usage

### Remote Control Infrastructure (.NET 8)
- **ParentControl.Cloud.Server** - ASP.NET Core WebSocket server that bridges PC clients and mobile UI
- **ParentControl.Client.Client** - WebSocket client library used by the main application
- **ParentControl.Shared.Protocol** - Message types (Heartbeat, Status, Command, Config, Response)
- **ParentControl.Shared.Cryptography** - AES-256-CBC encryption for messages
- **ParentControl.Shared.Auth** - HMAC-SHA256 token generation/validation

### Tools
- **TokenGenerator** - Command-line tool to generate device authentication tokens
- **ParentControl.Update.Tool** - Command-line tool to generate version.json for auto-updates

### Mobile/Web UI
- **ParentControl.Web.UniApp** - uni-app project (Vue 3 + TailwindCSS) providing H5 mobile interface

### Data Flow
```
H5 Mobile (uni-app) → Cloud Server (WebSocket) → ParentControl PC (Windows Forms)
```

## Common Commands

### .NET Projects
```bash
# Build entire solution
dotnet build

# Build specific project
dotnet build parentcontrol/parentcontrol.csproj
dotnet build ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj

# Run Cloud Server (listens on http://localhost:5505)
cd ParentControl.Cloud.Server
dotnet run

# Run main Windows app
dotnet run --project parentcontrol/parentcontrol.csproj

# Run monitoring service
dotnet run --project SysMonitorPct/SysMonitorPct.csproj

# Publish for distribution (Windows)
dotnet publish parentcontrol/parentcontrol.csproj -c Release -r win-x64 --self-contained

# Generate device token
dotnet run --project TokenGenerator/TokenGenerator.csproj

# Generate version.json for auto-update
dotnet run --project ParentControl.Update.Tool/ParentControl.Update.Tool.csproj -- -v 1.0.2 -f parentcontrol/bin/Release/net10.0-windows/win-x64/parentcontrol.exe -c "修复Bug，优化性能"
```

### H5 Mobile UI (uni-app)
```bash
cd ParentControl.Web.UniApp

# Install dependencies
pnpm install

# Start H5 development server (http://localhost:8080)
pnpm dev:h5

# Build for production
pnpm build:h5

# Lint code
pnpm lint
```

## Configuration

### Cloud Server Port
Default port is **5505** (changed from 5000). Configured in:
- `ParentControl.Cloud.Server/appsettings.json` - Kestrel endpoint
- `ParentControl.Web.UniApp/src/services/websocket.ts` - WebSocket URL (line 55)
- `parentcontrol/appsettings.json` - RemoteControl.ServerUrl

### Main App Settings
`parentcontrol/appsettings.json`:
```json
{
  "RemoteControl": {
    "ServerUrl": "ws://localhost:5505",
    "DeviceId": "MACHINE_NAME",
    "Token": "GENERATED_TOKEN",
    "AutoConnect": true
  }
}
```

Generate tokens using: `dotnet run --project TokenGenerator/TokenGenerator.csproj`

## Key Architectural Patterns

### Message Protocol (ParentControl.Shared.Protocol)
All WebSocket communication uses strongly-typed messages:
- `HeartbeatMessage` - Keep connections alive
- `StatusMessage` - PC reports usage stats, remaining time, blocked apps count
- `CommandMessage` - Mobile sends actions (LockScreen, Shutdown, UpdateConfig)
- `ConfigMessage` - Configuration updates
- `ResponseMessage` - Acknowledgment of commands

### Device Status Reporting
ParentControl PC (via StatusReporter) sends status every 30 seconds:
- UsageSeconds - Total time used today
- RemainingSeconds - Time left before limit
- IsLocked - Whether screen is currently locked
- BlockCount - Number of app blocks triggered
- Config summary (MaxDailyMinutes, EnableDailyLimit, etc.)

### Token Authentication
- Tokens are HMAC-SHA256 signatures of deviceId using a shared secret
- Both PC client and Cloud Server validate tokens
- DeviceId defaults to `Environment.MachineName`

### WebSocket Reconnection
Both client and server implement auto-reconnection:
- Client: 5-second delay before reconnect attempt
- Server: ConnectionManager tracks active connections by deviceId

## Project Dependencies

```
ParentControl.Cloud.Server
├── ParentControl.Shared.Cryptography
├── ParentControl.Shared.Protocol
└── ParentControl.Shared.Auth

ParentControl.Client.Client
├── ParentControl.Shared.Cryptography
├── ParentControl.Shared.Protocol
└── ParentControl.Shared.Auth

parentcontrol (main app)
└── ParentControl.Client.Client
```

## Important File Locations

- Main app entry: `parentcontrol/Program.cs`
- System tray UI: `parentcontrol/MainForm.cs`
- Monitoring logic: `parentcontrol/Services/MonitorService.cs`
- Remote control integration: `parentcontrol/Services/RemoteControlService.cs`
- Cloud Server middleware: `ParentControl.Cloud.Server/Middleware/WebSocketMiddleware.cs`
- Device management: `ParentControl.Cloud.Server/Services/DeviceManager.cs`
- Protocol definitions: `ParentControl.Shared.Protocol/Protocol/DeviceStatus.cs`
- H5 main page: `ParentControl.Web.UniApp/src/pages/index/index.vue`
- H5 WebSocket service: `ParentControl.Web.UniApp/src/services/websocket.ts`

## Development Workflow

1. Start Cloud Server: `cd ParentControl.Cloud.Server && dotnet run`
2. Start H5 dev server: `cd ParentControl.Web.UniApp && pnpm dev:h5`
3. Run main app: `dotnet run --project parentcontrol/parentcontrol.csproj` (Windows only)

The H5 interface will connect to ws://localhost:5505 and display the PC's status when the main app is running.

## Code Style (from AGENTS.md)

- PascalCase for classes, methods, properties
- _camelCase for private fields
- Allman brace style (braces on new lines)
- 4-space indentation
- Nullable reference types enabled - use `?` for nullable types
- Windows Forms UI updates must use `Invoke` for cross-thread access

## Notes

- parentcontrol and SysMonitorPct are Windows-only (WinForms)
- Cloud Server can run on Windows, Linux, or macOS
- H5 UI works on any modern browser (Chrome, Safari, Firefox, Edge, WeChat)
- SysMonitorPct runs as a background process (WinExe output type)
- Mutex prevents multiple instances: `Global\ParentControlApp`
