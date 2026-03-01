import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { MessageType } from '@/types'
import type { DeviceStatus, AppConfig, RemoteActionType } from '@/types'
import { webSocketService } from '@/services/websocket'

export const useAppStore = defineStore('app', () => {
  // 设备状态
  const deviceStatus = ref<DeviceStatus | null>(null)
  
  // 所有在线设备
  const onlineDevices = ref<DeviceStatus[]>([])

  // 应用配置
  const appConfig = ref<AppConfig>({
    deviceId: uni.getStorageSync('deviceId') || '',
    maxDailyMinutes: 120,
    enableDailyLimit: true,
    enableTimeSlotLimit: false,
    enableAppBlocking: false,
    monitorIntervalSeconds: 5,
    actionOnTimeLimit: 0,
    timeLimitWarningSeconds: 300,
    timeSlotsCount: 0,
    blockedAppsCount: 0
  })

  // 加载保存的配置
  const loadConfig = () => {
    try {
      const savedConfig = uni.getStorageSync('appConfig')
      if (savedConfig) {
        appConfig.value = { ...appConfig.value, ...savedConfig }
      }
    } catch (error) {
      console.error('Failed to load config:', error)
    }
  }

  // 保存配置
  const saveConfig = () => {
    try {
      uni.setStorageSync('appConfig', appConfig.value)
    } catch (error) {
      console.error('Failed to save config:', error)
    }
  }

  // 更新设备状态
  const updateDeviceStatus = (status: DeviceStatus) => {
    deviceStatus.value = status
  }

  // 更新所有在线设备列表
  const updateOnlineDevices = (devices: DeviceStatus[]) => {
    onlineDevices.value = devices
    console.log('Updated online devices:', devices)
  }

  // 更新配置
  const updateConfig = (config: Partial<AppConfig>) => {
    appConfig.value = { ...appConfig.value, ...config }
    saveConfig()
  }

  // 格式化时间
  const formatTime = (seconds: number): string => {
    if (seconds === null || seconds === undefined || seconds < 0) return '--'
    if (seconds >= 2147483647) return '无限制'

    const hours = Math.floor(seconds / 3600)
    const minutes = Math.floor((seconds % 3600) / 60)
    const secs = seconds % 60

    if (hours > 0) {
      return `${hours}小时${minutes}分钟`
    }
    if (minutes > 0) {
      return `${minutes}分钟${secs}秒`
    }
    return `${secs}秒`
  }

  // 计算属性：使用时间
  const usageTime = computed(() => {
    if (!deviceStatus.value) return '--'
    return formatTime(deviceStatus.value.usageSeconds)
  })

  // 计算属性：剩余时间
  const remainingTime = computed(() => {
    if (!deviceStatus.value) return '--'
    return formatTime(deviceStatus.value.remainingSeconds)
  })

  // 计算属性：是否在线
  const isOnline = computed(() => {
    return deviceStatus.value?.isOnline ?? false
  })

  // 计算属性：是否锁定
  const isLocked = computed(() => {
    return deviceStatus.value?.isLocked ?? false
  })

  // 计算属性：最后在线时间
  const lastSeen = computed(() => {
    if (!deviceStatus.value) return '--'
    const date = new Date(deviceStatus.value.lastSeen)
    return date.toLocaleString('zh-CN')
  })

  // 计算属性：选择的设备ID
  const selectedDeviceId = computed(() => appConfig.value.deviceId)

  // 设置选中的设备
  const setSelectedDevice = (deviceId: string) => {
    appConfig.value.deviceId = deviceId
    saveConfig()
    console.log('Selected device:', deviceId)
  }

  // 初始化消息监听
  const initializeMessageListeners = () => {
    // 监听状态消息
    webSocketService.on(MessageType.Status, (msg: any) => {
      if (msg.status) {
        updateDeviceStatus(msg.status)
      }
    })

    // 监听配置消息
    webSocketService.on(MessageType.Config, (msg: any) => {
      if (msg.data) {
        updateConfig(msg.data)
        uni.showToast({
          title: '配置已更新',
          icon: 'success'
        })
      }
    })

    // 监听响应消息
    webSocketService.on(MessageType.Response, (msg: any) => {
      if (msg.success) {
        uni.showToast({
          title: msg.message || '操作成功',
          icon: 'success'
        })
      } else {
        uni.showToast({
          title: msg.message || '操作失败',
          icon: 'none'
        })
      }
    })
  }

  return {
    deviceStatus,
    onlineDevices,
    appConfig,
    usageTime,
    remainingTime,
    isOnline,
    isLocked,
    lastSeen,
    selectedDeviceId,
    loadConfig,
    saveConfig,
    updateDeviceStatus,
    updateOnlineDevices,
    updateConfig,
    setSelectedDevice,
    formatTime,
    initializeMessageListeners
  }
})
