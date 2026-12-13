import type { AppConfig, CommandResult } from '@/types'
import { computed } from 'vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useWebSocket } from '@/services/websocket'
import { useAppStore } from '@/stores/app'
import { RemoteActionType } from '@/types'
import { DeviceCapability, deviceSupports } from '@/utils/deviceCapabilities'
import {
  clampNumber,
  normalizeProcessName,
  normalizeUpdateChannel,
  SETTINGS_LIMITS,
} from '@/utils/settingsLimits'

export function useDeviceControl() {
  const appStore = useAppStore()
  const ws = useWebSocket()
  const deviceStatusRefresh = useDeviceStatusRefresh()

  // 连接状态文本
  const connectionStatusText = computed(() => {
    const status = ws.connectionStatus.value
    switch (status) {
      case 'connected':
        return '在线'
      case 'connecting':
        return '连接中...'
      case 'error':
        return '连接错误'
      case 'disconnected':
      default:
        return '离线'
    }
  })

  // 连接状态颜色
  const connectionStatusColor = computed(() => {
    const status = ws.connectionStatus.value
    switch (status) {
      case 'connected':
        return 'text-green-500'
      case 'connecting':
        return 'text-blue-500'
      case 'error':
        return 'text-red-500'
      case 'disconnected':
      default:
        return 'text-gray-500'
    }
  })

  // 连接状态图标
  const connectionStatusIcon = computed(() => {
    const status = ws.connectionStatus.value
    switch (status) {
      case 'connected':
        return '🟢'
      case 'connecting':
        return '🔄'
      case 'error':
        return '❌'
      case 'disconnected':
      default:
        return '⚠'
    }
  })

  // 检查连接和设备选择。不满足时已经提示过用户，返回 null。
  const ensureTargetDevice = (): string | null => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return null
    }

    const targetDeviceId = appStore.selectedDeviceId
    if (!targetDeviceId) {
      uni.showToast({
        title: '未选择设备',
        icon: 'none',
      })
      return null
    }

    return targetDeviceId
  }

  const confirmAction = (content: string, confirmColor?: string): Promise<boolean> =>
    new Promise(resolve => uni.showModal({
      title: '确认操作',
      content,
      confirmColor,
      success: res => resolve(res.confirm),
      fail: () => resolve(false),
    }))

  // 发送指令并等待电脑回传的真实结果，再按结果提示。
  const sendAndReport = async (
    targetDeviceId: string,
    action: RemoteActionType,
    data: Record<string, any> | null,
    successTitle: string,
    timeoutMs?: number,
  ): Promise<CommandResult> => {
    const result = await ws.sendCommandWithResult(targetDeviceId, action, data, timeoutMs)
    if (result.message) {
      uni.showToast({
        title: result.success ? successTitle : result.message,
        icon: result.success ? 'success' : 'none',
        duration: result.success ? 2000 : 3500,
      })
    }
    return result
  }

  // 旧版电脑端收到不认识的“带类型”指令会用默认值覆盖现有设置，
  // 所以发这类指令前必须先确认电脑端支持。不满足时已经提示过用户。
  const ensureTypedCommandsSupported = (): string | null => {
    const targetDeviceId = ensureTargetDevice()
    if (!targetDeviceId) {
      return null
    }

    const device = appStore.onlineDevices.find(item => item.deviceId === targetDeviceId)
    if (!deviceSupports(device, DeviceCapability.TypedCommands)) {
      uni.showToast({
        title: '电脑端版本过低，请先升级电脑端客户端',
        icon: 'none',
        duration: 3000,
      })
      return null
    }

    return targetDeviceId
  }

  // 刷新状态
  const refreshStatus = async () => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return false
    }

    uni.showToast({
      title: '刷新中...',
      icon: 'loading',
    })

    console.log('Refreshing device status...')

    // 刷新所有在线设备列表
    await deviceStatusRefresh.refreshAllDevices()

    // 如果选中了设备，同步该设备的配置到表单
    if (appStore.selectedDeviceId) {
      const selectedDevice = appStore.onlineDevices.find(
        d => d.deviceId === appStore.selectedDeviceId,
      )
      if (selectedDevice) {
        console.log('Syncing selected device config:', selectedDevice)
        appStore.setSelectedDevice(selectedDevice.deviceId)
      }
    }

    uni.hideToast()
    uni.showToast({
      title: '刷新完成',
      icon: 'success',
      duration: 1500,
    })

    return true
  }

  // 锁屏
  const lockScreen = async () => {
    const targetDeviceId = ensureTargetDevice()
    if (!targetDeviceId) {
      return
    }

    if (!await confirmAction('确定要立即锁屏吗？')) {
      return
    }

    await sendAndReport(targetDeviceId, RemoteActionType.LockScreen, null, '已锁屏')
  }

  // 关机
  const shutdown = async () => {
    const targetDeviceId = ensureTargetDevice()
    if (!targetDeviceId) {
      return
    }

    if (!await confirmAction('确定要立即关机吗？此操作不可撤销！', '#ff4444')) {
      return
    }

    await sendAndReport(targetDeviceId, RemoteActionType.Shutdown, null, '关机指令已执行')
  }

  // 强制重启。旧版电脑端对不认识的指令也回“已执行”，所以先确认它支持。
  const restart = async () => {
    const targetDeviceId = ensureTargetDevice()
    if (!targetDeviceId) {
      return
    }

    const device = appStore.onlineDevices.find(item => item.deviceId === targetDeviceId)
    if (!deviceSupports(device, DeviceCapability.Restart)) {
      uni.showToast({
        title: '电脑端版本过低，请先升级电脑端客户端',
        icon: 'none',
        duration: 3000,
      })
      return
    }

    if (!await confirmAction('确定要立即强制重启吗？未保存的内容会丢失，此操作不可撤销！', '#ff4444')) {
      return
    }

    await sendAndReport(targetDeviceId, RemoteActionType.Restart, null, '重启指令已执行')
  }

  // 保存配置
  const saveConfig = async (): Promise<CommandResult> => {
    console.log('saveConfig called, connection status:', ws.isConnected.value)

    const targetDeviceId = ensureTargetDevice()
    if (!targetDeviceId) {
      return { success: false, message: '', requestId: '', timedOut: false }
    }

    const normalizedBlockedApps = (appStore.appConfig.blockedApps || []).map((app) => {
      const processName = normalizeProcessName(app.processName)
      return {
        ...app,
        name: app.name?.trim() || processName,
        processName,
        executablePath: app.executablePath?.trim() || undefined,
      }
    })

    const normalizedAllowedTimeSlots = appStore.appConfig.allowedTimeSlots || []
    const normalizedScheduledShutdowns = appStore.appConfig.scheduledShutdowns || []

    const config: AppConfig = {
      deviceId: targetDeviceId,
      maxDailyMinutes: clampNumber(
        appStore.appConfig.maxDailyMinutes,
        SETTINGS_LIMITS.maxDailyMinutes.min,
        SETTINGS_LIMITS.maxDailyMinutes.max,
        SETTINGS_LIMITS.maxDailyMinutes.default,
      ),
      enableDailyLimit: appStore.appConfig.enableDailyLimit,
      enableTimeSlotLimit: appStore.appConfig.enableTimeSlotLimit,
      enableAppBlocking: appStore.appConfig.enableAppBlocking,
      monitorIntervalSeconds: clampNumber(
        appStore.appConfig.monitorIntervalSeconds,
        SETTINGS_LIMITS.monitorIntervalSeconds.min,
        SETTINGS_LIMITS.monitorIntervalSeconds.max,
        SETTINGS_LIMITS.monitorIntervalSeconds.default,
      ),
      actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit === 1 ? RemoteActionType.Shutdown : RemoteActionType.LockScreen,
      timeLimitWarningSeconds: clampNumber(
        appStore.appConfig.timeLimitWarningSeconds,
        SETTINGS_LIMITS.timeLimitWarningSeconds.min,
        SETTINGS_LIMITS.timeLimitWarningSeconds.max,
        SETTINGS_LIMITS.timeLimitWarningSeconds.default,
      ),
      timeLimitActionDelaySeconds: clampNumber(
        appStore.appConfig.timeLimitActionDelaySeconds,
        SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
        SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
        SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
      ),
      idleTimeoutSeconds: clampNumber(
        appStore.appConfig.idleTimeoutSeconds,
        SETTINGS_LIMITS.idleTimeoutSeconds.min,
        SETTINGS_LIMITS.idleTimeoutSeconds.max,
        SETTINGS_LIMITS.idleTimeoutSeconds.default,
      ),
      timeSlotsCount: normalizedAllowedTimeSlots.length,
      blockedAppsCount: normalizedBlockedApps.length,
      allowedTimeSlots: normalizedAllowedTimeSlots,
      blockedApps: normalizedBlockedApps,
      enableScheduledShutdown: appStore.appConfig.enableScheduledShutdown,
      scheduledShutdowns: normalizedScheduledShutdowns,
      scheduledShutdownCount: normalizedScheduledShutdowns.length,
      scheduledShutdownGraceSeconds: clampNumber(
        appStore.appConfig.scheduledShutdownGraceSeconds,
        SETTINGS_LIMITS.scheduledShutdownGraceSeconds.min,
        SETTINGS_LIMITS.scheduledShutdownGraceSeconds.max,
        SETTINGS_LIMITS.scheduledShutdownGraceSeconds.default,
      ),
      autoCheckUpdate: appStore.appConfig.autoCheckUpdate ?? true,
      updateCheckIntervalMinutes: clampNumber(
        appStore.appConfig.updateCheckIntervalMinutes,
        SETTINGS_LIMITS.updateCheckIntervalMinutes.min,
        SETTINGS_LIMITS.updateCheckIntervalMinutes.max,
        SETTINGS_LIMITS.updateCheckIntervalMinutes.default,
      ),
      updateChannel: normalizeUpdateChannel(appStore.appConfig.updateChannel),
    }

    console.log('Sending config:', config)
    return sendAndReport(targetDeviceId, RemoteActionType.UpdateConfig, config, '配置已保存')
  }

  // 远程解除锁定 / 重新启用限制检测
  const resetLockState = async () => {
    // 旧版电脑端收到这条指令会重置设置，确认框要放在能力检查之后
    const targetDeviceId = ensureTypedCommandsSupported()
    if (!targetDeviceId) {
      return false
    }

    if (!await confirmAction('确定要解除当前锁定状态并重新启用限制检测吗？')) {
      return false
    }

    const result = await sendAndReport(
      targetDeviceId,
      RemoteActionType.UpdateConfig,
      { type: 'resetLockState' },
      '已解除锁定',
    )
    return result.success
  }

  // 远程检查更新。电脑端会当场检查并回传真实结果：
  // 已是最新、正在后台下载、已下载等待电脑下次启动时升级，或者失败的原因。
  const checkUpdate = async () => {
    const targetDeviceId = ensureTypedCommandsSupported()
    if (!targetDeviceId) {
      return false
    }

    uni.showToast({ title: '正在检查...', icon: 'loading', duration: 10000 })
    const result = await ws.sendCommandWithResult(
      targetDeviceId,
      RemoteActionType.UpdateConfig,
      { type: 'checkUpdate' },
    )
    uni.hideToast()
    if (!result.message) {
      // 指令没有发出去，通信服务已经提示过用户
      return false
    }

    // 旧版电脑端只回“已执行”，没有具体结果
    const hasDetail = result.message !== 'Command executed'
    uni.showModal({
      title: result.success ? '检查更新' : '检查更新失败',
      content: hasDetail
        ? result.message
        : '已通知电脑端检查更新。如有新版本会在后台自动下载，电脑下次启动时自动升级。',
      showCancel: false,
    })
    return result.success
  }

  // 远程修改客户端管理员密码（电脑端会校验当前密码）
  const changePassword = async (currentPassword: string, newPassword: string): Promise<CommandResult> => {
    const targetDeviceId = ensureTypedCommandsSupported()
    if (!targetDeviceId) {
      return { success: false, message: '', requestId: '', timedOut: false }
    }

    return sendAndReport(
      targetDeviceId,
      RemoteActionType.UpdateConfig,
      {
        type: 'changePassword',
        currentPassword,
        newPassword,
      },
      '管理员密码已修改',
    )
  }

  return {
    connectionStatusText,
    connectionStatusColor,
    connectionStatusIcon,
    refreshStatus,
    lockScreen,
    shutdown,
    restart,
    resetLockState,
    checkUpdate,
    changePassword,
    saveConfig,
  }
}
