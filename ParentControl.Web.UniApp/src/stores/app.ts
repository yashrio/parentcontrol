import type { AppConfig, DeviceStatus } from '@/types'
import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { webSocketService } from '@/services/websocket'
import { MessageType } from '@/types'

export const useAppStore = defineStore('app', () => {
  // 设备状态
  const deviceStatus = ref<DeviceStatus | null>(null)

  // 所有在线设备
  const onlineDevices = ref<DeviceStatus[]>([])

  // 是否处于配置编辑状态
  const isConfigEditing = ref(false)

  // 设置页里有还没保存的修改。换电脑或离开前要提醒用户
  const unsavedSettingsChanges = ref(false)

  // 应用配置
  const appConfig = ref<AppConfig>({
    deviceId: uni.getStorageSync('deviceId') || '',
    maxDailyMinutes: 120,
    enableDailyLimit: true,
    enableTimeSlotLimit: false,
    enableAppBlocking: true,
    monitorIntervalSeconds: 5,
    actionOnTimeLimit: 0,
    timeLimitWarningSeconds: 60,
    timeLimitActionDelaySeconds: 60,
    idleTimeoutSeconds: 300,
    timeSlotsCount: 0,
    blockedAppsCount: 0,
    allowedTimeSlots: [],
    blockedApps: [],
    enableScheduledShutdown: false,
    scheduledShutdownCount: 0,
    scheduledShutdowns: [],
    scheduledShutdownGraceSeconds: 60,
    autoCheckUpdate: true,
    updateCheckIntervalMinutes: 5,
    updateChannel: 'stable',
  })

  // 加载保存的配置
  const loadConfig = () => {
    try {
      const savedConfig = uni.getStorageSync('appConfig')
      if (savedConfig) {
        appConfig.value = { ...appConfig.value, ...savedConfig }
      }
    }
    catch (error) {
      console.error('Failed to load config:', error)
    }
  }

  // 保存配置
  const saveConfig = () => {
    try {
      uni.setStorageSync('appConfig', appConfig.value)
    }
    catch (error) {
      console.error('Failed to save config:', error)
    }
  }

  // 更新设备状态
  const updateDeviceStatus = (status: DeviceStatus) => {
    deviceStatus.value = status

    // 如果更新的是当前选中设备，同步配置到配置表单
    // 但如果在编辑中，则不自动同步，避免覆盖用户输入
    if (status.deviceId === selectedDeviceId.value && !isConfigEditing.value) {
      console.log('Selected device status updated, syncing config to form')
      appConfig.value = {
        ...appConfig.value,
        maxDailyMinutes: status.maxDailyMinutes,
        enableDailyLimit: status.enableDailyLimit,
        enableTimeSlotLimit: status.enableTimeSlotLimit,
        enableAppBlocking: status.enableAppBlocking,
        monitorIntervalSeconds: status.monitorIntervalSeconds,
        actionOnTimeLimit: status.actionOnTimeLimit,
        timeLimitWarningSeconds: status.timeLimitWarningSeconds,
        timeLimitActionDelaySeconds: status.timeLimitActionDelaySeconds,
        idleTimeoutSeconds: status.idleTimeoutSeconds ?? 300,
        timeSlotsCount: status.timeSlotsCount,
        blockedAppsCount: status.blockedAppsCount,
        allowedTimeSlots: status.allowedTimeSlots ?? [],
        blockedApps: status.blockedApps ?? [],
        enableScheduledShutdown: status.enableScheduledShutdown,
        scheduledShutdownCount: status.scheduledShutdownCount ?? (status.scheduledShutdowns?.length ?? 0),
        scheduledShutdowns: status.scheduledShutdowns || [],
        scheduledShutdownGraceSeconds: status.scheduledShutdownGraceSeconds ?? 60,
        autoCheckUpdate: status.autoCheckUpdate ?? appConfig.value.autoCheckUpdate,
        updateCheckIntervalMinutes: status.updateCheckIntervalMinutes ?? appConfig.value.updateCheckIntervalMinutes,
        updateChannel: status.updateChannel === 'beta' ? 'beta' : (status.updateChannel === 'stable' ? 'stable' : appConfig.value.updateChannel),
      }
      saveConfig()
    }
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
    if (seconds === null || seconds === undefined || seconds < 0) { return '--' }
    if (seconds >= 2147483647) { return '无限制' }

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
    if (!deviceStatus.value) { return '--' }
    return formatTime(deviceStatus.value.usageSeconds)
  })

  // 计算属性：剩余时间
  const remainingTime = computed(() => {
    if (!deviceStatus.value) { return '--' }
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
    if (!deviceStatus.value) { return '--' }
    const date = new Date(deviceStatus.value.lastSeen)
    return date.toLocaleString('zh-CN')
  })

  // 计算属性：选择的设备ID（必须在setSelectedDevice之前定义）
  const selectedDeviceId = computed(() => appConfig.value.deviceId)

  // 设置选中的设备
  const setSelectedDevice = (deviceId: string) => {
    appConfig.value.deviceId = deviceId
    saveConfig()
    console.log('Selected device:', deviceId)

    // 如果在编辑中，不自动同步设备配置，避免覆盖用户输入
    if (isConfigEditing.value) {
      console.log('Config editing in progress, skipping device config sync')
      return
    }

    // 同步选中设备的配置到配置表单
    const selectedDevice = onlineDevices.value.find(d => d.deviceId === deviceId)
    if (selectedDevice) {
      console.log('Syncing device config to form:', selectedDevice)

      // 更新 deviceStatus 为选中设备的状态
      deviceStatus.value = selectedDevice

      appConfig.value = {
        ...appConfig.value,
        maxDailyMinutes: selectedDevice.maxDailyMinutes,
        enableDailyLimit: selectedDevice.enableDailyLimit,
        enableTimeSlotLimit: selectedDevice.enableTimeSlotLimit,
        enableAppBlocking: selectedDevice.enableAppBlocking,
        monitorIntervalSeconds: selectedDevice.monitorIntervalSeconds,
        actionOnTimeLimit: selectedDevice.actionOnTimeLimit,
        timeLimitWarningSeconds: selectedDevice.timeLimitWarningSeconds,
        timeLimitActionDelaySeconds: selectedDevice.timeLimitActionDelaySeconds,
        idleTimeoutSeconds: selectedDevice.idleTimeoutSeconds ?? 300,
        timeSlotsCount: selectedDevice.timeSlotsCount,
        blockedAppsCount: selectedDevice.blockedAppsCount,
        allowedTimeSlots: selectedDevice.allowedTimeSlots ?? [],
        blockedApps: selectedDevice.blockedApps ?? [],
        enableScheduledShutdown: selectedDevice.enableScheduledShutdown,
        scheduledShutdownCount: selectedDevice.scheduledShutdownCount ?? (selectedDevice.scheduledShutdowns?.length ?? 0),
        scheduledShutdowns: selectedDevice.scheduledShutdowns || [],
        scheduledShutdownGraceSeconds: selectedDevice.scheduledShutdownGraceSeconds ?? 60,
        autoCheckUpdate: selectedDevice.autoCheckUpdate ?? appConfig.value.autoCheckUpdate,
        updateCheckIntervalMinutes: selectedDevice.updateCheckIntervalMinutes ?? appConfig.value.updateCheckIntervalMinutes,
        updateChannel: selectedDevice.updateChannel === 'beta' ? 'beta' : (selectedDevice.updateChannel === 'stable' ? 'stable' : appConfig.value.updateChannel),
      }
      saveConfig()
      console.log('Config form updated with device settings')
    }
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
          icon: 'success',
        })
      }
    })

    // 监听响应消息。带请求编号的结果已在通信服务里交给等待方，这里只处理其余的。
    webSocketService.on(MessageType.Response, (msg: any) => {
      // 服务端转发后的字段名首字母大写，两种写法都兼容
      const success = Boolean(msg.success ?? msg.Success)
      const message = String(msg.message ?? msg.Message ?? '')
      uni.showToast({
        title: success
          ? (message && message !== 'Command executed' ? message : '操作成功')
          : (message || '操作失败'),
        icon: success ? 'success' : 'none',
      })
    })
  }

  return {
    deviceStatus,
    onlineDevices,
    isConfigEditing,
    unsavedSettingsChanges,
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
    initializeMessageListeners,
  }
})
