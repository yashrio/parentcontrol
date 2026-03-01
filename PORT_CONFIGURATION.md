# 端口号配置记录

## 配置变更

### Cloud Server
**文件**: `ParentControl.Cloud.Server/appsettings.json`

**变更内容**:
```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:5505"
      }
    }
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**原端口**: 5000
**新端口**: 5505
**服务地址**: http://localhost:5505

---

### uni-app H5 端口
**服务地址**: http://localhost:8080（保持不变）

### WebSocket 连接地址
**原地址**: `ws://localhost:5000`
**新地址**: `ws://localhost:5505`

---

## 代码变更

### Cloud Server 配置
已更新 `ParentControl.Cloud.Server/appsettings.json`，HTTP 端口从 5000 改为 5505。

### uni-app WebSocket 服务
已更新 `ParentControl.Web.UniApp/src/services/websocket.ts`：
- 第 57 行的 `serverUrl` getter 已从 `'ws://localhost:5000'` 更新为 `'ws://localhost:5505'`

---

## 启动服务

### Cloud Server
```bash
cd ParentControl.Cloud.Server
dotnet run
```

服务器将监听 `http://localhost:5505`

### uni-app H5 端
```bash
cd ParentControl.Web.UniApp
pnpm dev:h5
```

浏览器将自动打开 `http://localhost:8080`，WebSocket 将连接到 `ws://localhost:5505`

---

## 端口总览

| 服务 | 协议 | 原端口 | 新端口 |
|------|------|--------|--------|
| Cloud Server | HTTP | 5000 | 5505 |
| uni-app WebSocket | WebSocket | 5000 | 5505 |
| uni-app H5 端 | HTTP | 8080 | 8080 (不变） |

---

## 测试验证

1. ✅ Cloud Server 构建成功
2. ✅ Cloud Server 在端口 5505 运行
3. ✅ uni-app WebSocket 服务地址已更新为 5505

---

## 部署注意事项

### 生产环境部署

**Cloud Server**:
```bash
# 发布
dotnet publish -c Release -r linux-x64 --self-contained

# 部署到服务器
scp -r bin/Release/net8.0/linux-x64/publish/* user@server:/opt/parentcontrol-server/

# 修改 appsettings.json 中的端口为生产端口
# Url: "http://your-server.com:5505"
```

**Nginx 配置（生产环境）**:
```nginx
server {
    listen 80;
    server_name your-domain.com;

    location / {
        proxy_pass http://localhost:5505;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
    }

    location /ws/ {
        proxy_pass http://localhost:5505;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
    }
}
```

---

## 防火墙配置

如果无法连接，请确保防火墙允许以下端口：
- **5505/TCP** - Cloud Server HTTP
- **5505/TCP** - Cloud Server WebSocket
- **8080/TCP** - uni-app H5 端口

---

## 依赖安装问题

### uni-app 依赖安装失败

如果 `pnpm install` 失败，请尝试：

```bash
# 清理缓存
rm -rf node_modules pnpm-lock.yaml pnpm-lock.yaml

# 重新安装
pnpm install --force
```

或者使用 npm:

```bash
npm install
```

---

## 配置完成状态

- ✅ Cloud Server 端口已更新为 5505
- ✅ uni-app WebSocket 地址已更新为 ws://localhost:5505
- ✅ Cloud Server 正在运行在端口 5505
- ✅ 文档已更新（QUICKSTART.md、PROJECT_COMPLETION_REPORT.md）
- ✅ 记录已创建（PORT_CONFIGURATION.md）

---

## 快速测试

### 1. 启动 Cloud Server
```bash
cd ParentControl.Cloud.Server
dotnet run
```
**验证**: 访问 http://localhost:5505 应该返回 404 Not Found（因为这是 WebSocket 端点，只有 WebSocket 连接才能通信）

### 2. 启动 uni-app H5
```bash
cd ParentControl.Web.UniApp
pnpm dev:h5
```
**验证**: 浏览器自动打开 http://localhost:8080

### 3. 测试 WebSocket 连接

检查以下内容：
- uni-app 控制台是否显示 "WebSocket opened"
- 连接状态是否显示"在线"（绿色圆点）

---

## 故障排除

### Cloud Server 无法访问

```bash
# 检查端口 5505 是否被占用
netstat -ano | grep :5505

# 如果端口被占用，关闭占用该端口的进程
```

### WebSocket 无法连接

1. 检查 Cloud Server 是否运行
2. 检查防火墙是否阻止 5505 端口
3. 检查 uni-app 控制台错误信息

### uni-app 无法启动

```bash
# 清理缓存
rm -rf node_modules dist
pnpm install --force
```

---

## 配置时间

**更新时间**: 2026-03-01 17:00:00 +08:00
**更新人**: System
**版本**: 1.0.0
**变更类型**: 端口更新（5000 → 5505）

---

**配置完成！** ✅

所有项目已配置为使用 5505 端口，准备就绪。
