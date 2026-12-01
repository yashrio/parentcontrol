import type { AppConfig } from '@/types'
import { computed } from 'vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useWebSocket } from '@/services/websocket'
import { useAppStore } from '@/stores/app'
import { RemoteActionType } from '@/types'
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
  const lockScreen = () => {
    const targetDeviceId = appStore.selectedDeviceId
    console.log('lockScreen called, targetDeviceId:', targetDeviceId)

    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return false
    }

    if (!targetDeviceId) {
      uni.showToast({
        title: '未选择设备',
        icon: 'none',
      })
      return false
    }

    uni.showModal({
      title: '确认操作',
      content: '确定要立即锁屏吗？',
      success: (res) => {
        if (res.confirm) {
          ws.sendLockScreen(targetDeviceId)
        }
      },
    })
  }

  // 关机
  const shutdown = () => {
    const targetDeviceId = appStore.selectedDeviceId
    console.log('shutdown called, targetDeviceId:', targetDeviceId)

    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return false
    }

    if (!targetDeviceId) {
      uni.showToast({
        title: '未选择设备',
        icon: 'none',
      })
      return false
    }

    uni.showModal({
      title: '确认操作',
      content: '确定要立即关机吗？此操作不可撤销！',
      confirmColor: '#ff4444',
      success: (res) => {
        if (res.confirm) {
          ws.sendShutdown(targetDeviceId)
        }
      },
    })
  }

  // 保存配置
  const saveConfig = () => {
    console.log('saveConfig called, connection status:', ws.isConnected.value)

    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none',
      })
      return false
    }

    const targetDeviceId = appStore.selectedDeviceId
    console.log('Target device ID:', targetDeviceId)

    if (!targetDeviceId) {
      uni.showToast({
        title: '未选择设备',
        icon: 'none',
      })
      return false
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
    const result = ws.sendConfig(config)
    console.log('sendConfig result:', result)

    uni.showToast({
      title: result ? '配置已发送，正在同步...' : '发送失败',
      icon: result ? 'success' : 'none',
    })
    return result
  }

  // 远程解除锁定 / 重新启用限制检测
  const resetLockState = () => {
    const targetDeviceId = appStore.selectedDeviceId
    if (!ws.isConnected.value) {
      uni.showToast({ title: '未连接到服务器', icon: 'none' })
      return false
    }
    if (!targetDeviceId) {
      uni.showToast({ title: '未选择设备', icon: 'none' })
      return false
    }

    uni.showModal({
      title: '解除锁定',
      content: '确定要解除当前锁定状态并重新启用限制检测吗？',
      success: (res) => {
        if (res.confirm) {
          const sent = ws.sendCommand(targetDeviceId, RemoteActionType.UpdateConfig, {
            type: 'resetLockState',
          })
          uni.showToast({
            title: sent ? '已发送解除锁定指令' : '发送失败',
            icon: sent ? 'success' : 'none',
          })
        }
      },
    })
  }

  // 远程触发检查更新
  const checkUpdate = () => {
    const targetDeviceId = appStore.selectedDeviceId
    if (!ws.isConnected.value) {
      uni.showToast({ title: '未连接到服务器', icon: 'none' })
      return false
    }
    if (!targetDeviceId) {
      uni.showToast({ title: '未选择设备', icon: 'none' })
      return false
    }

    const sent = ws.sendCommand(targetDeviceId, RemoteActionType.UpdateConfig, {
      type: 'checkUpdate',
    })
    uni.showToast({
      title: sent ? '已触发客户端检查更新' : '发送失败',
      icon: sent ? 'success' : 'none',
    })
    return sent
  }

  // 远程修改客户端管理员密码（需校验当前密码）
  const changePassword = (currentPassword: string, newPassword: string) => {
    const targetDeviceId = appStore.selectedDeviceId
    if (!ws.isConnected.value) {
      uni.showToast({ title: '未连接到服务器', icon: 'none' })
      return false
    }
    if (!targetDeviceId) {
      uni.showToast({ title: '未选择设备', icon: 'none' })
      return false
    }

    const sent = ws.sendCommand(targetDeviceId, RemoteActionType.UpdateConfig, {
      type: 'changePassword',
      currentPassword,
      newPassword,
    })
    uni.showToast({
      title: sent ? '修改密码指令已发送' : '发送失败',
      icon: sent ? 'success' : 'none',
    })
    return sent
  }

  return {
    connectionStatusText,
    connectionStatusColor,
    connectionStatusIcon,
    refreshStatus,
    lockScreen,
    shutdown,
    resetLockState,
    checkUpdate,
    changePassword,
    saveConfig,
  }
}
