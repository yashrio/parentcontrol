import { computed } from 'vue'
import { useAppStore } from '@/stores/app'
import { useWebSocket } from '@/services/websocket'
import type { AppConfig, MessageType } from '@/types'

export function useDeviceControl() {
  const appStore = useAppStore()
  const ws = useWebSocket()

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
  const refreshStatus = () => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none'
      })
      return false
    }
    uni.showToast({
      title: '刷新中...',
      icon: 'loading'
    })
    // 状态由服务器自动推送
    return true
  }

  // 锁屏
  const lockScreen = () => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none'
      })
      return false
    }

    uni.showModal({
      title: '确认操作',
      content: '确定要立即锁屏吗？',
      success: (res) => {
        if (res.confirm) {
          ws.sendLockScreen()
        }
      }
    })
  }

  // 关机
  const shutdown = () => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none'
      })
      return false
    }

    uni.showModal({
      title: '确认操作',
      content: '确定要立即关机吗？此操作不可撤销！',
      confirmColor: '#ff4444',
      success: (res) => {
        if (res.confirm) {
          ws.sendShutdown()
        }
      }
    })
  }

  // 保存配置
  const saveConfig = () => {
    if (!ws.isConnected.value) {
      uni.showToast({
        title: '未连接到服务器',
        icon: 'none'
      })
      return false
    }

    const config: AppConfig = {
      deviceId: appStore.appConfig.deviceId,
      maxDailyMinutes: appStore.appConfig.maxDailyMinutes,
      enableDailyLimit: appStore.appConfig.enableDailyLimit,
      enableTimeSlotLimit: appStore.appConfig.enableTimeSlotLimit,
      enableAppBlocking: appStore.appConfig.enableAppBlocking,
      monitorIntervalSeconds: appStore.appConfig.monitorIntervalSeconds,
      actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit,
      timeLimitWarningSeconds: appStore.appConfig.timeLimitWarningSeconds,
      timeSlotsCount: appStore.appConfig.timeSlotsCount,
      blockedAppsCount: appStore.appConfig.blockedAppsCount
    }

    ws.sendConfig(config)
    uni.showToast({
      title: '正在保存配置...',
      icon: 'loading'
    })
  }

  return {
    connectionStatusText,
    connectionStatusColor,
    connectionStatusIcon,
    refreshStatus,
    lockScreen,
    shutdown,
    saveConfig
  }
}
