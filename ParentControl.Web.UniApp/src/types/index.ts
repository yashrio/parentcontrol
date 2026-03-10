// 消息类型枚举
export enum MessageType {
  Heartbeat = 0,
  Status = 1,
  Command = 2,
  Config = 3,
  Response = 4,
  QueryHistory = 5,
}

// 远程动作类型
export enum RemoteActionType {
  LockScreen = 0,
  Shutdown = 1,
  UpdateConfig = 2,
  QueryUsageHistory = 3,
  None = 4,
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
  foregroundSeconds: number
  backgroundSeconds: number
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
  timeLimitActionDelaySeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
  appUsages?: AppUsageInfo[]
  version?: string  // 设备当前版本号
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
  timeLimitActionDelaySeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
}

// 应用使用会话
export interface AppUsageSession {
  startTime: string
  endTime?: string
  durationSeconds: number
}

// 应用使用项（详细）
export interface AppUsageItem {
  appName: string
  processName: string
  executablePath?: string
  firstStartTime: string
  lastActiveTime: string
  totalSeconds: number
  foregroundSeconds: number
  backgroundSeconds: number
  sessions: AppUsageSession[]
  isActive: boolean
}

// 每日使用记录
export interface DailyUsageRecord {
  date: string
  totalSeconds: number
  sessionStartTime?: string
  isOverLimit: boolean
  appUsages: AppUsageItem[]
}

// 查询历史使用记录请求
export interface QueryHistoryMessage extends Message {
  deviceId: string
  action: RemoteActionType
  data: {
    date: string
  }
}

// 查询历史使用记录响应
export interface QueryHistoryResponse extends Message {
  DeviceId: string
  Success: boolean
  ErrorMessage?: string
  Date: string
  UsageData?: DailyUsageRecord
}
