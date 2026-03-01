# ParentControl H5 端 - uni-app 版本

基于 uni-app + Vue 3 + Vite + TailwindCSS 实现的家长控制远程管理 H5 端。

## 项目特性

- ⚡ **Vue 3 + Vite** - 快速开发体验
- 🎨 **TailwindCSS** - 原子化 CSS 框架
- 📱 **响应式设计** - 移动优先的 UI
- 🔌 **WebSocket 实时通信** - 设备状态实时更新
- 🔄 **自动重连** - 断线自动恢复连接
- 💾 **本地存储** - 配置自动保存

## 快速开始

### 安装依赖

```bash
# 使用 pnpm（推荐）
pnpm install

# 或使用 npm
npm install

# 或使用 yarn
yarn install
```

### 开发模式

```bash
# H5 开发
pnpm dev:h5

# 微信小程序开发
pnpm dev

# APP 开发
pnpm dev:app
```

H5 开发后，浏览器会自动打开 `http://localhost:8080`

### 生产构建

```bash
# H5 构建
pnpm build:h5

# 微信小程序构建
pnpm build

# APP 构建
pnpm build:app
```

## 项目结构

```
src/
├── components/          # 组件
│   ├── actions/       # 快速操作组件
│   │   └── QuickActions.vue
│   ├── config/        # 配置组件
│   │   └── ConfigForm.vue
│   └── device/        # 设备相关组件
│       ├── DeviceStatus.vue
│       └── ConnectionStatus.vue
├── composables/        # 组合式函数
│   └── useDeviceControl.ts
├── pages/              # 页面
│   └── index/
│       └── index.vue   # 主页
├── services/           # 服务
│   └── websocket.ts    # WebSocket 服务
├── stores/             # Pinia 状态管理
│   └── app.ts
├── types/              # TypeScript 类型定义
│   └── index.ts
├── App.vue             # 应用入口
├── main.ts             # 主入口文件
├── manifest.json        # 应用配置
└── pages.json          # 页面配置
```

## 核心功能

### 1. 设备状态显示
- 实时显示设备在线/离线状态
- 显示今日使用时间和剩余时间
- 显示设备锁定状态

### 2. 快速操作
- 立即锁屏
- 立即关机

### 3. 配置管理
- 每日时长限制设置
- 启用/禁用每日时长限制
- 监控间隔设置
- 超时动作选择（锁屏/关机）

### 4. WebSocket 通信
- 自动连接
- 自动重连（5秒延迟）
- 心跳保持（30秒间隔）
- 消息加密和认证

## 配置说明

### WebSocket 服务器地址

默认服务器地址：`ws://localhost:5000`

如需修改服务器地址，可在应用首次启动时通过本地存储设置：
```typescript
uni.setStorageSync('serverUrl', 'ws://your-server.com:5000')
```

### Token 认证

系统使用 HMAC-SHA256 Token 进行设备认证。Token 会自动生成并保存在本地存储中。

## 消息协议

### 消息类型

```typescript
enum MessageType {
  Heartbeat = 0,   // 心跳
  Status = 1,       // 状态
  Command = 2,      // 命令
  Config = 3,       // 配置
  Response = 4      // 响应
}
```

### 远程动作类型

```typescript
enum RemoteActionType {
  LockScreen = 0,    // 锁屏
  Shutdown = 1,      // 关机
  UpdateConfig = 2,   // 更新配置
  None = 3          // 无动作
}
```

## 部署

### H5 部署

```bash
# 构建
pnpm build:h5

# 构建产物在 dist/build/h5 目录
# 将 dist/build/h5 目录部署到 Web 服务器
```

### 部署到云服务器

1. 构建 H5 产物
2. 将 `dist/build/h5` 目录上传到服务器
3. 配置 Nginx/Apache 指向该目录
4. 配置 WebSocket 代理（如需要）

### Nginx 配置示例

```nginx
server {
    listen 80;
    server_name your-domain.com;

    root /var/www/parentcontrol-h5;
    index index.html;

    location / {
        try_files $uri $uri/ /index.html;
    }

    # WebSocket 代理（如需要）
    location /ws/ {
        proxy_pass http://localhost:5000;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
    }
}
```

## 浏览器兼容性

- Chrome >= 90
- Safari >= 14
- Firefox >= 88
- Edge >= 90

## 开发工具

- VSCode
- Vue DevTools
- TailwindCSS IntelliSense

## 故障排除

### WebSocket 连接失败

1. 检查 Cloud Server 是否运行
2. 检查服务器地址是否正确
3. 检查防火墙设置
4. 查看浏览器控制台错误信息

### 样式不生效

1. 检查 TailwindCSS 配置
2. 检查 PostCSS 配置
3. 清除浏览器缓存
4. 重新运行 `pnpm dev:h5`

### 构建失败

1. 清除 node_modules：`pnpm install --force`
2. 清除 dist 目录：`rm -rf dist`
3. 重新安装依赖：`pnpm install`

## 技术栈

- **框架**: Vue 3.4
- **构建工具**: Vite 5.2
- **UI 框架**: TailwindCSS 3.4
- **状态管理**: Pinia 2.2
- **开发语言**: TypeScript 5.9
- **HTTP/WebSocket**: uni-app API

## 相关文档

- [uni-app 官方文档](https://uniapp.dcloud.io/)
- [Vue 3 文档](https://cn.vuejs.org/)
- [TailwindCSS 文档](https://tailwindcss.com/)
- [Pinia 文档](https://pinia.vuejs.org/zh/)
- [Vite 文档](https://cn.vitejs.dev/)

## 许可证

随 ParentControl 主项目一同发布。
