# uni-app H5 端快速开始指南

## 一分钟快速启动

### 1. 安装依赖

```bash
cd ParentControl.Web.UniApp
pnpm install
```

### 2. 启动开发服务器

```bash
pnpm dev:h5
```

浏览器将自动打开 `http://localhost:8080`

### 3. 连接测试

确保 Cloud Server 正在运行：

```bash
cd ParentControl.Cloud.Server
dotnet run
```

H5 端将自动连接到 `ws://localhost:5000`

## 功能测试清单

### 连接测试

- [ ] 页面加载完成
- [ ] 连接状态显示"在线"
- [ ] 状态图标显示绿色圆点

### 设备状态测试

- [ ] 今日使用时间显示正确
- [ ] 剩余时间显示正确
- [ ] 刷新按钮可点击

### 快速操作测试

- [ ] 点击"立即锁屏"弹出确认对话框
- [ ] 点击"立即关机"弹出确认对话框
- [ ] 操作后显示成功/失败提示

### 配置管理测试

- [ ] 修改每日时长限制
- [ ] 切换启用/禁用开关
- [ ] 修改监控间隔
- [ ] 选择超时动作
- [ ] 点击"保存配置"显示成功提示

## 常见问题

### Q: 连接失败，显示"离线"

**A**: 检查以下几点：

1. Cloud Server 是否正在运行
2. 浏览器控制台是否有错误
3. 检查网络连接
4. 确认服务器地址正确（默认：ws://localhost:5000）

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

1. 确认已连接到服务器
2. 检查表单数据格式
3. 查看服务器日志
4. 检查网络请求

## 开发工具

### 推荐的 VSCode 插件

1. **Volar** - Vue 3 语言支持
2. **Tailwind CSS IntelliSense** - TailwindCSS 智能提示
3. **TypeScript Vue Plugin (Volar)** - TypeScript 支持
4. **uni-app Snippets** - uni-app 代码片段

### 浏览器 DevTools

1. **Vue DevTools** - Vue 调试
2. **WebSocket 检测** - 查看 WebSocket 连接
3. **网络面板** - 查看网络请求
4. **控制台** - 查看日志和错误

## 修改服务器地址

### 方法 1: 修改本地存储

```javascript
// 在浏览器控制台执行
uni.setStorageSync('serverUrl', 'ws://your-server.com:5000')
// 刷新页面
location.reload()
```

### 方法 2: 修改代码

编辑 `src/services/websocket.ts`:

```typescript
private get serverUrl(): string {
  return uni.getStorageSync('serverUrl') || 'ws://your-server.com:5000'
}
```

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

### Docker 部署（可选）

```dockerfile
FROM nginx:alpine
COPY dist/build/h5 /usr/share/nginx/html
EXPOSE 80
```

```bash
# 构建镜像
docker build -t parentcontrol-h5 .

# 运行容器
docker run -p 80:80 parentcontrol-h5
```

## 测试环境

### 本地测试环境

- **Cloud Server**: http://localhost:5000
- **H5 端**: http://localhost:8080
- **WebSocket**: ws://localhost:5000

### 生产环境

- **Cloud Server**: wss://your-domain.com
- **H5 端**: https://your-domain.com
- **WebSocket**: wss://your-domain.com

## 性能优化

### 已实现的优化

1. ✅ 组件按需加载
2. ✅ Pinia 状态缓存
3. ✅ WebSocket 连接复用
4. ✅ 本地存储减少网络请求

### 可选优化

1. 添加 CDN 加速
2. 启用 Gzip 压缩
3. 使用懒加载
4. 优化图片资源
5. 启用 Service Worker 缓存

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

## 安全建议

1. **生产环境必须使用 WSS** (WebSocket over TLS)
2. **定期更新 Token 密钥**
3. **添加 CORS 保护**
4. **实现频率限制**
5. **添加请求签名验证**

## 获取帮助

- 查看 `README_ParentControl.md` 获取详细文档
- 查看 `IMPLEMENTATION_SUMMARY.md` 查看实现总结
- 查看 Cloud Server 日志排查问题
- 查看浏览器控制台查看前端错误

## 下一步

1. 在不同设备上测试 H5 端
2. 测试 WebSocket 连接稳定性
3. 测试各种网络环境
4. 部署到生产环境
5. 收集用户反馈优化体验

---

祝使用愉快！
