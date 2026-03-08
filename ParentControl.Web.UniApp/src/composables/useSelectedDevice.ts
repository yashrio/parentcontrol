import { computed } from 'vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useAppStore } from '@/stores/app'

// 选中的设备状态管理
export function useSelectedDevice() {
  const appStore = useAppStore()
  const { refreshDeviceStatus } = useDeviceStatusRefresh()
  const { lockScreen, shutdown } = useDeviceControl()

  // 在线设备列表
  const onlineDevices = computed(() => appStore.onlineDevices)
  const selectedDeviceId = computed(() => appStore.selectedDeviceId)

  // 选中的设备详情
  const selectedDevice = computed(() => {
    return onlineDevices.value.find(d => d.deviceId === selectedDeviceId.value) || null
  })

  // 连接状态
  const connectionStatus = computed(() => {
    if (!selectedDevice.value) {
      return { text: '未选择设备', color: 'text-gray-500', icon: '❓' }
    }

    if (!selectedDevice.value.isOnline) {
      return { text: '离线', color: 'text-gray-500', icon: '🔴' }
    }

    return { text: '在线', color: 'text-green-500', icon: '🟢' }
  })

  // 使用时间
  const usageTime = computed(() => {
    if (!selectedDevice.value) { return '--' }
    return `${Math.floor(selectedDevice.value.usageSeconds / 60)} 分钟`
  })

  // 剩余时间
  const remainingTime = computed(() => {
    if (!selectedDevice.value) { return '--' }
    return `${Math.floor(selectedDevice.value.remainingSeconds / 60)} 分钟`
  })

  // 是否锁定
  const isLocked = computed(() => {
    return selectedDevice.value?.isLocked ?? false
  })

  // 最后在线时间
  const lastSeen = computed(() => {
    if (!selectedDevice.value) { return '--' }
    const date = new Date(selectedDevice.value.lastSeen)
    return date.toLocaleString('zh-CN')
  })

  // 设置选中的设备（同时更新配置的deviceId）
  const setSelectedDevice = (deviceId: string) => {
    if (deviceId) {
      appStore.selectedDeviceId = deviceId
      appStore.appConfig.deviceId = deviceId
      appStore.saveConfig()
      console.log('Selected device:', deviceId)
    }
  }

  return {
    onlineDevices,
    selectedDeviceId,
    selectedDevice,
    connectionStatus,
    usageTime,
    remainingTime,
    isLocked,
    lastSeen,
    setSelectedDevice,
    refreshDeviceStatus,
    lockScreen,
    shutdown,
  }
}
