import type {
  AppConfig,
  AwaitingFailure,
  AwaitingOutcome,
  CommandMessage,
  CommandResult,
  HeartbeatMessage,
  Message,
} from '@/types'
import { onUnmounted, ref } from 'vue'
import { getAuthToken } from '@/services/api'
import { ConnectionStatus, MessageType, RemoteActionType } from '@/types'

// 向电脑查询使用记录的结果：拿到了应答，或者没拿到及原因
export type UsageHistoryOutcome = { ok: true, reply: any } | { ok: false, reason: string }

// 等待电脑回传结果的指令
interface PendingCommand {
  // 等待的消息类型；不填表示只等普通的执行结果
  expectedType?: MessageType
  resolve: (outcome: AwaitingOutcome | AwaitingFailure) => void
  timer: ReturnType<typeof setTimeout>
}

// 这些字段是指令里的密码，写日志时一律打码
const SENSITIVE_DATA_KEYS = ['currentPassword', 'newPassword']

function redactForLog(message: any): any {
  if (!message || typeof message !== 'object') {
    return message
  }

  const dataKey = message.data !== undefined ? 'data' : 'Data'
  const data = message[dataKey]
  if (!data || typeof data !== 'object' || !SENSITIVE_DATA_KEYS.some(key => key in data)) {
    return message
  }

  const redacted = { ...data }
  SENSITIVE_DATA_KEYS.forEach((key) => {
    if (key in redacted) {
      redacted[key] = '***'
    }
  })
  return { ...message, [dataKey]: redacted }
}

// WebSocket 服务类
class WebSocketService {
  private reconnectTimer: number | null = null
  private heartbeatTimer: number | null = null
  private messageHandlers: Map<MessageType, Array<(msg: any) => void>> = new Map()
  // 已发出、还在等待电脑回传结果的指令：请求编号 -> 等待方
  private pendingCommands: Map<string, PendingCommand> = new Map()
  // 正在等某一天的使用记录应答的调用方。应答一般带请求编号，按编号对上；
  // 旧版服务端转发时会把编号丢掉，这时按日期交给它
  private usageHistoryWaiter: { date: string, resolve: (reply: any) => void } | null = null
  // 未登录时不再自动重连
  private reconnectEnabled = true
  private _connectionStatus = ref<ConnectionStatus>(ConnectionStatus.Disconnected)
  private _isConnected = ref(false)
  private webSocket: WebSocket | null = null

  // 获取设备 ID
  private get deviceId(): string {
    let deviceId = uni.getStorageSync('deviceId')
    if (!deviceId) {
      deviceId = this.generateDeviceId()
      uni.setStorageSync('deviceId', deviceId)
    }
    return deviceId
  }

  // 获取 Token（强制重新生成）
  private get token(): string {
    // 每次都重新生成，确保使用最新逻辑
    const token = this.generateToken()
    uni.setStorageSync('token', token)
    return token
  }

  // 生成设备 ID
  private generateDeviceId(): string {
    return `PC-${Date.now().toString(36).slice(-8).toUpperCase()}`
  }

  // 生成 Token（简化版）
  private generateToken(): string {
    // 简化版：直接返回deviceId，Cloud Server的ValidateToken会验证deviceId匹配
    return this.deviceId
  }

  // 获取服务器 URL
  private get serverUrl(): string {
    const storedUrl = uni.getStorageSync('serverUrl')
    const envUrl = import.meta.env.VITE_WEBSOCKET_URL
    console.log('serverUrl debug:', { storedUrl, envUrl, 'import.meta.env': import.meta.env })
    // 优先使用本地存储的自定义URL，其次是环境变量，最后是默认值
    return storedUrl || envUrl || 'ws://localhost:5505'
  }

  // 连接状态（响应式）
  get connectionStatus() {
    return this._connectionStatus
  }

  // 是否已连接
  get isConnected() {
    return this._isConnected
  }

  // 连接 WebSocket。网页控制台必须带登录令牌，否则服务端拒绝连接。
  connect(serverUrl?: string) {
    if (serverUrl) {
      uni.setStorageSync('serverUrl', serverUrl)
    }

    // 检查是否已连接
    if (this.webSocket && (this.webSocket.readyState === 0 || this.webSocket.readyState === 1)) {
      console.log('WebSocket already connected or connecting')
      return
    }

    const authToken = getAuthToken()
    if (!authToken) {
      console.log('WebSocket not connected: not logged in')
      return
    }

    this.reconnectEnabled = true
    this._connectionStatus.value = ConnectionStatus.Connecting
    const url = `${this.serverUrl}?deviceId=${encodeURIComponent(this.deviceId)}`
      + `&token=${encodeURIComponent(this.token)}`
      + `&client=web&auth=${encodeURIComponent(authToken)}`

    console.log('Connecting to:', this.serverUrl)
    console.log('deviceId:', this.deviceId)

    try {
      // H5环境使用原生WebSocket API
      this.webSocket = new WebSocket(url)

      // 连接打开
      this.webSocket.onopen = () => {
        console.log('WebSocket opened')
        this._connectionStatus.value = ConnectionStatus.Connected
        this._isConnected.value = true
        this.startHeartbeat()
        uni.showToast({
          title: '已连接到服务器',
          icon: 'success',
        })
      }

      // 接收消息
      this.webSocket.onmessage = (event: MessageEvent) => {
        try {
          const message: Message = JSON.parse(event.data)
          const messageType = (message as any).Type ?? message.type
          // 截图消息很大，日志里只记长度
          if (messageType === MessageType.ScreenFrame) {
            const image = (message as any).ImageBase64 ?? (message as any).imageBase64 ?? ''
            console.log('Received message: ScreenFrame', `${image.length} chars`)
          }
          else {
            console.log('Received message:', message)
          }
          this.handleMessage(message)
        }
        catch (error) {
          console.error('Failed to parse message:', error)
        }
      }

      // 连接关闭
      this.webSocket.onclose = () => {
        console.log('WebSocket closed')
        this._connectionStatus.value = ConnectionStatus.Disconnected
        this._isConnected.value = false
        this.stopHeartbeat()
        this.failPendingCommands('与服务器的连接已断开')
        this.scheduleReconnect()
      }

      // 连接错误
      this.webSocket.onerror = (error: Event) => {
        console.error('WebSocket error:', error)
        this._connectionStatus.value = ConnectionStatus.Error
        this._isConnected.value = false
        this.stopHeartbeat()
        this.scheduleReconnect()
      }
    }
    catch (error) {
      console.error('Failed to create WebSocket:', error)
      this._connectionStatus.value = ConnectionStatus.Error
      this._isConnected.value = false
      this.scheduleReconnect()
    }
  }

  // 断开连接
  disconnect() {
    console.log('Disconnecting WebSocket')
    this.stopHeartbeat()
    if (this.reconnectTimer) {
      clearTimeout(this.reconnectTimer)
      this.reconnectTimer = null
    }
    if (this.webSocket) {
      this.webSocket.close()
      this.webSocket = null
    }
    this.failPendingCommands('已断开与服务器的连接')
    this._connectionStatus.value = ConnectionStatus.Disconnected
    this._isConnected.value = false
  }

  // 退出登录后调用：断开连接，并且不再自动重连
  pause() {
    this.reconnectEnabled = false
    this.disconnect()
  }

  // 发送消息
  send(message: Message): boolean {
    if (!this._isConnected.value || !this.webSocket) {
      console.error('WebSocket not connected')
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return false
    }

    try {
      console.log('Sending message:', JSON.stringify(redactForLog(message)))
      this.webSocket.send(JSON.stringify(message))
      return true
    }
    catch (error) {
      console.error('Failed to send message:', error)
      return false
    }
  }

  // 注册消息处理器
  on(messageType: MessageType, handler: (msg: any) => void) {
    if (!this.messageHandlers.has(messageType)) {
      this.messageHandlers.set(messageType, [])
    }
    this.messageHandlers.get(messageType)!.push(handler)
  }

  // 取消消息处理器
  off(messageType: MessageType, handler: (msg: any) => void) {
    const handlers = this.messageHandlers.get(messageType)
    if (handlers) {
      const index = handlers.indexOf(handler)
      if (index > -1) {
        handlers.splice(index, 1)
      }
    }
  }

  // 处理接收到的消息
  private handleMessage(message: Message) {
    // 兼容 PascalCase 和 camelCase 的 type 字段
    const messageType = (message as any).Type ?? message.type
    console.log('Handling message type:', messageType, 'handlers:', this.messageHandlers.has(messageType))

    // 带请求编号的结果直接交给等待它的调用方，不再走通用提示
    const requestId = (message as any).requestId ?? (message as any).RequestId
    const pending = requestId ? this.pendingCommands.get(requestId) : undefined
    if (pending && (messageType === MessageType.Response || messageType === pending.expectedType)) {
      this.pendingCommands.delete(requestId)
      clearTimeout(pending.timer)
      pending.resolve(
        messageType === MessageType.Response
          ? { kind: 'result', result: this.toCommandResult(message) }
          : { kind: 'message', message },
      )
      return
    }

    // 使用记录的应答没带请求编号：按日期交给正在等它的调用方（下面的通用处理照常进行）
    if (messageType === MessageType.QueryHistory && this.usageHistoryWaiter) {
      const waiter = this.usageHistoryWaiter
      const replyDate = String((message as any).Date ?? (message as any).date ?? '')
      if (replyDate === waiter.date) {
        this.usageHistoryWaiter = null
        waiter.resolve(message)
      }
    }

    const handlers = this.messageHandlers.get(messageType)
    if (handlers) {
      handlers.forEach(handler => handler(message))
    }
  }

  // 指令统一带上请求方信息和请求编号：电脑会把结果回给这个请求方，并原样带回编号
  private withRequestContext(data?: Record<string, any> | null) {
    return {
      ...(data ?? {}),
      requesterDeviceId: this.deviceId,
      requestId: this.nextRequestId(),
    }
  }

  private nextRequestId(): string {
    return `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 8)}`
  }

  // 服务端转发后的字段名是首字母大写的，这里两种写法都兼容
  private toCommandResult(message: any): CommandResult {
    return {
      success: Boolean(message?.success ?? message?.Success),
      message: String(message?.message ?? message?.Message ?? '').replace(/^Error:\s*/, ''),
      requestId: String(message?.requestId ?? message?.RequestId ?? ''),
      timedOut: false,
    }
  }

  // 发出指令并登记等待方
  private enqueueCommand(
    targetDeviceId: string,
    action: number,
    data: Record<string, any> | null | undefined,
    expectedType: MessageType | undefined,
    timeoutMs: number,
    resolve: (outcome: AwaitingOutcome | AwaitingFailure) => void,
  ): boolean {
    const requestId = this.nextRequestId()
    const command: CommandMessage = {
      type: MessageType.Command,
      deviceId: targetDeviceId,
      action,
      data: { ...(data ?? {}), requesterDeviceId: this.deviceId, requestId },
    }

    if (!this.send(command)) {
      resolve({
        kind: 'result',
        result: { success: false, message: '', requestId, timedOut: false },
      })
      return false
    }

    const timer = setTimeout(() => {
      this.pendingCommands.delete(requestId)
      resolve({
        kind: 'result',
        result: {
          success: false,
          message: '设备没有回应。请确认电脑在线，并且电脑端客户端已升级到最新版本',
          requestId,
          timedOut: true,
        },
      })
    }, timeoutMs)
    this.pendingCommands.set(requestId, { expectedType, resolve, timer })
    return true
  }

  // 发送指令并等待电脑回传的执行结果。设备离线、电脑端版本过旧或执行出错都会如实返回。
  // message 为空字符串表示连接服务已向用户提示过（例如未连接到服务器），调用方不必再提示。
  sendCommandWithResult(
    targetDeviceId: string,
    action: number,
    data?: Record<string, any> | null,
    timeoutMs: number = 10000,
  ): Promise<CommandResult> {
    return new Promise<CommandResult>((resolve) => {
      this.enqueueCommand(targetDeviceId, action, data, undefined, timeoutMs, (outcome) => {
        resolve(outcome.kind === 'result'
          ? outcome.result
          : { success: true, message: '', requestId: outcome.message?.requestId ?? '', timedOut: false })
      })
    })
  }

  // 发送指令并等待电脑回传的某一种消息（例如屏幕画面）。电脑改为回普通结果时（例如当前处于锁屏状态）
  // 以 kind: 'result' 返回，调用方据此显示原因。
  sendCommandAwaitingMessage(
    targetDeviceId: string,
    action: number,
    expectedType: MessageType,
    data?: Record<string, any> | null,
    timeoutMs: number = 15000,
  ): Promise<AwaitingOutcome | AwaitingFailure> {
    return new Promise((resolve) => {
      this.enqueueCommand(targetDeviceId, action, data, expectedType, timeoutMs, resolve)
    })
  }

  // 向电脑查某一天的使用记录，等它的应答。
  // 应答带请求编号时按编号对上；不带时（旧版服务端会把编号丢掉）按日期对上。哪条路先到用哪条。
  async requestUsageHistory(targetDeviceId: string, date: string, timeoutMs = 15000): Promise<UsageHistoryOutcome> {
    const byDate = new Promise<any>((resolve) => {
      this.usageHistoryWaiter = { date, resolve }
    })
    const byRequestId = this.sendCommandAwaitingMessage(
      targetDeviceId,
      RemoteActionType.QueryUsageHistory,
      MessageType.QueryHistory,
      { date },
      timeoutMs,
    )

    try {
      const reply = await Promise.race([
        byRequestId.then(outcome => (outcome.kind === 'message' ? outcome.message : null)),
        byDate,
      ])
      if (reply) {
        return { ok: true, reply }
      }

      // 没等到带编号的应答：按编号那条路已经结束（超时或失败），原因从它那里取
      const outcome = await byRequestId
      return { ok: false, reason: outcome.kind === 'result' ? outcome.result.message : '没有查询到使用记录' }
    }
    finally {
      this.usageHistoryWaiter = null
    }
  }

  // 连接断开后等不到结果了，让所有等待方立即返回
  private failPendingCommands(message: string) {
    this.pendingCommands.forEach((pending) => {
      clearTimeout(pending.timer)
      pending.resolve({
        kind: 'result',
        result: { success: false, message, requestId: '', timedOut: false },
      })
    })
    this.pendingCommands.clear()
  }

  // 开始心跳
  private startHeartbeat() {
    this.heartbeatTimer = setInterval(() => {
      this.sendHeartbeat()
    }, 30000) as unknown as number // 30秒一次
  }

  // 停止心跳
  private stopHeartbeat() {
    if (this.heartbeatTimer) {
      clearInterval(this.heartbeatTimer)
      this.heartbeatTimer = null
    }
  }

  // 发送心跳
  private sendHeartbeat() {
    const heartbeat: HeartbeatMessage = {
      type: MessageType.Heartbeat,
      deviceId: this.deviceId,
    }
    this.send(heartbeat)
  }

  // 计划重连
  private scheduleReconnect() {
    if (this.reconnectTimer || !this.reconnectEnabled) {
      return
    }

    console.log('Scheduling reconnect in 5 seconds')
    this.reconnectTimer = setTimeout(() => {
      console.log('Reconnecting...')
      this.reconnectTimer = null
      this.connect()
    }, 5000) as unknown as number
  }

  // 发送锁屏命令
  sendLockScreen(targetDeviceId: string): boolean {
    console.log('sendLockScreen called for device:', targetDeviceId)
    const command: CommandMessage = {
      type: MessageType.Command,
      deviceId: targetDeviceId,
      action: 0, // LockScreen
      data: this.withRequestContext(),
    }
    return this.send(command)
  }

  // 发送关机命令
  sendShutdown(targetDeviceId: string): boolean {
    console.log('sendShutdown called for device:', targetDeviceId)
    const command: CommandMessage = {
      type: MessageType.Command,
      deviceId: targetDeviceId,
      action: 1, // Shutdown
      data: this.withRequestContext(),
    }
    return this.send(command)
  }

  // 发送配置更新
  sendConfig(config: AppConfig): boolean {
    console.log('sendConfig called with config:', config)
    // 使用 config.deviceId 作为目标设备ID（PC的deviceId）
    const targetDeviceId = config.deviceId

    const command: CommandMessage = {
      type: MessageType.Command,
      deviceId: targetDeviceId, // 目标设备ID（PC）
      action: 2, // UpdateConfig
      data: this.withRequestContext(config),
    }
    return this.send(command)
  }

  // 查询指定日期的使用历史（带请求编号的通用指令：电脑端应答会原样带回编号）
  sendQueryUsageHistory(targetDeviceId: string, date: string): boolean {
    console.log(`Querying usage history for device: ${targetDeviceId}, date: ${date}`)
    return this.sendCommand(targetDeviceId, 3, this.withRequestContext({ date }))
  }

  // 发送通用命令
  sendCommand(targetDeviceId: string, action: number, data: any): boolean {
    console.log(`Sending command to device: ${targetDeviceId}, action: ${action}`)
    const command: CommandMessage = {
      type: MessageType.Command,
      deviceId: targetDeviceId,
      action,
      data: this.withRequestContext(data),
    }
    return this.send(command)
  }

  // 清理
  destroy() {
    this.disconnect()
    this.messageHandlers.clear()
  }
}

// 导出单例
export const webSocketService = new WebSocketService()

// 导出组合式函数
export function useWebSocket() {
  const connectionStatus = webSocketService.connectionStatus
  const isConnected = webSocketService.isConnected

  onUnmounted(() => {
    // 组件卸载时不自动断开，保持全局连接
  })

  return {
    connectionStatus,
    isConnected,
    connect: (url?: string) => webSocketService.connect(url),
    disconnect: () => webSocketService.disconnect(),
    pause: () => webSocketService.pause(),
    send: (msg: Message) => webSocketService.send(msg),
    on: (type: MessageType, handler: (msg: any) => void) => webSocketService.on(type, handler),
    off: (type: MessageType, handler: (msg: any) => void) => webSocketService.off(type, handler),
    sendLockScreen: (targetDeviceId: string) => webSocketService.sendLockScreen(targetDeviceId),
    sendShutdown: (targetDeviceId: string) => webSocketService.sendShutdown(targetDeviceId),
    sendConfig: (config: AppConfig) => webSocketService.sendConfig(config),
    sendQueryUsageHistory: (targetDeviceId: string, date: string) => webSocketService.sendQueryUsageHistory(targetDeviceId, date),
    requestUsageHistory: (targetDeviceId: string, date: string, timeoutMs?: number) =>
      webSocketService.requestUsageHistory(targetDeviceId, date, timeoutMs),
    sendCommand: (targetDeviceId: string, action: number, data: any) => webSocketService.sendCommand(targetDeviceId, action, data),
    sendCommandWithResult: (
      targetDeviceId: string,
      action: number,
      data?: Record<string, any> | null,
      timeoutMs?: number,
    ) => webSocketService.sendCommandWithResult(targetDeviceId, action, data, timeoutMs),
    sendCommandAwaitingMessage: (
      targetDeviceId: string,
      action: number,
      expectedType: MessageType,
      data?: Record<string, any> | null,
      timeoutMs?: number,
    ) => webSocketService.sendCommandAwaitingMessage(targetDeviceId, action, expectedType, data, timeoutMs),
  }
}
