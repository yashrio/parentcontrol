// 消息类型枚举
export enum MessageType {
  Heartbeat = 0,
  Status = 1,
  Command = 2,
  Config = 3,
  Response = 4,
  QueryHistory = 5,
  // 新增类型只能在末尾追加数值
  ScreenFrame = 6,
}

// 远程动作类型
export enum RemoteActionType {
  LockScreen = 0,
  Shutdown = 1,
  UpdateConfig = 2,
  QueryUsageHistory = 3,
  None = 4,
  // 新增动作只能在末尾追加数值，新旧版本的网页和电脑端都按数值通信
  LaunchApp = 5,
  // 截取电脑当前屏幕并回传
  CaptureScreen = 6,
  // 强制重启电脑
  Restart = 7,
}

// 指令在电脑上的执行结果
export interface CommandResult {
  success: boolean
  message: string
  requestId: string
  timedOut: boolean
}

// 电脑上可供远程启动的应用（开始菜单里的快捷方式）
export interface InstalledAppInfo {
  id: string
  name: string
  category: string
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
  runningSeconds?: number
  isActive: boolean
  executablePath?: string
}

// 全局/场景禁用应用信息
export interface BlockedAppInfo {
  name: string
  processName: string
  executablePath?: string
  isEnabled: boolean
  enableBlockTimeSlots?: boolean
  blockTimeSlots?: TimeSlot[]
  blockCount: number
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
  idleTimeoutSeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
  allowedTimeSlots?: TimeSlot[]
  blockedApps?: BlockedAppInfo[]
  appUsages?: AppUsageInfo[]
  version?: string // 设备当前版本号
  // 场景模板
  scenarioTemplates?: ScenarioTemplateInfo[]
  activeScenarioId?: string
  // 定时关机
  enableScheduledShutdown: boolean
  scheduledShutdownCount: number
  scheduledShutdownGraceSeconds: number
  scheduledShutdowns?: ScheduledShutdownTime[]
  // 自动更新设置
  autoCheckUpdate?: boolean
  updateCheckIntervalMinutes?: number
  updateChannel?: 'stable' | 'beta'
  // 电脑上的应用列表。电脑端版本过旧时没有这个字段。
  installedApps?: InstalledAppInfo[] | null
  // 电脑端支持的功能标识，例如 typedCommands、remoteLaunch、screenView。旧版电脑端没有这个字段。
  capabilities?: string[] | null
  // 已下载、等待电脑下次启动时安装的版本
  pendingUpdateVersion?: string | null
  // 最近一次检查或下载更新失败的原因
  lastUpdateError?: string | null
}

// 场景模板信息（简化版，用于设备状态）
export interface ScenarioTemplateInfo {
  id: string
  name: string
  description?: string
  isEnabled: boolean
  maxDailyMinutes: number
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  timeSlotsCount: number
  blockedAppsCount: number
  allowedTimeSlots: TimeSlot[]
  blockedApps: BlockedAppInfo[]
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: number
  timeLimitActionDelaySeconds: number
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
  idleTimeoutSeconds: number
  timeSlotsCount: number
  blockedAppsCount: number
  allowedTimeSlots?: TimeSlot[]
  blockedApps?: BlockedAppInfo[]
  enableScheduledShutdown: boolean
  scheduledShutdownCount: number
  scheduledShutdowns?: ScheduledShutdownTime[]
  scheduledShutdownGraceSeconds: number
  autoCheckUpdate: boolean
  updateCheckIntervalMinutes: number
  updateChannel: 'stable' | 'beta'
}

// 应用使用会话
export interface AppUsageSession {
  startTime: string
  endTime?: string
  durationSeconds: number
  /** 这段时间里窗口标题的变化（干什么的痕迹），按时间正序；服务端转发的字段是首字母大写 */
  titles?: AppUsageTitle[]
}

// 时段里的一次窗口标题变化
export interface AppUsageTitle {
  time: string
  title: string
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

// 电脑屏幕截图。服务端转发后字段名是首字母大写的。
export interface ScreenFrameMessage extends Message {
  DeviceId?: string
  deviceId?: string
  RequestId?: string
  requestId?: string
  ImageBase64?: string
  imageBase64?: string
  Width?: number
  width?: number
  Height?: number
  height?: number
  CapturedAtUtc?: string
  capturedAtUtc?: string
}

// 等待某条消息时的结果：要么等到那条消息，要么等到普通的执行结果
export interface AwaitingOutcome {
  kind: 'message'
  message: any
}

export interface AwaitingFailure {
  kind: 'result'
  result: CommandResult
}

// 时间段
export interface TimeSlot {
  startTime: string // HH:mm format
  endTime: string // HH:mm format
  daysOfWeek: number[] // 0=Sunday, 1=Monday, etc.
  description: string
}

// 定时关机时间
export interface ScheduledShutdownTime {
  time: string // HH:mm
  daysOfWeek: number[] // 0=Sunday, 6=Saturday
  isEnabled: boolean
  description: string
}

// 场景中禁用的应用
export interface BlockedAppInScenario {
  name: string
  processName: string
  executablePath?: string
  isEnabled: boolean
  enableBlockTimeSlots: boolean
  blockTimeSlots: TimeSlot[]
  blockCount: number
}

// 场景模板
export interface ScenarioTemplate {
  id: string
  name: string
  description?: string
  isEnabled: boolean
  maxDailyMinutes: number
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  allowedTimeSlots: TimeSlot[]
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: number
  timeLimitActionDelaySeconds: number
  blockedApps: BlockedAppInScenario[]
}

// 设备完整状态（包含场景信息）
export interface DeviceStatusExtended extends DeviceStatus {
  scenarioTemplates?: ScenarioTemplate[]
  activeScenarioId?: string
}

// 配置更新请求（支持场景模板）
export interface ConfigUpdateRequest {
  type: 'full' | 'scenario' | 'activateScenario'
  settings?: Partial<AppConfig>
  scenario?: ScenarioTemplate
  scenarioId?: string
}
