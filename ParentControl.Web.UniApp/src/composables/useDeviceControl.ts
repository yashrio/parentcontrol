import type { AppConfig } from '@/types'
import { computed } from 'vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useWebSocket } from '@/services/websocket'
import { useAppStore } from '@/stores/app'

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

    const config: AppConfig = {
      deviceId: targetDeviceId,
      maxDailyMinutes: appStore.appConfig.maxDailyMinutes,
      enableDailyLimit: appStore.appConfig.enableDailyLimit,
      enableTimeSlotLimit: appStore.appConfig.enableTimeSlotLimit,
      enableAppBlocking: appStore.appConfig.enableAppBlocking,
      monitorIntervalSeconds: appStore.appConfig.monitorIntervalSeconds,
      actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit,
      timeLimitWarningSeconds: appStore.appConfig.timeLimitWarningSeconds,
      timeLimitActionDelaySeconds: appStore.appConfig.timeLimitActionDelaySeconds,
      timeSlotsCount: appStore.appConfig.timeSlotsCount,
      blockedAppsCount: appStore.appConfig.blockedAppsCount,
      allowedTimeSlots: appStore.appConfig.allowedTimeSlots,
      enableScheduledShutdown: appStore.appConfig.enableScheduledShutdown,
      scheduledShutdowns: appStore.appConfig.scheduledShutdowns,
    }

    console.log('Sending config:', config)
    const result = ws.sendConfig(config)
    console.log('sendConfig result:', result)

    uni.showToast({
      title: '正在保存配置...',
      icon: 'loading',
    })
  }

  return {
    connectionStatusText,
    connectionStatusColor,
    connectionStatusIcon,
    refreshStatus,
    lockScreen,
    shutdown,
    saveConfig,
  }
}
