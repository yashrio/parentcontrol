// 消息类型枚举
export enum MessageType {
  Heartbeat = 0,
  Status = 1,
  Command = 2,
  Config = 3,
  Response = 4,
}

// 远程动作类型
export enum RemoteActionType {
  LockScreen = 0,
  Shutdown = 1,
  UpdateConfig = 2,
  None = 3,
}

// 连接状态
export enum ConnectionStatus {
  Disconnected = 'disconnected',
  Connecting = 'connecting',
  Connected = 'connected',
  Error = 'error',
}

// 消息基类
export interface Message {
  type: MessageType
}

// 心跳消息
export interface HeartbeatMessage extends Message {
  deviceId: string
}

// 应用使用信息
export interface AppUsageInfo {
  appName: string
  processName: string
  totalSeconds: number
  isActive: boolean
}

// 设备状态
export interface DeviceStatus {
  deviceId: string
  isOnline: boolean
  isLocked: boolean
  lastSeen: string
  usageSeconds: number
  remainingSeconds: number
  sessionStartTime: string | null
  blockCount: number
  maxDailyMinutes: number
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  enableAppBlocking: boolean
  monitorIntervalSeconds: number
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
  appUsages?: AppUsageInfo[]
}

// 状态消息
export interface StatusMessage extends Message {
  deviceId: string
  status: DeviceStatus
}

// 远程指令消息
export interface CommandMessage extends Message {
  deviceId: string
  action: RemoteActionType
  data: any
}

// 配置更新消息
export interface ConfigMessage extends Message {
  deviceId: string
  data: any
}

// 设备响应消息
export interface ResponseMessage extends Message {
  deviceId: string
  success: boolean
  message: string
}

// 应用配置
export interface AppConfig {
  deviceId: string
  maxDailyMinutes: number
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  enableAppBlocking: boolean
  monitorIntervalSeconds: number
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
}
