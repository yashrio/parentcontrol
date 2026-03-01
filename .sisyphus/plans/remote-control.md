# 远程控制功能实施计划

## TL;DR

> **Quick Summary**: 添加云端 WebSocket 服务 + H5 移动端界面，实现远程查看状态、修改配置、锁屏/关机
> 
> **Deliverables**:
> - ParentControl.Client (WebSocket 客户端集成)
> - ParentControl.Cloud (云端 WebSocket 服务)
> - ParentControl.Web (H5 移动端界面)
> - 消息加密模块
> 
> **Estimated Effort**: Medium
> **Parallel Execution**: YES - 3 waves (client, cloud, web can start in parallel)
> **Critical Path**: Cloud Service → Client Integration → Web UI

---

## Context

### Original Request
增加远程控制功能，可以在手机端（H5或安卓APP）实现：
1. 远程查看家长控制端的状态
2. 远程修改配置
3. 远程锁屏
4. 远程关机

### User Requirements
- **安全需求**: WebSocket + 消息加密
- **网络范围**: 云端服务（有现成服务器）
- **优先级**: 全部功能（查看状态 + 修改配置 + 锁屏/关机）
- **操作审计**: 不需要
- **开发周期**: 快速实现（2-3周）

### Current Project Structure
- **ParentControl.Client**: Windows Forms 主程序（.NET 10）
  - Services: SettingsService, MonitorService, SystemActionService
  - Forms: MainForm, SettingsForm, TimeLimitActionForm, etc.
  - Models: AppSettings, DailyUsageRecord, BlockedApp, TimeSlot

---

## Work Objectives

### Core Objective
实现完整的远程控制功能，支持 H5 手机端远程管理 Windows 家长控制程序。

### Concrete Deliverables
1. **ParentControl.Client.Client** - WebSocket 客户端模块
   - 与云端服务建立连接
   - 处理远程指令并执行
   - 实时上报状态变化

2. **ParentControl.Cloud.Server** - 云端 WebSocket 服务
   - ASP.NET Core 8 WebSocket 服务器
   - 设备管理和消息转发
   - 简单 Token 认证

3. **ParentControl.Web** - H5 移动端界面
   - 响应式移动端 UI
   - WebSocket 客户端连接
   - 状态查看和配置修改界面

4. **MessageEncryption** - AES 消息加密模块
   - 客户端和云端消息加密/解密
   - 共享密钥管理

### Definition of Done
- [ ] 云端服务可部署并稳定运行
- [ ] 客户端可连接云端并接收指令
- [ ] H5 界面可访问并完成所有操作
- [ ] 消息加密正常工作
- [ ] 测试通过：远程锁屏/关机、配置修改、状态查看

---

## Technical Architecture

### System Overview
```
[H5 Mobile] --WebSocket--> [Cloud Server] --WebSocket--> [ParentControl PC]
                                                    |
                                                    [SettingsService]
                                                    [MonitorService]
                                                    [SystemActionService]
```

### Technology Stack
- **Cloud Server**: ASP.NET Core 8 + SignalR/WebSocket
- **Message Protocol**: JSON over WebSocket
- **Encryption**: AES-256-CBC
- **Web UI**: 原生 JavaScript + HTML5 + CSS3
- **Authentication**: Simple Token-based

### Message Types
```csharp
// Client -> Cloud: 心跳
{ "type": "heartbeat", "deviceId": "xxx" }

// Client -> Cloud: 状态上报
{ "type": "status", "deviceId": "xxx", "data": { ... } }

// Cloud -> Client: 远程指令
{ "type": "command", "action": "lockScreen|shutdown|updateConfig" }

// Cloud -> Client: 配置更新
{ "type": "config", "data": { ... } }
```

---

## Work Objectives

### Core Objective
实现完整的远程控制功能，支持 H5 手机端远程管理 Windows 家长控制程序。

### Concrete Deliverables
1. **ParentControl.Client.Client** - WebSocket 客户端模块
   - 与云端服务建立连接
   - 处理远程指令并执行
   - 实时上报状态变化

2. **ParentControl.Cloud.Server** - 云端 WebSocket 服务
   - ASP.NET Core 8 WebSocket 服务器
   - 设备管理和消息转发
   - 简单 Token 认证

3. **ParentControl.Web** - H5 移动端界面
   - 响应式移动端 UI
   - WebSocket 客户端连接
   - 状态查看和配置修改界面

4. **MessageEncryption** - AES 消息加密模块
   - 客户端和云端消息加密/解密
   - 共享密钥管理

### Definition of Done
- [ ] 云端服务可部署并稳定运行
- [ ] 客户端可连接云端并接收指令
- [ ] H5 界面可访问并完成所有操作
- [ ] 消息加密正常工作
- [ ] 测试通过：远程锁屏/关机、配置修改、状态查看

---

## Verification Strategy

> **ZERO HUMAN INTERVENTION** — ALL verification is agent-executed. No exceptions.

### Test Decision
- **Infrastructure exists**: NO
- **Automated tests**: Tests-after
- **Framework**: xUnit

### QA Policy
Every task MUST include agent-executed QA scenarios.

- **Cloud Service**: Bash (curl) - WebSocket 连接、消息发送、响应验证
- **Client Module**: Bash (curl) - 模拟云端发送指令到本地客户端
- **Web UI**: Playwright (dev-browser) - 浏览器打开 H5 页面，交互验证

---

## Execution Strategy

### Parallel Execution Waves

```
Wave 1 (Start Immediately - shared foundation):
├── Task 1: 创建解决方案结构 [quick]
├── Task 2: 消息加密模块 (Client + Cloud 共享) [quick]
├── Task 3: 消息协议定义 (Client + Cloud + Web 共享) [quick]
└── Task 4: Token 认证模块 [quick]

Wave 2 (After Wave 1 - parallel development):
├── Task 5: Cloud Server - WebSocket 服务器核心 [unspecified-high]
├── Task 6: Cloud Server - 设备管理器 [unspecified-high]
├── Task 7: Client - WebSocket 客户端核心 [quick]
├── Task 8: Client - 指令处理器 [unspecified-high]
└── Task 9: Client - 状态上报器 [quick]

Wave 3 (After Wave 2 - web UI + integration):
├── Task 10: Web UI - 基础结构和 WebSocket 客户端 [visual-engineering]
├── Task 11: Web UI - 状态查看页面 [visual-engineering]
├── Task 12: Web UI - 配置修改页面 [visual-engineering]
├── Task 13: Web UI - 远程控制页面 (锁屏/关机) [visual-engineering]
└── Task 14: Client - 集成到主程序 [quick]

Wave 4 (After Wave 3 - testing & deployment):
├── Task 15: 集成测试和联调 [deep]
├── Task 16: 部署文档和配置示例 [unspecified-low]
└── Task 17: README 文档编写 [unspecified-low]

Critical Path: Task 2 → Task 5 → Task 7 → Task 10 → Task 14 → Task 15
Parallel Speedup: ~60% faster than sequential
Max Concurrent: 4 (Waves 1, 2, 3)
```

---

## TODOs

- [ ] 1. 创建解决方案结构

  **What to do**:
  - 创建三个新项目：
    - ParentControl.Cloud.Server (ASP.NET Core 8 Web API)
    - ParentControl.Client.Client (类库，集成到现有项目)
    - ParentControl.Web (静态 Web 项目)
  - 添加项目引用关系

  **Must NOT do**:
  - 不要修改现有 ParentControl 项目的核心功能
  - 不要添加复杂的分布式架构

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: 项目结构创建是标准操作
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 1
  - **Blocked By**: None

  **Acceptance Criteria**:
  - [ ] 解决方案文件结构创建完成
  - [ ] 项目引用关系正确
  - [ ] dotnet build 成功

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 验证项目结构
    Tool: Bash (dotnet build)
    Preconditions: 在解决方案根目录执行
    Steps:
      1. dotnet build ParentControl.slnx
      2. 验证所有项目编译成功
    Expected Result: 编译成功，0 错误
    Failure Indicators: 编译错误、缺少引用
    Evidence: .sisyphus/evidence/task-01-build.log

  Scenario: 验证项目引用
    Tool: Bash (cat)
    Preconditions: 项目已构建
    Steps:
      1. cat ParentControl.Cloud.Server/ParentControl.Cloud.Server.csproj
      2. cat ParentControl.Client.Client/ParentControl.Client.Client.csproj
    Expected Result: 引用配置正确
    Failure Indicators: 缺少必要的项目引用
    Evidence: .sisyphus/evidence/task-01-references.log
  ```

- [ ] 2. 消息加密模块 (Client + Cloud 共享)

  **What to do**:
  - 创建 `ParentControl.Shared.Cryptography` 项目
  - 实现 `MessageEncryptor` 类：
    - `Encrypt(string message, string key)`: AES 加密
    - `Decrypt(string encrypted, string key)`: AES 解密
    - 使用 AES-256-CBC，随机 IV
  - 提供 `KeyManager` 类管理共享密钥

  **Must NOT do**:
  - 不要实现复杂的密钥交换协议
  - 不要使用不安全的加密算法

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: 加密模块是独立功能，边界清晰
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 1
  - **Blocked By**: None

  **Acceptance Criteria**:
  - [ ] 加密/解密功能正常
  - [ ] 使用 AES-256-CBC
  - [ ] 随机 IV 每次不同
  - [ ] 单元测试通过

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 加密解密测试
    Tool: Bash (dotnet test)
    Preconditions: 加密模块已构建
    Steps:
      1. dotnet test ParentControl.Shared.Cryptography.Tests
      2. 验证所有测试通过
    Expected Result: 所有测试通过
    Failure Indicators: 测试失败
    Evidence: .sisyphus/evidence/task-02-test.log

  Scenario: 加密功能验证
    Tool: Bash (dotnet run)
    Preconditions: 加密模块已构建
    Steps:
      1. 创建测试程序验证加密解密
      2. 测试加密后解密结果与原文一致
    Expected Result: 加密解密正确
    Failure Indicators: 解密失败、结果不一致
    Evidence: .sisyphus/evidence/task-02-encrypt.log
  ```

- [ ] 3. 消息协议定义 (Client + Cloud + Web 共享)

  **What to do**:
  - 创建 `ParentControl.Shared.Protocol` 项目
  - 定义消息类型和数据结构：
    - `MessageType` 枚举
    - `Message` 基类
    - `HeartbeatMessage`, `StatusMessage`, `CommandMessage`, `ConfigMessage` 等
  - 实现序列化/反序列化
  - 实现消息工厂模式

  **Must NOT do**:
  - 不要使用复杂的序列化框架
  - 使用 System.Text.Json 即可

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: 协议定义是基础架构，独立清晰
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 1
  - **Blocked By**: None

  **Acceptance Criteria**:
  - [ ] 所有消息类型定义完成
  - [ ] 序列化/反序列化正常
  - [ ] 支持 JSON 格式
  - [ ] 支持加密后的 Base64 编码

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 消息序列化测试
    Tool: Bash (dotnet test)
    Preconditions: 协议模块已构建
    Steps:
      1. dotnet test ParentControl.Shared.Protocol.Tests
      2. 验证所有消息类型可以序列化和反序列化
    Expected Result: 测试通过
    Failure Indicators: 序列化失败
    Evidence: .sisyphus/evidence/task-03-serialize.log
  ```

- [ ] 4. Token 认证模块

  **What to do**:
  - 创建 `ParentControl.Shared.Auth` 项目
  - 实现 `TokenService` 类：
    - `GenerateToken(string deviceId)`: 生成访问令牌
    - `ValidateToken(string token)`: 验证令牌有效性
    - 使用 HMAC-SHA256 签名
  - 实现设备 ID 生成

  **Must NOT do**:
  - 不要使用 JWT 等复杂框架
  - 简单的 Token 验证即可

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: Token 认证是标准功能
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 1
  - **Blocked By**: None

  **Acceptance Criteria**:
  - [ ] Token 生成和验证正常
  - [ ] HMAC-SHA256 签名
  - [ ] Token 有过期时间
  - [ ] 设备 ID 唯一

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: Token 生成和验证
    Tool: Bash (dotnet test)
    Preconditions: 认证模块已构建
    Steps:
      1. dotnet test ParentControl.Shared.Auth.Tests
      2. 生成 Token 并验证
    Expected Result: 测试通过
    Failure Indicators: Token 验证失败
    Evidence: .sisyphus/evidence/task-04-token.log
  ```

- [ ] 5. Cloud Server - WebSocket 服务器核心

  **What to do**:
  - 创建 ASP.NET Core 8 Web API 项目
  - 实现 WebSocket 中间件/处理器
  - 实现连接管理：
    - `ConnectionManager` 类：管理所有客户端连接
    - 支持心跳检测
    - 自动断开超时连接
  - 实现消息分发：
    - 将客户端消息转发到对应的设备
    - 将云端指令发送到客户端

  **Must NOT do**:
  - 不要使用 SignalR，使用原生 WebSocket
  - 不要实现复杂的负载均衡

  **Recommended Agent Profile**:
  - **Category**: `unspecified-high`
    - Reason: WebSocket 服务器需要处理并发和状态管理
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 2
  - **Blocked By**: Task 2, 3, 4

  **Acceptance Criteria**:
  - [ ] WebSocket 服务可启动
  - [ ] 支持多客户端连接
  - [ ] 支持心跳检测
  - [ ] 支持消息转发

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: WebSocket 服务启动测试
    Tool: Bash (dotnet run)
    Preconditions: Cloud Server 项目已构建
    Steps:
      1. cd ParentControl.Cloud.Server
      2. dotnet run
      3. 等待服务启动
    Expected Result: 服务成功启动，监听指定端口
    Failure Indicators: 启动失败、端口占用
    Evidence: .sisyphus/evidence/task-05-start.log

  Scenario: WebSocket 连接测试
    Tool: Bash (wscat 或 curl)
    Preconditions: Cloud Server 运行中
    Steps:
      1. 使用 wscat 连接到 WebSocket 服务
      2. 发送测试消息
      3. 接收响应
    Expected Result: 连接成功，消息收发正常
    Failure Indicators: 连接失败、消息丢失
    Evidence: .sisyphus/evidence/task-05-connect.log
  ```

- [ ] 6. Cloud Server - 设备管理器

  **What to do**:
  - 实现 `DeviceManager` 类：
    - `RegisterDevice(string deviceId, string token)`: 注册设备
    - `GetDevice(string deviceId)`: 获取设备信息
    - `UpdateDeviceStatus(string deviceId, DeviceStatus status)`: 更新设备状态
    - `GetAllDevices()`: 获取所有设备列表
  - 实现设备状态存储（内存即可，或简单文件存储）
  - 实现消息路由：将指令发送到指定设备

  **Must NOT do**:
  - 不要使用数据库，内存存储即可
  - 不需要持久化连接状态

  **Recommended Agent Profile**:
  - **Category**: `unspecified-high`
    - Reason: 设备管理需要状态维护
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 2
  - **Blocked By**: Task 2, 3, 4

  **Acceptance Criteria**:
  - [ ] 设备注册和查询正常
  - [ ] 状态更新正常
  - [ ] 消息路由正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 设备注册和查询
    Tool: Bash (curl 或 WebSocket 客户端)
    Preconditions: Cloud Server 运行中
    Steps:
      1. 连接 WebSocket 服务
      2. 发送设备注册消息
      3. 查询设备列表
    Expected Result: 设备注册成功，列表正确
    Failure Indicators: 注册失败、列表为空
    Evidence: .sisyphus/evidence/task-06-device.log
  ```

- [ ] 7. Client - WebSocket 客户端核心

  **What to do**:
  - 在 ParentControl 项目中添加 `RemoteControlClient` 类
  - 实现 WebSocket 连接：
    - 连接到云端服务器
    - 自动重连机制
    - 心跳发送
  - 实现消息接收和分发

  **Must NOT do**:
  - 不要使用 SignalR 客户端
  - 使用原生 WebSocket .NET Client

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: WebSocket 客户端是标准功能
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 2
  - **Blocked By**: Task 2, 3, 4

  **Acceptance Criteria**:
  - [ ] 可连接到云端服务
  - [ ] 自动重连正常
  - [ ] 心跳发送正常
  - [ ] 消息接收正常

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 客户端连接测试
    Tool: Bash (日志分析)
    Preconditions: Client 和 Cloud Server 运行中
    Steps:
      1. 启动 ParentControl 程序
      2. 查看客户端日志
      3. 验证连接成功
    Expected Result: 连接成功，心跳正常
    Failure Indicators: 连接失败、无心跳
    Evidence: .sisyphus/evidence/task-07-client-connect.log
  ```

- [ ] 8. Client - 指令处理器

  **What to do**:
  - 实现 `CommandHandler` 类：
    - `HandleCommand(Message command)`: 处理远程指令
    - `LockScreen()`: 调用 SystemActionService.LockScreen()
    - `Shutdown()`: 调用 SystemActionService.Shutdown()
    - `UpdateConfig(AppSettings config)`: 调用 SettingsService 更新配置
  - 实现指令结果反馈

  **Must NOT do**:
  - 不要直接执行危险操作，需要验证

  **Recommended Agent Profile**:
  - **Category**: `unspecified-high`
    - Reason: 指令处理需要调用多个服务，需要 careful
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 2
  - **Blocked By**: Task 7

  **Acceptance Criteria**:
  - [ ] 锁屏指令正常执行
  - [ ] 关机指令正常执行
  - [ ] 配置更新正常
  - [ ] 结果反馈正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 指令执行测试
    Tool: Bash (WebSocket 客户端模拟)
    Preconditions: Client 和 Cloud Server 运行中
    Steps:
      1. 模拟云端发送锁屏指令
      2. 验证客户端执行锁屏
    Expected Result: 锁屏指令执行成功
    Failure Indicators: 指令未执行、执行失败
    Evidence: .sisyphus/evidence/task-08-command.log
  ```

- [ ] 9. Client - 状态上报器

  **What to do**:
  - 实现 `StatusReporter` 类：
    - `ReportStatus()`: 上报设备状态到云端
    - 监听 `MonitorService` 事件
    - 状态变化时自动上报
  - 状态包括：
    - 运行状态（是否锁定）
    - 使用时长
    - 剩余时间
    - 当前配置

  **Must NOT do**:
  - 不要频繁上报，使用节流
  - 不要上报敏感信息

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: 状态上报是标准功能
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 2
  - **Blocked By**: Task 7

  **Acceptance Criteria**:
  - [ ] 状态上报正常
  - [ ] 监听事件正常
  - [ ] 状态变化时自动上报

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 状态上报测试
    Tool: Bash (日志分析)
    Preconditions: Client 和 Cloud Server 运行中
    Steps:
      1. 启动 ParentControl 程序
      2. 修改配置触发状态变化
      3. 查看客户端日志
    Expected Result: 状态上报正常
    Failure Indicators: 未上报、上报失败
    Evidence: .sisyphus/evidence/task-09-status.log
  ```

- [ ] 10. Web UI - 基础结构和 WebSocket 客户端

  **What to do**:
  - 创建静态 Web 项目 `ParentControl.Web`
  - 实现基础 HTML 结构：
    - 移动端响应式布局
    - 简单的导航菜单
  - 实现 JavaScript WebSocket 客户端：
    - 连接到云端服务
    - 消息收发
    - 加密/解密
  - 添加 CSS 样式（移动端优先）

  **Must NOT do**:
  - 不要使用框架（Vue/React），使用原生 JS
  - 不要复杂的 UI 动画

  **Recommended Agent Profile**:
  - **Category**: `visual-engineering`
    - Reason: Web UI 和样式需要前端技能
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 3
  - **Blocked By**: Task 2, 3, 4, 5

  **Acceptance Criteria**:
  - [ ] Web 页面可访问
  - [ ] WebSocket 连接正常
  - [ ] 响应式布局适配移动端
  - [ ] 样式美观易用

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: Web UI 访问测试
    Tool: Playwright (dev-browser)
    Preconditions: Web 项目已构建
    Steps:
      1. 打开浏览器访问 Web UI
      2. 验证页面显示正常
      3. 验证 WebSocket 连接成功
    Expected Result: 页面正常，连接成功
    Failure Indicators: 页面错误、连接失败
    Evidence: .sisyphus/evidence/task-10-web-access.png
  ```

- [ ] 11. Web UI - 状态查看页面

  **What to do**:
  - 实现状态查看界面：
    - 设备连接状态（在线/离线）
    - 运行状态（运行中/已锁定）
    - 今日使用时长
    - 剩余时间
    - 当前配置摘要
  - 实现实时状态更新（WebSocket 推送）
  - 添加刷新按钮

  **Must NOT do**:
  - 不要显示过多详细信息

  **Recommended Agent Profile**:
  - **Category**: `visual-engineering`
    - Reason: UI 设计和交互
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 3
  - **Blocked By**: Task 10

  **Acceptance Criteria**:
  - [ ] 状态显示正确
  - [ ] 实时更新正常
  - [ ] 界面清晰易读

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 状态查看功能测试
    Tool: Playwright (dev-browser)
    Preconditions: Web UI 和 Client 运行中
    Steps:
      1. 打开状态查看页面
      2. 验证状态显示正确
      3. 验证实时更新
    Expected Result: 状态正确，实时更新
    Failure Indicators: 状态错误、不更新
    Evidence: .sisyphus/evidence/task-11-status.png
  ```

- [ ] 12. Web UI - 配置修改页面

  **What to do**:
  - 实现配置修改界面：
    - 表单形式修改各项配置
    - 每日使用时长设置
    - 时间段设置
    - 禁用程序管理
    - 监控间隔设置
    - 超时动作设置
  - 实现保存功能（发送到云端 → 转发到客户端）
  - 添加表单验证

  **Must NOT do**:
  - 不要实现所有配置项，只实现核心配置

  **Recommended Agent Profile**:
  - **Category**: `visual-engineering`
    - Reason: 表单 UI 和交互
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 3
  - **Blocked By**: Task 10

  **Acceptance Criteria**:
  - [ ] 表单显示正确
  - [ ] 保存功能正常
  - [ ] 表单验证正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 配置修改功能测试
    Tool: Playwright (dev-browser)
    Preconditions: Web UI 和 Client 运行中
    Steps:
      1. 打开配置修改页面
      2. 修改每日使用时长
      3. 保存配置
      4. 验证客户端配置已更新
    Expected Result: 配置修改成功
    Failure Indicators: 修改失败、未同步
    Evidence: .sisyphus/evidence/task-12-config.png
  ```

- [ ] 13. Web UI - 远程控制页面 (锁屏/关机)

  **What to do**:
  - 实现远程控制界面：
    - 大按钮：立即锁屏
    - 大按钮：立即关机
    - 危险操作二次确认
  - 实现操作反馈（成功/失败提示）
  - 添加设备状态显示（当前锁定状态）

  **Must NOT do**:
  - 不要实现其他控制功能

  **Recommended Agent Profile**:
  - **Category**: `visual-engineering`
    - Reason: 危险操作 UI 需要谨慎设计
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 3
  - **Blocked By**: Task 10

  **Acceptance Criteria**:
  - [ ] 锁屏/关机功能正常
  - [ ] 二次确认正常
  - [ ] 操作反馈正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 远程控制功能测试
    Tool: Playwright (dev-browser)
    Preconditions: Web UI 和 Client 运行中
    Steps:
      1. 打开远程控制页面
      2. 点击立即锁屏
      3. 确认操作
      4. 验证客户端已锁屏
    Expected Result: 锁屏成功
    Failure Indicators: 锁屏失败、客户端未响应
    Evidence: .sisyphus/evidence/task-13-control.png
  ```

- [ ] 14. Client - 集成到主程序

  **What to do**:
  - 在 `MainForm` 中集成 `RemoteControlClient`
  - 程序启动时自动连接云端
  - 程序退出时断开连接
  - 在托盘菜单中添加"远程控制状态"选项（显示连接状态）
  - 添加远程控制开关（可启用/禁用）

  **Must NOT do**:
  - 不要修改现有核心功能
  - 不影响本地操作的响应速度

  **Recommended Agent Profile**:
  - **Category**: `quick`
    - Reason: 集成工作是标准操作
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 3
  - **Blocked By**: Task 7, 8, 9

  **Acceptance Criteria**:
  - [ ] 程序启动时自动连接
  - [ ] 程序退出时正常断开
  - [ ] 不影响本地操作
  - [ ] 托盘菜单显示正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 客户端集成测试
    Tool: Bash (日志分析)
    Preconditions: Client 集成后已构建
    Steps:
      1. 启动 ParentControl 程序
      2. 查看远程控制连接状态
      3. 测试托盘菜单功能
    Expected Result: 集成正常，功能正常
    Failure Indicators: 集成失败、功能异常
    Evidence: .sisyphus/evidence/task-14-integrate.log
  ```

- [ ] 15. 集成测试和联调

  **What to do**:
  - 端到端测试：
    - H5 页面 → Cloud Server → Client → 执行操作
  - 测试所有功能：
    - 状态查看
    - 配置修改
    - 远程锁屏
    - 远程关机
  - 测试异常情况：
    - 网络断开重连
    - 设备离线处理
    - 指令失败处理
  - 性能测试：
    - 消息延迟
    - 并发连接

  **Must NOT do**:
  - 不需要实现压力测试

  **Recommended Agent Profile**:
  - **Category**: `deep`
    - Reason: 集成测试需要全面验证
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: NO
  - **Parallel Group**: Wave 4

  **Acceptance Criteria**:
  - [ ] 所有功能测试通过
  - [ ] 异常情况处理正常
  - [ ] 性能满足要求

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 端到端完整测试
    Tool: Playwright (dev-browser)
    Preconditions: 所有组件运行中
    Steps:
      1. 完整测试所有功能
      2. 验证功能正常
    Expected Result: 所有功能正常
    Failure Indicators: 功能异常
    Evidence: .sisyphus/evidence/task-15-e2e.png
  ```

- [ ] 16. 部署文档和配置示例

  **What to do**:
  - 编写部署文档：
    - Cloud Server 部署步骤
    - 客户端配置说明
    - H5 网页部署说明
  - 提供配置示例：
    - appsettings.json 配置
    - WebSocket 连接配置
    - 加密密钥配置

  **Must NOT do**:
  - 不需要编写复杂的运维文档

  **Recommended Agent Profile**:
  - **Category**: `unspecified-low`
    - Reason: 文档编写是标准操作
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 4

  **Blocked By**: Task 15

  **Acceptance Criteria**:
  - [ ] 部署文档完整
  - [ ] 配置示例正确
  - [ ] 部署步骤清晰

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 文档验证
    Tool: Bash (cat)
    Preconditions: 文档已编写
    Steps:
      1. 阅读部署文档
      2. 验证配置示例
    Expected Result: 文档清晰，配置正确
    Failure Indicators: 文档不完整
    Evidence: 无
  ```

- [ ] 17. README 文档编写

  **What to do**:
  - 编写项目 README：
    - 功能介绍
    - 架构说明
    - 快速开始
    - API 文档
  - 编写 H5 使用说明

  **Must NOT do**:
  - 不需要复杂的文档结构

  **Recommended Agent Profile**:
  - **Category**: `unspecified-low`
    - Reason: 文档编写是标准操作
  - **Skills**: `[]`
    - 不需要特殊技能

  **Parallelization**:
  - **Can Run In Parallel**: YES
  - **Parallel Group**: Wave 4
  - Blocked By**: Task 15

  **Acceptance Criteria**:
  - [ ] README 完整
  - [ ] 使用说明清晰
  - [ ] API 文档正确

  **QA Scenarios (MANDATORY)**:
  ```
  Scenario: 文档验证
    Tool: Bash (cat)
    Preconditions: 文档已编写
    Steps:
      1. 阅读 README
      2. 验证内容完整
    Expected Result: 文档完整，内容正确
    Failure Indicators: 文档不完整
    Evidence: 无
  ```

---

## Final Verification Wave (MANDATORY — after ALL implementation tasks)

- [ ] F1. **Plan Compliance Audit** — `oracle`
  Read the plan end-to-end. For each "Must Have": verify implementation exists (read file, curl endpoint, run command). For each "Must NOT Have": search codebase for forbidden patterns — reject with file:line if found. Check evidence files exist in .sisyphus/evidence/. Compare deliverables against plan.
  Output: `Must Have [N/N] | Must NOT Have [N/N] | Tasks [N/N] | VERDICT: APPROVE/REJECT`

- [ ] F2. **Code Quality Review** — `unspecified-high`
  Run `dotnet build` + linter + `dotnet test` on all projects. Review all changed files for: `as any`/`@ts-ignore`, empty catches, console.log in prod, commented-out code, unused imports. Check AI slop: excessive comments, over-abstraction, generic names (data/result/item/temp).
  Output: `Build [PASS/FAIL] | Lint [PASS/FAIL] | Tests [N pass/N fail] | Files [N clean/N issues] | VERDICT`

- [ ] F3. **Real Manual QA** — `unspecified-high`
  Start from clean state. Execute EVERY QA scenario from EVERY task — follow exact steps, capture evidence. Test cross-task integration (features working together, not isolation). Test edge cases: network disconnect, device offline, command failure. Save to `.sisyphus/evidence/final-qa/`.
  Output: `Scenarios [N/N pass] | Integration [N/N] | Edge Cases [N tested] | VERDICT`

- [ ] F4. **Scope Fidelity Check** — `deep`
  For each task: read "What to do", read actual diff (git log/diff). Verify 1:1 — everything in spec was built (no missing), nothing beyond spec was built (no creep). Check "Must NOT do" compliance. Detect cross-task contamination: Task N touching Task M's files. Flag unaccounted changes.
  Output: `Tasks [N/N compliant] | Contamination [CLEAN/N issues] | Unaccounted [CLEAN/N files] | VERDICT`

---

## Commit Strategy

- **1-4**: `chore(shared): add shared modules (crypto, protocol, auth)` — all shared projects
- **5-6**: `feat(cloud): add WebSocket server core and device manager` — cloud server
- **7-9**: `feat(client): add WebSocket client and command handler` — client module
- **10-13**: `feat(web): add H5 UI with remote control features` — web UI
- **14**: `feat(integration): integrate remote control into main app` — main form
- **15**: `test(e2e): integration and end-to-end testing` — test files
- **16**: `docs(deployment): add deployment documentation` — markdown docs
- **17**: `docs(readme): add project README` — README files

---

## Success Criteria

### Verification Commands
```bash
# 构建所有项目
dotnet build ParentControl.slnx

# 运行测试
dotnet test

# 启动 Cloud Server
cd ParentControl.Cloud.Server && dotnet run

# 访问 Web UI
# 浏览器打开 ParentControl.Web/index.html
```

### Final Checklist
- [ ] 所有 "Must Have" 功能已实现
- [ ] 所有 "Must NOT Have" 限制已遵守
- [ ] WebSocket 通信正常
- [ ] 消息加密正常工作
- [ ] Token 认证正常
- [ ] 所有测试通过
- [ ] 集成测试通过
- [ ] 部署文档完整
