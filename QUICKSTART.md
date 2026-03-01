# 快速开始指南

## 一分钟快速启动

### 1. 启动 Cloud Server

```bash
# 进入 Cloud Server 目录
cd ParentControl.Cloud.Server

# 运行服务器
dotnet run
```

服务器将启动并监听 **http://localhost:5505** 🚀

### 2. 启动 uni-app H5 端

```bash
# 进入 uni-app 项目目录
cd ParentControl.Web.UniApp

# 安装依赖（首次运行）
pnpm install

# 启动开发服务器
pnpm dev:h5
```

浏览器将自动打开 **http://localhost:8080**

---

## 功能测试清单

### 连接测试
- [ ] 页面加载完成
- [ ] 连接状态显示"在线"
- [ ] 状态图标显示绿色圆点（🟢）

### 设备状态测试
- [ ] 今日使用时间显示正确
- [ ] 剩余时间显示正确
- [ ] 刷新按钮可点击
- [ ] 状态实时更新（每30秒）

### 快速操作测试
- [ ] 点击"立即锁屏"弹出确认对话框
- [ ] 点击"立即关机"弹出确认对话框（红色警告）
- [ ] 操作后显示成功/失败提示

### 配置管理测试
- [ ] 修改"每日时长限制"（数字输入框）
- [ ] 切换"启用每日时长限制"开关
- [ ] 修改"监控间隔"（数字输入框，单位：秒）
- [ ] 选择"超时动作"（锁定屏幕/关闭电脑）
- [ ] 点击"保存配置"显示成功提示

---

## 常见问题

### Q: 连接失败，显示"离线"

**A**: 检查以下几点：
1. Cloud Server 是否正在运行（**http://localhost:5505** 应该可访问）
2. 浏览器控制台是否有错误信息
3. 检查网络连接
4. 确认服务器地址正确（默认：**ws://localhost:5505**）

### Q: 样式显示不正常

**A**:
1. 清除浏览器缓存
2. 确认 TailwindCSS 配置正确
3. 检查 PostCSS 配置
4. 重新运行 `pnpm dev:h5`

### Q: 无法发送命令

**A**:
1. 确认已连接到服务器
2. 检查 Token 是否生成
3. 查看浏览器控制台错误信息
4. 确认 Cloud Server 接收消息

### Q: 配置保存失败

**A**:
1. 确认已连接到服务器（ws://localhost:5505）
2. 检查表单数据格式
3. 查看服务器日志
4. 检查网络请求状态

---

## 修改服务器地址

### 方法 1: 修改本地存储（推荐）

```javascript
// 在浏览器控制台执行
uni.setStorageSync('serverUrl', 'ws://your-server.com:5505')
// 刷新页面
location.reload()
```

### 方法 2: 修改代码

编辑 `src/services/websocket.ts`:

```typescript
private get serverUrl(): string {
  return uni.getStorageSync('serverUrl') || 'ws://your-server.com:5505'
}
```

---

## 部署

### H5 静态部署

```bash
# 构建
pnpm build:h5

# 部署 dist/build/h5 目录到 Web 服务器
# 例如：
# - Nginx: /var/www/parentcontrol-h5
# - Apache: /var/www/html/parentcontrol-h5
# - 阿里云 OSS: parentcontrol-h5/
```

### 云服务器部署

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
        proxy_pass http://localhost:5505;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
    }
}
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
        proxy_pass http://localhost:5505;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
    }
}
```

---

## 浏览器兼容性

- ✅ Chrome >= 90
- ✅ Safari >= 14
- ✅ Firefox >= 88
- ✅ Edge >= 90
- ✅ 微信内置浏览器

---

## 开发工具

### 推荐的 VSCode 插件

1. **Volar** - Vue 3 语言支持
2. **Tailwind CSS IntelliSense** - TailwindCSS 智能提示
3. **TypeScript Vue Plugin (Volar)** - TypeScript 支持
4. **uni-app Snippets** - uni-app 代码片段

### 浏览器 DevTools

1. **Vue DevTools** - Vue 调试
2. **Network 面板** - 查看 WebSocket 连接和请求
3. **Console** - 查看日志和错误

---

## 监控和日志

### 前端日志

查看浏览器控制台：
```javascript
// WebSocket 连接日志
// 消息接收日志
// 错误日志
```

### 后端日志

查看 Cloud Server 控制台：
```bash
# 设备连接日志
# 消息处理日志
# 错误日志
```

---

## 安全建议

1. **生产环境必须使用 WSS** (WebSocket over TLS)
2. **定期更新 Token 密钥**
3. **添加 CORS 保护**
4. **实现频率限制**
5. **记录操作日志用于审计**

---

## 获取帮助

- 查看 `README_ParentControl.md` 获取详细文档
- 查看 `ParentControl.Web.UniApp/QUICKSTART.md` 查看快速开始指南
- 查看 `ParentControl.Web.UniApp/IMPLEMENTATION_SUMMARY.md` 查看实现总结
- 查看 Cloud Server 日志排查问题
- 查看浏览器控制台查看前端错误

---

## 下一步

1. 在不同设备上测试 H5 端
2. 测试 WebSocket 连接稳定性
3. 测试各种网络环境（WiFi、4G、5G）
4. 部署到生产环境
5. 收集用户反馈优化体验

---

## 🎉 注意端口变更

⚠️ **重要**: 默认端口已从 5000 更新为 **5505**！

- **Cloud Server**: **http://localhost:5505**（HTTP）
- **WebSocket**: **ws://localhost:5505**（WebSocket）
- **H5 端**: **http://localhost:8080**（不变）

---

祝使用愉快！🎉
